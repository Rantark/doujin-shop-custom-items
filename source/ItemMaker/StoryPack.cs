using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ItemMaker
{
    /// A series with its characters, scenes and style in one file, for other people.
    public class StoryPack
    {
        /// Somebody or something from the file, and what is here already.
        public class Part
        {
            public Saved Saved; public string Stem; public bool Place;
            public Saved Have;                         // the one here with the same name
            public bool Same;                          // and it is just the same
        }

        public Saved Series; public ComfyStyle Style;  // Style: only one the person made, the ready ones are known by name
        public readonly List<Part> Parts = new List<Part>();
        public Saved Have; public bool Nothing { get; private set; }   // the series here with the same name; and whether everything is here
        /// Somebody else has a name from the file, so it has to be said who stays.
        public bool Clash => Parts.Any(p => p.Have != null && !p.Same);

        private const string Mark = "custom_items_series", Main = "series.json";
        private const long MostPicture = 60000000, MostText = 2000000, MostAll = 600000000; private const int MostParts = 400;
        public const string Filter = "Zip file|*.zip";

        // ---- writing

        public static string FileName(Saved s) => Import.CleanName(s.Name + " series") + ".zip";
        /// The LoRA that somebody else has to get by themselves, null for none.
        public static string Lora(ComfySettings set, Saved s) { ComfyStyle t = set.Styles.FirstOrDefault(x => x.Name == s.Style); return t != null && t.Lora.Length > 0 ? t.Lora : null; }

        public static void Write(PictureWork work, Saved s, string to, bool notes)
        {
            string tmp = to + ".tmp";
            try
            {
                using (var f = new FileStream(tmp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
                {
                    void Put(string name, byte[] b, bool pack) { using (Stream o = z.CreateEntry(name, pack ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open()) o.Write(b, 0, b.Length); }
                    void Words(string name, string t) => Put(name, new UTF8Encoding(false).GetBytes(t), true);
                    void Picture(string name, byte[] b) { if (b != null) Put(name + (Jpeg(b) ? ".jpg" : ".png"), Clean(b), false); }
                    Saved One(Saved x) { Saved c = x.Copy(); if (!notes) c.Note = ""; return c; }

                    Put("How to add this series.txt", new UTF8Encoding(true).GetBytes("This is a series for the Item Maker of the Custom Items mod for Doujin Shop Simulator.\r\nGet the mod here: https://github.com/Rantark/doujin-shop-custom-items\r\n\r\nOpen the Item Maker, in the game or on the desktop, press Characters and series, then Open a series file, and choose this zip file.\r\n"), true);
                    Saved main = One(s); main.Cast.Clear(); main.Places.Clear();
                    foreach (bool places in new[] { false, true })
                        foreach (string stem in s.Members(places))
                        {
                            Saved m = (places ? work.Places : work.People).Find(stem); if (m == null || main.Members(places).Contains(m.Stem)) continue;
                            string name = (places ? "Scenes/" : "Characters/") + m.Stem; main.Members(places).Add(m.Stem);
                            Words(name + ".json", One(m).Write()); Picture(name, m.Picture); Picture(name + "_sheet", m.Sheet);
                        }
                    var j = new Dictionary<string, object> { { Mark, 1 } }; foreach (var kv in Json.Map(Json.Read(main.Write()))) j[kv.Key] = kv.Value; j.Remove("looks");
                    if (work.Set.Styles.FirstOrDefault(x => x.Name == s.Style) is ComfyStyle t) j["style_words"] = new Dictionary<string, object> { { "words", t.Words }, { "lora", t.Lora }, { "strength", t.Strength } };
                    Words(Main, Json.Write(j)); Picture("series", s.Picture);
                }
                if (File.Exists(to)) File.Delete(to);
                File.Move(tmp, to);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }

        // ---- pictures

        private static bool Jpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static bool IsPng(byte[] b) => b.Length > 33 && b.Take(8).SequenceEqual(Png);
        private static int Int(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        private static readonly string[] Needed = { "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "sBIT", "bKGD", "pHYs" };

        /// The picture without what is written inside the file: ComfyUI puts the whole workflow there, and a phone the place where a photo was taken.
        internal static byte[] Clean(byte[] b)
        {
            if (b == null) return null;
            var o = new MemoryStream(b.Length);
            if (IsPng(b))
            {
                o.Write(b, 0, 8);
                for (int i = 8; i + 12 <= b.Length;)
                {
                    int n = Int(b, i); if (n < 0 || n > b.Length - i - 12) return b;
                    string kind = Encoding.ASCII.GetString(b, i + 4, 4); if (Needed.Contains(kind)) o.Write(b, i, n + 12);
                    i += n + 12; if (kind == "IEND") return o.ToArray();
                }
                return b;
            }
            if (Jpeg(b))
            {
                o.Write(b, 0, 2);
                for (int i = 2; i + 4 <= b.Length;)
                {
                    if (b[i] != 0xFF) return b;
                    int kind = b[i + 1]; if (kind == 0xFF) { i++; continue; }
                    if (kind == 0xDA) { o.Write(b, i, b.Length - i); return o.ToArray(); }
                    int n = (b[i + 2] << 8 | b[i + 3]) + 2; if (n < 4 || i + n > b.Length) return b;
                    // of the notes only the ones about the colours stay
                    if (!(kind >= 0xE0 && kind <= 0xEF || kind == 0xFE) || kind == 0xE0 || kind == 0xE2 || kind == 0xEE) o.Write(b, i, n);
                    i += n;
                }
            }
            return b;
        }

        // ---- reading

        /// Whether an unpacked folder is a series and not items.
        internal static bool Is(string dir) { try { string f = Path.Combine(dir, Main); return File.Exists(f) && Json.At(Json.Read(File.ReadAllText(f)), Mark) != null; } catch (Exception) { return false; } }

        /// Reads a file somebody shared. Nothing is written yet, and only what belongs to a series is looked at.
        public static StoryPack Read(string path, PictureWork work)
        {
            var p = new StoryPack(); long all = 0;
            try
            {
                using (var z = new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read))
                {
                    var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase); foreach (ZipArchiveEntry e in z.Entries) files[e.FullName.Replace('\\', '/')] = e;
                    byte[] Bytes(string name, long most)
                    {
                        if (!files.TryGetValue(name, out ZipArchiveEntry e)) return null;
                        using (Stream s = e.Open()) using (var o = new MemoryStream())
                        {
                            var part = new byte[81920]; for (int n; (n = s.Read(part, 0, part.Length)) > 0;) { all += n; if (o.Length + n > most || all > MostAll) throw new Exception("This file is too large to be a series."); o.Write(part, 0, n); }
                            return o.ToArray();
                        }
                    }
                    string Words(string name) => Bytes(name, MostText) is byte[] b ? Encoding.UTF8.GetString(b).TrimStart('\uFEFF') : null;
                    byte[] Picture(string name) => new[] { ".png", ".jpg" }.Select(e => Bytes(name + e, MostPicture)).FirstOrDefault(b => b != null && Fine(b)) is byte[] x ? Clean(x) : null;

                    object j = null; try { j = Words(Main) is string t ? Json.Read(t) : null; } catch (ArgumentException) { } catch (InvalidOperationException) { }
                    object mark = Json.At(j, Mark); if (mark == null) throw new Exception("This file has no series in it. If it has items, use Import in the main window.");
                    if (!Json.Number(mark) || Convert.ToDouble(mark) > 1) throw new Exception("This file was made with a newer version of the mod. Update yours first.");
                    p.Series = Saved.Parse(j); if (p.Series == null) throw new Exception("The series in this file has no name.");
                    Fit(p.Series); p.Series.Words = ""; p.Series.Picture = Picture("series");
                    if (Json.At(j, "style_words") is object w && p.Series.Style.Trim().Length > 0)
                        p.Style = new ComfyStyle { Name = p.Series.Style.Trim(), Words = Json.At(w, "words") as string ?? "", Lora = Json.At(w, "lora") as string ?? "", Strength = Json.Number(Json.At(w, "strength")) ? Math.Max(-5, Math.Min(5, Convert.ToDouble(Json.At(w, "strength")))) : .8 };
                    foreach (bool places in new[] { false, true })
                        foreach (string stem in p.Series.Members(places).Take(MostParts))
                        {
                            string name = (places ? "Scenes/" : "Characters/") + stem; Saved s = null;
                            try { if (Words(name + ".json") is string t) s = Saved.Parse(Json.Read(t)); } catch (ArgumentException) { } catch (InvalidOperationException) { }
                            if (s == null) continue;
                            Fit(s); s.Picture = Picture(name); if (!places) s.Sheet = Picture(name + "_sheet");
                            if (places ? s.Words.Trim().Length == 0 && s.Picture == null : s.Looks.Length == 0) continue;
                            p.Parts.Add(new Part { Saved = s, Stem = stem, Place = places });
                        }
                }
            }
            catch (InvalidDataException) { throw new Exception(Path.GetFileName(path) + " is not a zip file, or it is damaged."); }
            p.Compare(work); return p;
        }
        private static bool Fine(byte[] b) => Jpeg(b) || IsPng(b) && Int(b, 16) > 0 && Int(b, 20) > 0 && (long)Int(b, 16) * Int(b, 20) <= 100000000;
        private static void Fit(Saved s)
        {
            string Short(string t) { t = Regex.Replace(t, "\\s+", " ").Trim(); return t.Length > 40 ? t.Substring(0, 40).Trim() : t; }
            s.Name = Short(s.Name); s.Outfits.RemoveAll(o => o.Words.Trim().Length == 0); foreach (Outfit o in s.Outfits) o.Name = Short(o.Name);
        }

        // ---- adding

        private static bool Equal(byte[] a, byte[] b) => a == b || a != null && b != null && a.SequenceEqual(b);
        private static bool Alike(Saved mine, Saved theirs)
        {
            Saved m = mine.Copy(), t = theirs.Copy(); if (t.Note.Trim().Length == 0) m.Note = "";   // shared without the notes
            foreach (Saved s in new[] { m, t }) { s.Name = s.Name.ToLowerInvariant(); s.Cast.Clear(); s.Places.Clear(); s.Earlier.Clear(); }
            return m.Write() == t.Write() && Equal(Clean(mine.Picture), theirs.Picture) && Equal(Clean(mine.Sheet), theirs.Sheet);
        }
        private static Saved Named(SavedList l, string name) => l.All.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        private void Compare(PictureWork work)
        {
            foreach (Part p in Parts) { p.Have = Named(p.Place ? work.Places : work.People, p.Saved.Name); p.Same = p.Have != null && Alike(p.Have, p.Saved); }
            Have = Named(work.Series, Series.Name); Nothing = Have != null && Parts.All(p => p.Same && Have.Members(p.Place).Contains(p.Have.Stem));
        }
        private static string Free(string name, Func<string, bool> taken) { string free = name; for (int i = 2; taken(free); i++) { string end = " " + i; free = (name.Length + end.Length > 40 ? name.Substring(0, 40 - end.Length).Trim() : name) + end; } return free; }

        /// Puts everything into the lists here and gives back the series. Nothing that is here is changed, except that a series with the same name gets the new members.
        public Saved Add(PictureWork work, bool both)
        {
            var made = new List<(SavedList, Saved)>(); ComfyStyle style = null;
            try
            {
                Saved to = Have != null && !both ? Have.Copy() : Series.Copy(); if (to.File == null) { to.Cast.Clear(); to.Places.Clear(); }
                foreach (Part p in Parts)
                {
                    SavedList l = p.Place ? work.Places : work.People; Saved s = p.Same || p.Have != null && !both ? p.Have : null;
                    if (s == null) { s = p.Saved.Copy(); s.Name = Free(s.Name, n => Named(l, n) != null); l.Keep(s, null, false); made.Add((l, s)); }
                    if (!to.Members(p.Place).Contains(s.Stem)) to.Members(p.Place).Add(s.Stem);
                }
                if (to.File != null) { if (to.Differs(Have)) work.Series.Keep(to, Have, false); return to; }
                if (Style != null)
                {
                    ComfyStyle mine = work.Set.AllStyles.FirstOrDefault(x => string.Equals(x.Name, Style.Name, StringComparison.OrdinalIgnoreCase));
                    if (mine != null && mine.Words == Style.Words && mine.Lora == Style.Lora && Math.Abs(mine.Strength - Style.Strength) < .001) to.Style = mine.Name;
                    else if (Style.Words.Trim().Length > 0 || Style.Lora.Length > 0)
                    {
                        style = Style.Copy(); style.Name = Free(style.Name, n => work.Set.AllStyles.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)));
                        work.Set.Styles.Add(style); to.Style = style.Name;
                    }
                }
                to.Name = Free(to.Name, n => Named(work.Series, n) != null); work.Series.Keep(to, null, false); if (style != null) work.Set.Save();
                return to;
            }
            catch (Exception)
            {
                // all of it or nothing
                foreach (var (l, s) in made) try { l.Drop(s); } catch (Exception) { }
                if (style != null) work.Set.Styles.Remove(style); throw;
            }
        }

        // ---- what to say about it

        public static readonly string[] Ways = { "Use mine", "Keep both" }, WayHints = { "The series uses the ones you have. Theirs are left out.", "Theirs are added with a number after the name. Yours stay as they are." };

        public string About(Part p) => p.Have == null ? "New" : p.Same ? "You have it" : "You have another one";
        public string Tells(ComfySettings set)
        {
            var t = new List<string>();
            if (Nothing) t.Add("You have all of this already.");
            else if (Have != null) t.Add("You have a series with this name.");
            if (Style != null && !set.Styles.Any(x => string.Equals(x.Name, Style.Name, StringComparison.OrdinalIgnoreCase))) t.Add("It brings its style \u201C" + Style.Name + "\u201D.");
            if (Style != null && Style.Lora.Length > 0) t.Add("The style uses the LoRA " + Style.Lora + ", which is not in the file. Get it yourself and put it into ComfyUI, or choose another style.");
            return string.Join(" ", t);
        }
    }
}
