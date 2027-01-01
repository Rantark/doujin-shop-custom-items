using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ItemMaker
{
    /// What a folder of items tells about itself in its pack.json: its name, who made it, and which version it is.
    public class PackInfo
    {
        public const string FileName = "pack.json";
        public string Name = "", Author = "", Version = "", Url = "";   // Url: where updates are
        public string About => Name + (Author.Length > 0 ? " by " + Author : "") + (Version.Length > 0 ? ", version " + Version : "");
        public byte[] Bytes { get { var d = new Dictionary<string, object> { ["name"] = Name, ["author"] = Author, ["version"] = Version }; if (Url.Length > 0) d["url"] = Url; return new UTF8Encoding(false).GetBytes(JsonText.Write(d)); } }
        public bool Same(PackInfo o) => o != null && Name.Equals(o.Name, StringComparison.OrdinalIgnoreCase) && Author.Equals(o.Author, StringComparison.OrdinalIgnoreCase);

        /// Null when a folder has none, or when its pack.json belongs to some other program.
        public static PackInfo Read(string folder)
        {
            try
            {
                string f = Path.Combine(folder, FileName); if (!File.Exists(f) || new FileInfo(f).Length > 100000) return null;
                if (!(Json.Read(File.ReadAllText(f).TrimStart('\uFEFF')) is Dictionary<string, object> d) || d.Values.Any(v => v is object[] || v is Dictionary<string, object>)) return null;
                string T(string k) => d.TryGetValue(k, out object v) && v != null ? Clean(Convert.ToString(v, CultureInfo.InvariantCulture)) : "";
                var p = new PackInfo { Name = T("name"), Author = T("author"), Version = T("version"), Url = d.TryGetValue("url", out object at) ? Link(at as string) ?? "" : "" }; return p.Name.Length > 0 ? p : null;
            }
            catch (Exception) { return null; }
        }
        public static string Clean(string s) { s = Regex.Replace(s ?? "", "\\s+", " ").Trim(); return s.Length > 100 ? s.Substring(0, 100).Trim() : s; }
        /// The nearest one around an item, and the folder it lies in.
        public static PackInfo Around(string dir, out string folder)
        {
            for (folder = ItemFolders.Under(dir); folder.Length > 0; folder = Folds.Outer(folder)) if (Read(Folders.Full(folder)) is PackInfo p) return p;
            // a folder from before there were packs is one by its name
            folder = ItemFolders.Under(dir).Split('/')[0]; return folder.Length > 0 ? new PackInfo { Name = Folds.Name(folder), Version = "1.0.0" } : null;
        }

        /// What single items are called in a zip. They are single items again where they are imported.
        public static PackInfo Single => new PackInfo { Name = "Other", Author = "Unknown", Version = "1.0.0" };
        public void Store(string folder)
        {
            if (File.Exists(Path.Combine(folder, FileName)) && Read(folder) == null) throw new Exception("There is a " + FileName + " of another program in this folder.");
            File.WriteAllBytes(Path.Combine(folder, FileName), Bytes);
        }
        public PackInfo Copy() => (PackInfo)MemberwiseClone();
        /// The version after this one: 1.0.0, 1.1.0, 1.2.0. One without a number stays.
        public static string Next(string version)
        {
            Match m = Regex.Match(version ?? "", "^([^0-9]*)([0-9]{1,8})(?:\\.([0-9]{1,8}))?((?:\\.[0-9]+)*)(.*)$"); if (!m.Success) return string.IsNullOrEmpty(version) ? "1.0.0" : version;
            return m.Groups[1].Value + m.Groups[2].Value + "." + (m.Groups[3].Success ? int.Parse(m.Groups[3].Value) + 1 : 1) + Regex.Replace(m.Groups[4].Value, "[0-9]+", "0") + m.Groups[5].Value;
        }
        /// Only the address of a web page, or nothing. Null when it is something else.
        public static string Link(string s)
        {
            s = (s ?? "").Trim(); if (s.Length == 0) return ""; if (!s.Contains("://")) s = "https://" + s;
            return s.Length <= 500 && Uri.TryCreate(s, UriKind.Absolute, out Uri u) && (u.Scheme == "https" || u.Scheme == "http") && u.Host.Contains(".") ? u.AbsoluteUri : null;
        }
        public static void Remember(string author) => Me = author ?? "";

        private static string Own { get { string config = Path.GetFullPath(Path.Combine(ItemFolders.Root, "..", "..", "..", "config")); return Path.Combine(Directory.Exists(config) ? config : Path.GetFullPath(Path.Combine(ItemFolders.Root, "..")), "CustomItems.Author.txt"); } }
        /// The name the person put on their last pack.
        internal static string Me { get { try { return File.Exists(Own) ? Clean(File.ReadAllText(Own)) : ""; } catch (Exception) { return ""; } } set { try { if (value.Length > 0 && value != Me) File.WriteAllText(Own, value); } catch (Exception) { } } }
    }

    /// Items packed into one zip for other people.
    public static class Export
    {
        private static readonly string[] Types = { ".json", ".png", ".jpg", ".jpeg", ".glb", ".gltf", ".vrm", ".obj", ".mtl", ".stl", ".bin" };
        /// Only what an item is made of: never a program, whatever lies in the folder.
        internal static bool Belongs(string file) => Types.Contains(Path.GetExtension(file).ToLowerInvariant()) && !Path.GetFileName(file).StartsWith(".");

        /// The files of an item folder, as "pages/1.png".
        internal static List<string> Files(string dir)
        {
            string root = Path.GetFullPath(dir).TrimEnd('\\', '/');
            return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Where(Belongs).Select(f => f.Substring(root.Length + 1).Replace('\\', '/')).Where(f => !f.Split('/').Any(p => p.StartsWith(".")) && !f.StartsWith("pages.new/", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        }

        /// Where items lie, seen from the game's folder. Zips are laid out like this, so they can also be unzipped right into it.
        public const string Home = "BepInEx/plugins/CustomItems/Items/";
        /// The items of one pack. Folder is where the pack lies here, null for single items.
        public class Parcel { public PackInfo Info; public string Folder; public List<Item> Items = new List<Item>(); }
        /// Every pack stays a pack of its own. One inside another goes along with it, when that has something in it as well. The single items come last.
        public static List<Parcel> Split(List<Item> items)
        {
            var near = items.Select(i => PackInfo.Around(i.Dir, out string f) != null ? f : null).ToList(); var all = new HashSet<string>(near.Where(f => f != null), StringComparer.OrdinalIgnoreCase); var list = new List<Parcel>();
            for (int n = 0; n < items.Count; n++)
            {
                string f = near[n]; if (f != null) for (string o = Folds.Outer(f); o.Length > 0; o = Folds.Outer(o)) if (all.Contains(o)) f = o;
                Parcel p = list.FirstOrDefault(x => string.Equals(x.Folder, f, StringComparison.OrdinalIgnoreCase)); if (p == null) list.Add(p = new Parcel { Folder = f, Info = f != null ? PackInfo.Around(Path.Combine(Folders.Full(f), "x"), out _) : PackInfo.Single }); p.Items.Add(items[n]);
            }
            foreach (Parcel p in list) if (p.Folder != null && PackInfo.Read(Folders.Full(p.Folder)) == null) p.Info.Author = PackInfo.Me;
            return list.OrderBy(p => p.Folder == null).ThenBy(p => p.Info.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        /// "2 packs and 1 item"
        public static string Words(int packs, int items) => string.Join(" and ", new[] { packs == 0 ? null : packs == 1 ? "1 pack" : packs + " packs", items == 0 && packs > 0 ? null : items == 1 ? "1 item" : items + " items" }.Where(w => w != null));
        /// What a pack is, under its name. `next` shows the version it gets.
        public static string Tell(Parcel p, bool next)
        {
            string v = p.Info.Version, n = PackInfo.Next(v); int k = p.Items.Count;
            return (k == 1 ? "1 item" : k + " items") + (p.Info.Author.Length > 0 ? ", by " + p.Info.Author : "") + (next ? (n == v ? ", version " + v + " has no number to raise" : ", version " + (v.Length > 0 ? v + " \u2192 " : "") + n) : v.Length > 0 ? ", version " + v : "");
        }
        public static string FileName(List<Item> items)
        {
            List<Parcel> l = Split(items); bool single = l.All(p => p.Folder == null); return (items.Count == 1 && single ? Import.CleanName(items[0].Name) : single ? "My items" : l.Count == 1 ? Import.CleanName(l[0].Info.Name) : "My packs") + ".zip";
        }
        /// With `next`, the packs get their next version, in the zip and here.
        public static void Write(List<Item> all, string to, bool editable, bool next = false)
        {
            string tmp = to + ".tmp"; List<Parcel> parcels = Split(all); var tops = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Parcel p in parcels) if (p.Folder != null && next) p.Info.Version = PackInfo.Next(p.Info.Version);
            try
            {
                using (var f = new FileStream(tmp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
                {
                    void Put(string name, byte[] b, bool pack) { using (Stream s = z.CreateEntry(name, pack ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open()) s.Write(b, 0, b.Length); }
                    foreach (Parcel p in parcels)
                    {
                        List<Item> items = p.Items; string called = Import.CleanName(p.Info.Name), top = called; for (int n = 2; !tops.Add(top); n++) top = called + "-" + n; top = Home + top + "/";
                        Put(top + PackInfo.FileName, p.Info.Bytes, true);
                        Put(top + "How to add these items.txt", new UTF8Encoding(true).GetBytes("These are items for Doujin Shop Simulator with the Custom Items mod.\r\nGet the mod here: https://github.com/Rantark/doujin-shop-custom-items\r\n\r\nOpen the Item Maker, in the game or on the desktop, press Import and choose the zip file. Or unzip it into the folder of the game, where DoujinShopSimulator.exe is.\r\n\r\nItems: " + string.Join(", ", items.Select(i => i.Name)) + "\r\n"), true);
                        int skip = (p.Folder ?? "").Length;
                        // folders inside that are packs of their own, from somebody else for example, keep their names
                        foreach (string sub in items.SelectMany(i => { var up = new List<string>(); for (string u = ItemFolders.Under(i.Dir); u.Length > skip; u = Folds.Outer(u)) up.Add(u); return up; }).Distinct(StringComparer.OrdinalIgnoreCase))
                            if (PackInfo.Read(Folders.Full(sub)) is PackInfo inner) Put(top + string.Join("/", sub.Substring(skip).Trim('/').Split('/').Select(x => x.TrimStart('_'))) + "/" + PackInfo.FileName, inner.Bytes, true);
                        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (Item i in items)
                        {
                            string under = ItemFolders.Under(i.Dir).Substring(skip).Trim('/');
                            string home = string.Join("/", (under + "/" + Path.GetFileName(i.Dir)).Split('/').Where(x => x.Length > 0).Select(x => x.TrimStart('_'))), free = home;
                            for (int n = 2; !used.Add(free); n++) free = home + "-" + n;
                            foreach (string rel in Files(i.Dir))
                            {
                                if (!editable && rel.StartsWith("edit/", StringComparison.OrdinalIgnoreCase)) continue;
                                byte[] b = File.ReadAllBytes(Path.Combine(i.Dir, rel));
                                // With its id written down it stays the same item, whatever its folder is called later.
                                if (rel == "item.json") b = Import.WithId(Json.Read(Encoding.UTF8.GetString(b).TrimStart('\uFEFF')) as Dictionary<string, object> ?? throw new Exception(i.Name + " has no readable item.json."), ItemFolders.IdOf(i.Dir));
                                Put(top + free + "/" + rel, b, !Regex.IsMatch(rel, "\\.(png|jpe?g)$", RegexOptions.IgnoreCase));
                            }
                        }
                    }
                }
                if (File.Exists(to)) File.Delete(to);
                File.Move(tmp, to);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
            // a folder without a pack.json has one from now on
            foreach (Parcel p in parcels) if (p.Folder != null && (next || !File.Exists(Path.Combine(Folders.Full(p.Folder), PackInfo.FileName)))) p.Info.Store(Folders.Full(p.Folder));
        }
    }

    public enum Known { Skip, Replace, Both }

    /// Finds items in a zip or in any folder, also ones that were not made with this program, and adds the chosen ones.
    public class Import : IDisposable
    {
        public class Found
        {
            public string Title, Type, Id, Note = "", Problem;
            public bool Take = true, Same;
            public string Have;                   // the folder of an item here with the same id
            public string Under = "", Folder;     // where it lies in what was chosen
            internal Dictionary<string, object> Data;
            internal readonly Dictionary<string, string> Files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // name in the item -> file
            public string Picture => new[] { "cover.png", "cover.jpg", "cover.jpeg", "pack.jpg", "pack.png", "header.jpg", "header.png" }.Select(n => Files.TryGetValue(n, out string f) ? f : null).FirstOrDefault(f => f != null);
            public bool Can => Problem == null;
        }

        public readonly List<Found> Items = new List<Found>();
        public string Name = "";
        /// What people choose from: a whole pack, or a single item. Info is null for a single item.
        public class Group
        {
            public PackInfo Info; public List<Found> Items = new List<Found>(); internal HashSet<Found> Wanted;
            public string Name => Info?.Name ?? Items[0].Title;
            public bool Can => Items.Any(f => f.Can && !f.Same);
            public bool Take => Items.Any(f => f.Take);
            /// Takes what was wanted at first: not what is here already, and not every bare picture. Those only when there is nothing else.
            public void Set(bool on) { bool any = Items.Any(Wanted.Contains); foreach (Found f in Items) f.Take = on && f.Can && !f.Same && (!any || Wanted.Contains(f)); }
            public string Picture => Items.Select(f => f.Picture).FirstOrDefault(p => p != null);
            public string About => Info == null ? Items[0].Type : (Items.Count == 1 ? "1 item" : Items.Count + " items") + (Info.Author.Length > 0 ? ", by " + Info.Author : "") + (Info.Version.Length > 0 ? ", version " + Info.Version : "");
            public string Note
            {
                get
                {
                    if (Info == null) { Found f = Items[0]; return f.Problem ?? (f.Same ? "You already have this one." : f.Have != null ? "You have another version of it. " + f.Note : f.Note); }
                    int same = Items.Count(f => f.Same), other = Items.Count(f => f.Can && f.Have != null && !f.Same), bad = Items.Count(f => !f.Can), bare = Items.Count(f => f.Can && !f.Same && !Wanted.Contains(f));
                    if (same == Items.Count) return "You already have all of it.";
                    return string.Join(" ", new[] { same > 0 ? "You already have " + same + " of them." : null, other > 0 ? "You have another version of " + other + "." : null, bare > 0 && bare < Items.Count ? bare + " are left out: switched off, or only a picture." : null, bad > 0 ? bad + " cannot be used. " + Items.First(f => !f.Can).Problem : null }.Where(x => x != null).Concat(Items.Count <= 3 ? Items.Select(f => f.Note).Where(x => x.Length > 0) : new string[0]));
                }
            }
        }
        public readonly List<Group> Groups = new List<Group>();
        private void Sort()
        {
            var wanted = new HashSet<Found>(Items.Where(f => f.Take && f.Can)); var by = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase); bool many = Items.Count(f => Top(f.Under) == null) > 1; var single = new List<Group>();
            foreach (Found f in Items)
            {
                string t = Top(f.Under); PackInfo p = t != null ? packs[t] : many ? new PackInfo { Name = Name } : null; if (p != null && p.Same(PackInfo.Single)) p = null;
                if (p == null) { single.Add(new Group { Items = { f }, Wanted = wanted }); continue; }
                if (!by.TryGetValue(t ?? "*", out Group g)) { by[t ?? "*"] = g = new Group { Info = p, Wanted = wanted }; Groups.Add(g); }
                g.Items.Add(f);
            }
            Groups.AddRange(single);
        }
        private readonly Dictionary<string, PackInfo> packs = new Dictionary<string, PackInfo>(StringComparer.OrdinalIgnoreCase);   // folder in what was chosen -> its pack.json
        /// The packs it is made of, for people. Null when nothing says so.
        public string About { get { List<string> l = packs.OrderBy(p => p.Key.Length).Select(p => p.Value.About).Distinct().ToList(); return l.Count == 0 ? null : "Pack: " + string.Join("; ", l.Take(3)) + (l.Count > 3 ? " and " + (l.Count - 3) + " more" : "") + "."; } }
        /// Where the packs say that their updates are.
        public string Links { get { string s = string.Concat(packs.Values.Select(p => p.Url).Where(u => u.Length > 0).Distinct().Take(3).Select(u => " Updates: " + u)).Trim(); return s.Length > 0 ? s : null; } }
        public bool Cut { get; private set; }     // there was more than it looks through
        private string temp, root; private int dirs;
        private const int MostDirs = 20000, MostItems = 2000;
        private static readonly string[] Pics = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp" };

        /// Free bytes on the drive a folder lies on; long.MaxValue when the drive cannot be read (then the copy itself fails if there is no room).
        private static long FreeFor(string folder)
        {
            try { return new DriveInfo(Path.GetFullPath(folder)).AvailableFreeSpace; }
            catch (Exception) { return long.MaxValue; }
        }

        public static Import Read(string path)
        {
            var i = new Import();
            try { i.Open(path); return i; } catch (Exception) { i.Dispose(); throw; }
        }

        private void Open(string path)
        {
            path = Path.GetFullPath(path);
            if (Directory.Exists(path))
            {
                root = path.TrimEnd('\\', '/'); Name = Path.GetFileName(root);
                string mine = Path.GetFullPath(ItemFolders.Root);
                if ((root + "\\").StartsWith(mine.TrimEnd('\\', '/') + "\\", StringComparison.OrdinalIgnoreCase)) throw new Exception("These items are in your game already.");
            }
            else
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".rar" || ext == ".7z") throw new Exception("Only zip files can be read. Unpack it first, then choose the folder.");
                Name = Path.GetFileNameWithoutExtension(path);
                root = temp = Path.Combine(Path.GetTempPath(), "CustomItems-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
                try { Unpack(path); } catch (InvalidDataException) { throw new Exception(Path.GetFileName(path) + " is not a zip file, or it is damaged."); }
            }
            if (StoryPack.Is(root)) throw new Exception("This is a series with characters, not items. Open it under Characters and series, with Open a series file.");
            Look(root, 0);
            // a pack that only holds other packs is nothing but a wrapper, version 1.13.0 made some
            string Near(string under) => packs.Keys.Where(k => k.Length == 0 || (under + "/").StartsWith(k + "/", StringComparison.OrdinalIgnoreCase)).OrderByDescending(k => k.Length).FirstOrDefault();
            var used = new HashSet<string>(Items.Select(f => Near(f.Under)).Where(k => k != null), StringComparer.OrdinalIgnoreCase); foreach (string k in packs.Keys.Where(k => !used.Contains(k)).ToList()) packs.Remove(k);
            foreach (Found f in Items) Compare(f);
            Sort();
        }

        private void Unpack(string path)
        {
            using (ZipArchive z = ZipFile(path))
            {
                long need = z.Entries.Sum(e => e.Length), free = FreeFor(temp);
                if (z.Entries.Count > 100000 || need >= free) throw new Exception("This file is too large: there is not enough free room on the drive for it.");
                string home = Path.GetFullPath(temp) + Path.DirectorySeparatorChar; long all = 0; var part = new byte[81920];
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    string name = e.FullName.Replace('\\', '/');
                    if (name.EndsWith("/") || !Export.Belongs(name) && !Pics.Contains(Path.GetExtension(name).ToLowerInvariant())) continue;
                    if (name.Contains(":") || name.Split('/').Any(p => p == ".." || p.Trim().Length == 0)) continue;   // never outside its folder
                    string to; try { to = Path.GetFullPath(Path.Combine(temp, name)); } catch (Exception) { continue; }
                    if (!to.StartsWith(home, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (Stream s = e.Open()) using (var f = new FileStream(to, FileMode.Create))
                        for (int n; (n = s.Read(part, 0, part.Length)) > 0;) { all += n; if (all > free) throw new Exception("This file is too large: there is not enough free room on the drive for it."); f.Write(part, 0, n); }
                }
            }
        }
        private static ZipArchive ZipFile(string path) => new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read);

        // ---- finding

        private void Look(string dir, int depth)
        {
            if (++dirs > MostDirs || Items.Count >= MostItems) { Cut = true; return; }
            string[] files, inside;
            try { files = Directory.GetFiles(dir); inside = Directory.GetDirectories(dir).Where(d => (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0 && !Path.GetFileName(d).StartsWith(".") && !Path.GetFileName(d).StartsWith("$")).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToArray(); }
            catch (Exception) { return; }
            files = files.Where(f => !Path.GetFileName(f).StartsWith(".")).ToArray();
            string own = files.FirstOrDefault(f => Path.GetFileName(f).ToLowerInvariant() == "item.json");
            if (own != null && Own(dir, own)) return;
            bool any = false; PackInfo pack = PackInfo.Read(dir); if (pack != null) packs[Rel(dir)] = pack;
            foreach (string f in files.Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !(pack != null && Path.GetFileName(f).Equals(PackInfo.FileName, StringComparison.OrdinalIgnoreCase))).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) any |= Foreign(dir, f, files);
            if (!any)
            {
                string[] pics = files.Where(IsPic).ToArray();
                string front = Named(pics, "cover", "front");
                // A folder with a cover, or with nothing but one picture, is one item. Several loose pictures are one each.
                if (pics.Length > 0 && dir != root && (front != null || pics.Length == 1)) { Bare(dir, front ?? pics[0], pics, Path.GetFileName(dir)); any = true; if (inside.All(d => Path.GetFileName(d).ToLowerInvariant() == "pages")) return; }
                else foreach (string p in pics) if (Items.Count < MostItems) Bare(dir, p, new string[0], Path.GetFileNameWithoutExtension(p));
            }
            if (depth < 30) foreach (string d in inside) if (!(any && new[] { "pages", "images", "textures", "edit" }.Contains(Path.GetFileName(d).ToLowerInvariant()))) Look(d, depth + 1);
        }

        /// Where a folder lies in what was chosen. The way from the game's folder to the items does not count.
        private string Rel(string dir) => Regex.Replace(dir.Length > root.Length ? dir.Substring(root.Length + 1).Replace('\\', '/') : "", "^(.*/)?CustomItems/Items(/|$)", "", RegexOptions.IgnoreCase);
        private Found New(string dir, string name) => new Found { Under = Rel(dir), Folder = name };

        /// A folder of this mod. False when its item.json is something else.
        private bool Own(string dir, string json)
        {
            Found f = New(dir, Path.GetFileName(dir)); f.Under = f.Under.Contains("/") ? f.Under.Substring(0, f.Under.LastIndexOf('/')) : "";
            if (dir == root) f.Folder = Name;
            Dictionary<string, object> d;
            try { d = Json.Read(File.ReadAllText(json).TrimStart('\uFEFF')) as Dictionary<string, object>; }
            catch (Exception) { f.Title = f.Folder; f.Type = ""; f.Problem = "Its item.json cannot be read."; f.Take = false; Items.Add(f); return true; }
            Item it = Item.Load(dir, false);
            if (d == null || it.Problem != null) return false;
            f.Data = d; f.Title = it.Name; f.Type = it.Format.Name;
            f.Id = Text(d, "id") is string id && ItemFolders.KeepId(id).Length > 0 ? ItemFolders.KeepId(id) : ItemFolders.CleanId(f.Folder.TrimStart('_'));
            foreach (string rel in Export.Files(dir)) if (!rel.Equals("item.json", StringComparison.OrdinalIgnoreCase)) f.Files[rel] = Path.Combine(dir, rel);
            if (f.Picture == null && !(it.Format.Id == "prop" && Shape3D.Find(dir) != null) && !it.Format.IsSet) { f.Problem = "It has no cover picture."; f.Take = false; }
            if (f.Folder.StartsWith("_") || f.Under.Split('/').Any(p => p.StartsWith("_"))) f.Take = false;
            Items.Add(f); return true;
        }

        private static readonly string[] Titles = { "title", "title_en", "titleEn", "name", "name_en", "nameEn", "displayName", "display_name", "productName", "product_name", "label" };

        /// The file of another program: one product, or a list of them.
        private bool Foreign(string dir, string json, string[] files)
        {
            object all;
            try { if (new FileInfo(json).Length > 50000000) return false; all = Json.Read(File.ReadAllText(json).TrimStart('\uFEFF')); } catch (Exception) { return false; }
            var list = new List<Dictionary<string, object>>(); bool one = false;
            if (all is Dictionary<string, object> d)
            {
                object inner = new[] { "items", "products", "catalogue", "catalog", "entries", "data" }.Select(k => Get(d, k)).FirstOrDefault(v => v is object[] || v is Dictionary<string, object>);
                if (inner is object[] a) list.AddRange(a.OfType<Dictionary<string, object>>());
                else if (inner is Dictionary<string, object> m && m.Values.All(v => v is Dictionary<string, object>)) foreach (var kv in m) { var v = (Dictionary<string, object>)kv.Value; if (Get(v, "id") == null) v["id"] = kv.Key; list.Add(v); }
                else { list.Add(d); one = true; }
            }
            else if (all is object[] a) list.AddRange(a.OfType<Dictionary<string, object>>());
            int before = Items.Count;
            foreach (var p in list) if (Items.Count < MostItems) Product(dir, json, files, p, one || list.Count == 1);
            return Items.Count > before;
        }

        private void Product(string dir, string json, string[] files, Dictionary<string, object> p, bool alone)
        {
            string title = Titles.Select(k => Text(p, k)).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            if (title == null) return;
            string id = Text(p, "id") ?? Text(p, "key") ?? Text(p, "sku"), stem = Path.GetFileNameWithoutExtension(json);
            string[] pics = files.Where(IsPic).ToArray();
            string cover = Linked(dir, p, "cover", "coverImage", "cover_image", "coverPath", "front", "image", "imagePath", "image_path", "picture", "texture", "thumbnail", "art", "icon")
                ?? pics.FirstOrDefault(f => Same(f, id) || Same(f, title)) ?? (alone ? Named(pics, "cover", "front") ?? pics.FirstOrDefault(f => Same(f, stem)) ?? (pics.Length == 1 ? pics[0] : null) : null);
            string model = Linked(dir, p, "model", "modelPath", "model_path", "mesh") ?? (alone ? files.FirstOrDefault(Shape3D.IsModel) : null);
            if (model != null && !Shape3D.IsModel(model)) model = null;
            // Settings of programs also have a "name": without a picture or a model it is no product.
            if (cover == null && model == null) { if (!alone && (Get(p, "price") ?? Get(p, "retail") ?? Get(p, "format")) != null) Items.Add(new Found { Title = title, Type = "", Folder = title, Problem = "Its picture was not found.", Take = false, Id = ItemFolders.CleanId(id ?? title) }); return; }

            Found f = New(dir, alone && dir != root ? Path.GetFileName(dir) : title);
            if (alone && dir != root) f.Under = f.Under.Contains("/") ? f.Under.Substring(0, f.Under.LastIndexOf('/')) : "";
            string said = new[] { "format", "type", "category", "kind", "itemType", "item_type", "productType", "product_type" }.Select(k => Text(p, k)).FirstOrDefault(t => TypeOf(t) != null) ?? Text(p, "format") ?? Text(p, "type");
            Format type = TypeOf(said); var notes = new List<string>();
            if (type != null && type.IsSet) { f.Title = title; f.Type = type.Name; f.Id = ItemFolders.CleanId(id ?? title); f.Problem = "A whole series from another program cannot be read."; f.Take = false; Items.Add(f); return; }
            if (type == null) { type = Format.Get(cover == null ? "prop" : "manga"); notes.Add("Its type is not known, so it becomes: " + type.Name); }
            var o = new Dictionary<string, object> { ["title"] = title, ["format"] = type.Id };
            void Take(string to, params string[] from) { foreach (string k in from) if (Get(p, k) is object v && !(v is Dictionary<string, object>)) { o[to] = v; return; } }
            Take("title_ja", "title_ja", "titleJa", "title_jp", "name_ja", "nameJa"); Take("circle", "circle", "artist", "author", "brand", "maker", "publisher", "creator");
            Take("retail", "retail", "retail_price", "retailPrice", "price", "list_price", "listPrice", "msrp", "sellPrice"); Take("wholesale", "wholesale", "wholesale_price", "wholesalePrice", "cost", "buyPrice");
            Take("tags", "tags", "genres"); Take("hype", "hype", "popularity"); Take("quality", "quality"); Take("limited", "limited"); Take("series", "series"); Take("height", "height"); Take("from_day", "from_day"); foreach (string k in new[] { "rush", "rush_days", "sale_day", "sale_days", "sale_every", "sale_off" }) Take(k, k);
            foreach (string k in new[] { "retail", "wholesale", "hype", "quality", "height" }) if (o.TryGetValue(k, out object v) && !double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out _)) o.Remove(k);
            object heat = Get(p, "heat") ?? Get(p, "heat_tier") ?? Get(p, "tier");
            if (heat != null && double.TryParse(Convert.ToString(heat, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out double h)) o["heat"] = (int)Math.Max(0, Math.Min(5, h));
            else { o["heat"] = 0; notes.Add("It gives no rating, so it is set to all ages"); }
            Fill(f, cover, model, Linked(dir, p, "back", "backCover", "back_cover", "backImage") ?? (alone ? Named(pics, "back") : null), Linked(dir, p, "spine", "spineImage", "side") ?? (alone ? Named(pics, "spine", "side") : null));
            if (type.Pages != null) Pages(f, dir, Get(p, "pages") as object[] ?? Get(p, "screenshots") as object[], alone);
            if (f.Files.ContainsKey("cover.png") == false && f.Picture == null && type.Id != "prop") { o["format"] = "prop"; type = Format.Get("prop"); }
            if (cover == null) o["cover_auto"] = true;
            f.Data = o; f.Title = title; f.Type = type.Name; f.Id = ItemFolders.KeepId(id ?? ""); if (f.Id.Length == 0) f.Id = ItemFolders.CleanId(title); if (f.Id.Length == 0) f.Id = "item";
            if (cover == null) { f.Problem = "It has a 3D model but no picture. Add the model with New item."; f.Take = false; }
            f.Note = notes.Count > 0 ? string.Join(". ", notes) + "." : "";
            Items.Add(f);
        }

        private void Bare(string dir, string cover, string[] beside, string title)
        {
            title = Regex.Replace(title, "[_]+", " ").Trim(); if (title.Length == 0) return;
            Found f = New(dir, title); if (beside.Length > 0) f.Under = f.Under.Contains("/") ? f.Under.Substring(0, f.Under.LastIndexOf('/')) : "";
            Fill(f, cover, null, Named(beside, "back"), Named(beside, "spine", "side"));
            if (beside.Length > 0) Pages(f, dir, null, true);
            f.Title = title; f.Type = Format.Get("manga").Name; f.Take = false; f.Note = "Only a picture. It becomes a manga for all ages with this name.";
            f.Id = ItemFolders.CleanId(title); if (f.Id.Length == 0) f.Id = "item";
            f.Data = new Dictionary<string, object> { ["title"] = title, ["format"] = "manga", ["heat"] = 0 };
            Items.Add(f);
        }

        private static void Fill(Found f, string cover, string model, string back, string spine)
        {
            void Pic(string name, string file) { if (file != null) f.Files[name + Ext(file)] = file; }
            Pic("cover", cover); Pic("back", back); Pic("spine", spine);
            if (model != null) f.Files["model" + Path.GetExtension(model).ToLowerInvariant()] = model;
        }
        private static string Ext(string file) { string e = Path.GetExtension(file).ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" ? e : ".png"; }   // the others are turned into PNG

        private void Pages(Found f, string dir, object[] named, bool alone)
        {
            IEnumerable<string> pages = named != null ? named.OfType<string>().Select(n => At(dir, n)).Where(x => x != null && IsPic(x)) : null;
            string sub = Path.Combine(dir, "pages");
            if (pages == null && alone && Directory.Exists(sub)) pages = Item.Sorted(Directory.GetFiles(sub).Where(IsPic));
            int n2 = 0; if (pages != null) foreach (string x in pages) f.Files["pages/" + ++n2 + Ext(x)] = x;
        }

        private static bool IsPic(string f) => Pics.Contains(Path.GetExtension(f).ToLowerInvariant());
        private static string Named(IEnumerable<string> pics, params string[] words) => words.SelectMany(w => pics.Where(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant() == w).Concat(pics.Where(p => Regex.IsMatch(Path.GetFileNameWithoutExtension(p), "(^|[^a-z])" + w + "([^a-z]|$)", RegexOptions.IgnoreCase)))).FirstOrDefault();
        private static bool Same(string file, string name) => !string.IsNullOrEmpty(name) && (string.Equals(Path.GetFileNameWithoutExtension(file), name, StringComparison.OrdinalIgnoreCase) || ItemFolders.CleanId(name).Length > 0 && ItemFolders.CleanId(Path.GetFileNameWithoutExtension(file)) == ItemFolders.CleanId(name));
        private static object Get(Dictionary<string, object> d, string key) { foreach (var kv in d) if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value; return null; }
        private static string Text(Dictionary<string, object> d, string key)
        {
            object v = Get(d, key); if (v is Dictionary<string, object> m) v = Get(m, "en") ?? Get(m, "ja");
            return v == null || v is object[] || v is Dictionary<string, object> || v is bool ? null : Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
        }
        private string Linked(string dir, Dictionary<string, object> p, params string[] keys)
        {
            object images = Get(p, "images");
            foreach (string k in keys)
            {
                string s = Text(p, k) ?? (images is Dictionary<string, object> m ? Text(m, k) : null);
                if (s != null && At(dir, s) is string f && (IsPic(f) || Shape3D.IsModel(f))) return f;
            }
            return keys[0] == "cover" && images is object[] a && a.OfType<string>().Select(x => At(dir, x)).FirstOrDefault(x => x != null && IsPic(x)) is string first ? first : null;
        }
        /// A file that a product names, only when it lies inside what was chosen.
        private string At(string dir, string name)
        {
            foreach (string from in new[] { dir, root })
                try { string f = Path.GetFullPath(Path.Combine(from, name.Replace('/', Path.DirectorySeparatorChar))); if (f.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(f)) return f; } catch (Exception) { }
            return null;
        }

        private static readonly string[,] Words = { { "book", "manga" }, { "comic", "manga" }, { "comics", "manga" }, { "tankobon", "manga" }, { "mangas", "manga" }, { "zine", "doujin" }, { "cd", "dvd" }, { "movie", "dvd" }, { "anime", "dvd" }, { "pc game", "game" }, { "pcgame", "game" }, { "visual novel", "game" }, { "keyring", "keychain" }, { "charm", "keychain" }, { "acrylic", "keychain" },
            { "wallscroll", "tapestry" }, { "wall scroll", "tapestry" }, { "body pillow", "dakimakura" }, { "bodypillow", "dakimakura" }, { "pillow", "dakimakura" }, { "boxed figure", "figure" }, { "loose figure", "figure_loose" }, { "framed poster", "poster_framed" }, { "hanging poster", "poster_hanging" }, { "taped poster", "poster" }, { "standee", "cutout" }, { "standup", "cutout" }, { "sticker", "floor_sticker" }, { "flooring", "floor" }, { "floor texture", "floor" }, { "carpet", "floor" }, { "wall", "wallpaper" }, { "wall texture", "wallpaper" }, { "merch", "goods" }, { "plush", "goods" }, { "gachapon", "gacha" }, { "card set", "card_set" }, { "cards", "card_set" } };
        private static Format TypeOf(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim().ToLowerInvariant();
            foreach (string t in new[] { s, s.Replace(' ', '_').Replace('-', '_'), s.TrimEnd('s') }) if (Format.Get(t) is Format f) return f;
            string plain = s.Replace('_', ' ').Replace('-', ' ');
            for (int i = 0; i < Words.GetLength(0); i++) if (Words[i, 0] == plain) return Format.Get(Words[i, 1]);
            return null;
        }

        // ---- adding

        /// Is there an item with this id already, and is it the same?
        private static void Compare(Found f)
        {
            if (!f.Can) return;
            f.Have = ItemFolders.Other(f.Id, null, false);
            if (f.Have == null) return;
            try
            {
                Dictionary<string, object> a = new Dictionary<string, object>(f.Data), b = Json.Read(File.ReadAllText(Path.Combine(f.Have, "item.json")).TrimStart('\uFEFF')) as Dictionary<string, object>;
                a.Remove("id"); b.Remove("id");
                string Sorted(Dictionary<string, object> d) => JsonText.Write(d.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value));
                f.Same = Sorted(a) == Sorted(b) && f.Files.Where(x => !x.Key.StartsWith("edit/")).All(x => { var m = new FileInfo(Path.Combine(f.Have, x.Key)); return m.Exists && m.Length == new FileInfo(x.Value).Length && File.ReadAllBytes(m.FullName).SequenceEqual(File.ReadAllBytes(x.Value)); });
            }
            catch (Exception) { }
            if (f.Same) f.Take = false;
        }

        internal static byte[] WithId(Dictionary<string, object> d, string id)
        {
            var o = new Dictionary<string, object> { ["id"] = id };
            foreach (var kv in d) if (kv.Key != "id") o[kv.Key] = kv.Value;
            return new UTF8Encoding(false).GetBytes(JsonText.Write(o));
        }

        internal static string CleanName(string s)
        {
            s = Regex.Replace(s ?? "", "[\\x00-\\x1f<>:\"/\\\\|?*]", " "); s = Regex.Replace(s, " +", " ").Trim().TrimStart('_', '.').TrimEnd('.', ' ');
            if (s.Length > 60) s = s.Substring(0, 60).Trim();
            return s.Length == 0 || Regex.IsMatch(s, "^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\\.|$)", RegexOptions.IgnoreCase) ? "Items" : s;
        }

        /// The folders of what was added. One that fails does not stop the others.
        public List<string> Add(Known known, out List<string> wrong)
        {
            var done = new List<string>(); wrong = new List<string>();
            List<Found> all = Items.Where(f => f.Take && f.Can && !(f.Have != null && known == Known.Skip)).ToList();
            if (all.Count == 0) return done;
            // More than one: they stay together in a folder with the name of the pack.
            // Those of a pack always lie in its own folder. When that is here already, they go into it.
            string home = ItemFolders.Root; List<Found> loose = all.Where(f => Top(f.Under) == null).ToList(); var homes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in all.Select(f => Top(f.Under)).Where(t => t != null).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (packs[t].Same(PackInfo.Single)) { homes[t] = ItemFolders.Root; continue; }
                string name = CleanName(t.Length > 0 ? t.Split('/').Last() : packs[t].Name), at = Path.Combine(ItemFolders.Root, name);
                for (int n = 2; File.Exists(at) || homes.ContainsValue(at) || Directory.Exists(at) && (ItemFolders.IsItem(at) || !packs[t].Same(PackInfo.Read(at))); n++) at = Path.Combine(ItemFolders.Root, name + "-" + n);
                homes[t] = at;
            }
            if (loose.Count > 1)
            {
                string name = CleanName(Name), free = name;
                for (int n = 2; File.Exists(Path.Combine(ItemFolders.Root, free, "item.json")) || Item.Find(Path.Combine(ItemFolders.Root, free), "cover") != null; n++) free = name + "-" + n;
                home = Path.Combine(ItemFolders.Root, free);
            }
            string[] common = loose.Count > 0 ? loose[0].Under.Split('/') : new string[0]; int same = common.Length;
            foreach (Found f in loose) { string[] u = f.Under.Split('/'); int k = 0; while (k < same && k < u.Length && u[k] == common[k]) k++; same = k; }
            foreach (Found f in all)
            {
                string build = Path.Combine(ItemFolders.Root, ".import-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(build);
                    foreach (var x in f.Files)
                    {
                        string to = Path.Combine(build, x.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(to));
                        string e = Path.GetExtension(x.Value).ToLowerInvariant();
                        if (IsPic(x.Value) && Ext(x.Value) != e) File.WriteAllBytes(to, Pic.Load(x.Value).Bytes); else File.WriteAllBytes(to, File.ReadAllBytes(x.Value));
                    }
                    string id = f.Id, target;
                    if (f.Have != null && known == Known.Replace && Directory.Exists(f.Have)) { id = ItemFolders.IdOf(f.Have); target = f.Have; }
                    else
                    {
                        if (ItemFolders.Other(id, null, false) != null) id = ItemFolders.FreeId(id);
                        string parent = home, top = Top(f.Under);
                        if (top != null) { parent = homes[top]; foreach (string p in f.Under.Substring(top.Length).Split('/')) if (p.Length > 0) parent = Path.Combine(parent, CleanName(p)); }
                        else if (loose.Count > 1) foreach (string p in f.Under.Split('/').Skip(same)) if (p.Length > 0) parent = Path.Combine(parent, CleanName(p));
                        for (string p = parent; p.Length > ItemFolders.Root.Length; p = Path.GetDirectoryName(p)) if (File.Exists(Path.Combine(p, "item.json"))) parent = Path.GetDirectoryName(p);   // never inside another item
                        Directory.CreateDirectory(parent); target = null;
                        string name = CleanName(f.Folder);
                        for (int n = 1; target == null || Directory.Exists(target); n++) target = Path.Combine(parent, n == 1 ? name : name + "-" + n);
                    }
                    File.WriteAllBytes(Path.Combine(build, "item.json"), WithId(f.Data, id));
                    Item check = Item.Load(build, false); if (check.Problem != null) throw new Exception(check.Problem);
                    if (Directory.Exists(target)) Item.Recycle(target, true);
                    Directory.Move(build, target); done.Add(target);
                }
                catch (Exception e) { wrong.Add(f.Title + ": " + e.Message); try { if (Directory.Exists(build)) Directory.Delete(build, true); } catch (Exception) { } }
            }
            // their folders keep the name, author and version
            foreach (var p in packs.Where(p => Top(p.Key) != null && homes.ContainsKey(Top(p.Key))))
            {
                string top = Top(p.Key), at = homes[top]; foreach (string x in p.Key.Substring(top.Length).Split('/')) if (x.Length > 0) at = Path.Combine(at, CleanName(x));
                try { if (at != ItemFolders.Root && Directory.Exists(at) && !ItemFolders.IsItem(at)) File.WriteAllBytes(Path.Combine(at, PackInfo.FileName), p.Value.Bytes); } catch (Exception) { }
            }
            return done;
        }
        /// The outermost pack that a folder belongs to, "" for one that is all of what was chosen, null for none.
        private string Top(string under) => packs.Keys.Where(k => k.Length == 0 || (under + "/").StartsWith(k + "/", StringComparison.OrdinalIgnoreCase)).OrderBy(k => k.Length).FirstOrDefault();

        public void Dispose() { try { if (temp != null && Directory.Exists(temp)) Directory.Delete(temp, true); } catch (Exception) { } }
    }

    /// Windows' own window for choosing a folder.
    internal static class FolderDialog
    {
        [StructLayout(LayoutKind.Sequential)] private struct Info { public IntPtr owner, root, shown, title; public uint flags; public IntPtr call, param; public int image; }
        [DllImport("shell32.dll")] private static extern IntPtr SHBrowseForFolderW(ref Info i);
        [DllImport("shell32.dll")] private static extern bool SHGetPathFromIDListW(IntPtr id, IntPtr path);
        [DllImport("ole32.dll")] private static extern int OleInitialize(IntPtr zero);
        [DllImport("ole32.dll")] private static extern void OleUninitialize();
        [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr p);

        /// Null when it was cancelled.
        public static string Show(IntPtr owner, string title)
        {
            int ole = OleInitialize(IntPtr.Zero);
            IntPtr text = Marshal.StringToHGlobalUni(title), name = Marshal.AllocHGlobal(2080), id = IntPtr.Zero;
            try
            {
                Marshal.Copy(new byte[2080], 0, name, 2080);
                var i = new Info { owner = owner, shown = name, title = text, flags = 0x1 | 0x40 | 0x200 };   // real folders only, the newer look, no "new folder"
                id = SHBrowseForFolderW(ref i);
                if (id == IntPtr.Zero) return null;
                Marshal.Copy(new byte[2080], 0, name, 2080);
                return SHGetPathFromIDListW(id, name) ? Marshal.PtrToStringUni(name) : null;
            }
            finally { if (id != IntPtr.Zero) CoTaskMemFree(id); Marshal.FreeHGlobal(text); Marshal.FreeHGlobal(name); if (ole >= 0) OleUninitialize(); }
        }
    }
}
