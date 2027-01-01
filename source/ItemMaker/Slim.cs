using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ItemMaker
{
    /// Makes the picture files of finished items smaller where they are larger than the game can show. The whole picture stays,
    /// in its own proportions: only its size changes. The originals are kept in the item's folder ".originals" and can be brought back.
    public class Slim
    {
        public const string Kept = ".originals";
        public class Large { public string File; public int W, H; public long Size; internal int ToW, ToH; }

        public readonly string Dir; public readonly Item Item;
        public readonly List<Large> Pictures = new List<Large>();
        public long Size => Pictures.Sum(p => p.Size);
        /// How many originals can be brought back, and how much room they take.
        public int Originals => Notes().Count;
        public long OriginalsSize => Directory.Exists(Home) ? Directory.GetFiles(Home, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;
        private string Home => Path.Combine(Dir, Kept);
        private string List => Path.Combine(Home, "list.txt");

        public Slim(string dir)
        {
            Dir = dir; Item = Item.Load(dir, false);
            foreach (string rel in Export.Files(dir))
            {
                // "edit" has what the picture editor needs to change a picture later. The game never loads it.
                if (rel.StartsWith("edit/", StringComparison.OrdinalIgnoreCase) || !new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(rel).ToLowerInvariant())) continue;
                string f = Path.Combine(dir, rel);
                if (!Measure(f, out int w, out int h)) continue;
                double k = Shrink(rel, w, h);   // one that is only a little too large is not worth touching
                if (k < .8) Pictures.Add(new Large { File = rel, W = w, H = h, Size = new FileInfo(f).Length, ToW = Math.Max(1, (int)Math.Round(w * k)), ToH = Math.Max(1, (int)Math.Round(h * k)) });
            }
        }

        private double Shrink(string rel, int w, int h)
        {
            string id = Item.Format.Id, name = Path.GetFileNameWithoutExtension(rel).ToLowerInvariant();
            // Books are printed 1700 pixels high in the game. A page may be a picture across two of them, so its width does not count.
            if (rel.StartsWith("pages", StringComparison.OrdinalIgnoreCase)) return (double)PictureUse.Most / h;
            int most = Item.Format.IsSurface ? Pic.MaxSide : id.StartsWith("dakimakura") && name == "cover" ? 2400 : PictureUse.Most;
            // Where the game shows only the middle of a picture, that part has to stay large enough, not the whole.
            PictureUse use = Item.Format.IsSurface ? null : name == "cover" || name == "pack" || name == "header" ? PictureUse.Cover(Item) : PictureUse.Sides(Item).FirstOrDefault(u => u.Side == name) ?? (Item.Format.IsSet ? PictureUse.Entry(Item) : null);
            if (use == null || use.Cut || use.Loose) return (double)most / Math.Max(w, h);
            double high = Math.Min(h, w / use.Real);
            return Math.Min(most / Math.Max(high, high * use.Real), (double)Pic.MaxSide / Math.Max(w, h));
        }

        /// The size of a PNG or JPG from its first bytes, without reading the picture.
        public static bool Measure(string file, out int w, out int h)
        {
            w = h = 0;
            try
            {
                using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    int Two() { int a = s.ReadByte(), b = s.ReadByte(); if (b < 0) throw new EndOfStreamException(); return a << 8 | b; }
                    int first = Two();
                    if (first == 0x8950) { s.Position = 16; w = Two() << 16 | Two(); h = Two() << 16 | Two(); return w > 0 && h > 0; }
                    if (first != 0xFFD8) return false;
                    while (true)
                    {
                        int b = s.ReadByte(); if (b < 0) return false; if (b != 0xFF) continue;
                        while (b == 0xFF) b = s.ReadByte();
                        if (b < 0 || b == 0xD9 || b == 0xDA) return false;
                        if (b == 0 || b == 1 || b >= 0xD0 && b <= 0xD8) continue;
                        int length = Two();
                        if (b >= 0xC0 && b <= 0xCF && b != 0xC4 && b != 0xC8 && b != 0xCC) { s.ReadByte(); h = Two(); w = Two(); return w > 0 && h > 0; }
                        s.Position += length - 2;
                    }
                }
            }
            catch (Exception) { return false; }
        }

        /// One picture. A page of fine dots can become a slightly larger file, but takes far less memory in the game all the same.
        public void Make(Large p)
        {
            string file = Path.Combine(Dir, p.File), keep = Path.Combine(Home, p.File);
            byte[] was = File.ReadAllBytes(file);
            Pic whole = Pic.Of(was), small = whole.Scaled(p.ToW, p.ToH);
            byte[] now = small.Bytes;

            // The original is safe before anything changes. One from an earlier time is the better one, unless the picture was replaced since.
            var notes = Notes(); string mark = Artwork.Mark(was), made = Artwork.Mark(now);
            if (!(notes.TryGetValue(p.File, out string last) && last == mark && File.Exists(keep)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(keep));
                File.WriteAllBytes(keep, was);
                if (!File.ReadAllBytes(keep).SequenceEqual(was)) throw new Exception("The original of " + p.File + " could not be kept, so nothing was changed.");
            }
            // Written down first, so that a stop in between never leaves an original that nobody knows of.
            notes[p.File] = made; Write(notes);
            Swap(file, now); Marks(mark, made);
        }

        /// All originals back in their places. A picture that was changed since then stays as it is, and its original stays kept.
        public int Restore(out int left)
        {
            int n = 0; var notes = Notes();
            foreach (string rel in notes.Keys.ToList())
            {
                string file = Path.Combine(Dir, rel), keep = Path.Combine(Home, rel);
                if (!File.Exists(keep)) { notes.Remove(rel); continue; }
                byte[] was = File.ReadAllBytes(keep);
                string here = File.Exists(file) ? Artwork.Mark(File.ReadAllBytes(file)) : null, old = Artwork.Mark(was);
                if (here != notes[rel] && here != old) continue;
                if (here != old) { Swap(file, was); Marks(here, old); }
                File.Delete(keep); notes.Remove(rel); n++;
            }
            left = notes.Count;
            Write(notes);
            if (left == 0) Clear();
            return n;
        }

        /// The kept originals go to the Recycle Bin.
        public void Forget() { if (Directory.Exists(Home)) Item.Recycle(Home, true); }

        private void Clear()
        {
            if (File.Exists(List)) File.Delete(List);
            if (!Directory.Exists(Home)) return;
            foreach (string d in Directory.GetDirectories(Home, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            if (!Directory.EnumerateFileSystemEntries(Home).Any()) Directory.Delete(Home);
        }

        /// Text put on a picture in the editor is kept together with the mark of the finished picture. It has to know the new one.
        private void Marks(string from, string to)
        {
            string edit = Path.Combine(Dir, "edit");
            if (!Directory.Exists(edit)) return;
            foreach (string f in Directory.GetFiles(edit, "*.json"))
            {
                string s = File.ReadAllText(f);
                // only the mark changes, so that bringing back the original gives the very same file
                if (from == null || !(Json.At(Json.Read(s), "made") as string == from) || !s.Contains(from)) continue;
                Swap(f, new UTF8Encoding(false).GetBytes(s.Replace(from, to)));
            }
        }

        // ---- list.txt: for each picture the mark of the small one that was put in its place

        private Dictionary<string, string> Notes()
        {
            var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(List)) foreach (string l in File.ReadAllLines(List)) { int at = l.IndexOf('|'); if (at > 0) all[l.Substring(at + 1)] = l.Substring(0, at); }
            return all;
        }
        private void Write(Dictionary<string, string> notes) { if (Directory.Exists(Home)) Swap(List, new UTF8Encoding(false).GetBytes(string.Join("\n", notes.Select(n => n.Value + "|" + n.Key)))); }

        private static void Swap(string path, byte[] bytes)
        {
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        // ---- for both editors

        public const string Title = "Shrink large pictures";
        public const string About = "Pictures larger than the game can show only take up room. They are made smaller here: nothing is cut off, their proportions stay, and text is as readable in the game as before. The originals are kept.";
        public static string Mb(long b) => (b / 1e6).ToString(b < 9.95e6 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
        public string Note
        {
            get
            {
                var s = new List<string>();
                if (Pictures.Count > 0) { Large p = Pictures.OrderByDescending(x => (long)x.W * x.H).First(); s.Add((Pictures.Count == 1 ? "1 large picture" : Pictures.Count + " large pictures") + ", " + Mb(Size) + ". " + (Pictures.Count == 1 ? "" : "Largest: ") + p.W + " x " + p.H + ", will be " + p.ToW + " x " + p.ToH + "."); }
                if (Originals > 0) s.Add((Originals == 1 ? "1 original" : Originals + " originals") + " kept, " + Mb(OriginalsSize) + ".");
                return string.Join(" ", s);
            }
        }
        /// Every item with something to shrink, or with originals.
        public static List<Slim> Find() => ItemFolders.All().Select(d => new Slim(d)).Where(s => s.Item.Problem == null && s.Pictures.Count > 0 || s.Originals > 0).ToList();

        public class Job { public int Done, Failed; public long Saved; public string Error; public List<string> Dirs = new List<string>();
            public string Text => (Done == 0 ? "No picture was made smaller." : (Done == 1 ? "1 picture was" : Done + " pictures were") + " made smaller" + (Saved > 50000 ? ", " + Mb(Saved) + " less" : "") + ". The originals are kept.") + (Failed > 0 ? " " + Failed + " could not be changed: " + Error : ""); }
        /// One picture at a time, so that the window can show how far it is.
        public static IEnumerable<string> Run(List<Slim> some, Job job)
        {
            int all = some.Sum(s => s.Pictures.Count), n = 0;
            foreach (Slim s in some)
            {
                foreach (Large p in s.Pictures)
                {
                    yield return "Picture " + ++n + " of " + all + "\u2026";
                    try { s.Make(p); job.Done++; job.Saved += p.Size - new FileInfo(Path.Combine(s.Dir, p.File)).Length; if (!job.Dirs.Contains(s.Dir)) job.Dirs.Add(s.Dir); }
                    catch (Exception e) { job.Failed++; job.Error = e.Message; }
                }
            }
        }
    }
}
