using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ItemMaker
{
    /// Something a character can wear instead of their usual clothes.
    public class Outfit { public string Name = "", Words = ""; }

    public enum SavedKind { People, Places, Series }

    /// A character or a place that should look the same in many pictures, or a series that keeps them together.
    public class Saved
    {
        public string Name = "", Words = "", File;     // Words: of a character everything that has no box of its own. File: where it is kept, null for a new one
        public byte[] Picture;
        private Pic shown; public Pic Shown { get { if (shown == null && Picture != null) shown = Pic.Of(Picture); return shown; } }
        /// Of a character: front, side and back in one picture. Kept beside the picture.
        public byte[] Sheet; private Pic sheet; public Pic ShownSheet { get { if (sheet == null && Sheet != null) sheet = Pic.Of(Sheet); return sheet; } }
        public void Forget() => shown = sheet = null;         // another picture was put in
        public Saved Copy()
        {
            var s = (Saved)MemberwiseClone(); s.shown = s.sheet = null; s.Parts = new Dictionary<string, string>(Parts); s.Cast = Cast.ToList(); s.Places = Places.ToList(); s.Earlier = Earlier.ToList();
            s.Outfits = Outfits.Select(o => new Outfit { Name = o.Name, Words = o.Words }).ToList(); return s;
        }
        /// Of a place: the part of its picture that is used. Kept while the program runs.
        public double Zoom = 1, X = .5, Y = .5;
        internal Artwork Part(double aspect) => new Artwork { Base = Shown, Aspect = aspect, Zoom = Zoom, X = X, Y = Y };

        // ---- characters

        /// The boxes of a character, in the order the model reads them. "more" is kept in Words.
        public static readonly string[][] Boxes =
        {
            new[] { "who", "Who", "For example: 1girl, adult woman" },
            new[] { "hair", "Hair", "For example: long silver hair, side braid" },
            new[] { "eyes", "Eyes and face", "For example: purple eyes, round glasses" },
            new[] { "body", "Body", "For example: tall, slim" },
            new[] { "more", "Anything else", "For example: small scar on the cheek, cat ears" },
            new[] { "clothes", "Usual clothes", "For example: navy coat, white shirt, black boots" },
        };
        public Dictionary<string, string> Parts = new Dictionary<string, string>();
        public List<Outfit> Outfits = new List<Outfit>();
        public int Wear = -1;                          // which outfit in the next pictures, -1 for the usual clothes. Kept while the program runs
        public string this[string box]
        {
            get => box == "more" ? Words : Parts.TryGetValue(box, out string s) ? s : "";
            set { if (box == "more") Words = value; else Parts[box] = value; }
        }
        /// What the model reads.
        public string Looks => Text(Wear >= 0 && Wear < Outfits.Count ? Outfits[Wear].Words : this["clothes"]);
        private string Text(string clothes) => string.Join(", ", Boxes.Select(b => b[0] == "clothes" ? clothes : this[b[0]]).Select(s => (s ?? "").Trim().Trim(',').Trim()).Where(s => s.Length > 0));

        // ---- series

        public string Note = "", Genre = "", Style = "";   // Note: the story, of a character or a series. Only for people
        public List<string> Cast = new List<string>(), Places = new List<string>();   // the names of the files
        public List<string> Earlier = new List<string>();   // names a series had before, which its older items still carry
        public string Stem => File == null ? null : Path.GetFileNameWithoutExtension(File);
        public List<string> Members(bool places) => places ? Places : Cast;

        internal string Write()
        {
            var j = new Dictionary<string, object> { { "name", Name.Trim() }, { "looks", Text(this["clothes"]) } };   // the whole look, for versions that know no boxes
            if (Parts.Values.Any(p => p.Trim().Length > 0)) { var p = new Dictionary<string, object>(); foreach (string[] b in Boxes) if (this[b[0]].Trim().Length > 0) p[b[0]] = this[b[0]].Trim(); j["parts"] = p; }
            if (Outfits.Count > 0) j["outfits"] = Outfits.Select(o => (object)new Dictionary<string, object> { { "name", o.Name.Trim() }, { "looks", o.Words.Trim() } }).ToList();
            foreach (var (key, s) in new[] { ("note", Note), ("genre", Genre), ("style", Style) }) if (s.Trim().Length > 0) j[key] = s.Trim();
            if (Cast.Count > 0) j["characters"] = Cast; if (Places.Count > 0) j["scenes"] = Places; if (Earlier.Count > 0) j["earlier_names"] = Earlier;
            return Json.Write(j);
        }
        internal static Saved Read(string file)
        {
            Saved s = Parse(Json.Read(System.IO.File.ReadAllText(file))); if (s == null) return null; s.File = file;
            string pic = new[] { ".png", ".jpg" }.Select(e => Path.ChangeExtension(file, e)).FirstOrDefault(System.IO.File.Exists);
            if (pic != null) s.Picture = System.IO.File.ReadAllBytes(pic);
            pic = new[] { ".png", ".jpg" }.Select(e => SheetFile(file, e)).FirstOrDefault(System.IO.File.Exists);
            if (pic != null) s.Sheet = System.IO.File.ReadAllBytes(pic);
            return s;
        }
        /// Everything but the pictures. Null when it has no name.
        internal static Saved Parse(object o)
        {
            string T(object from, string k) => Json.At(from, k) as string ?? "";
            var s = new Saved { Name = T(o, "name"), Words = T(o, "looks"), Note = T(o, "note"), Genre = T(o, "genre"), Style = T(o, "style") };
            if (s.Name.Trim().Length == 0) return null;
            if (Json.At(o, "parts") is IDictionary<string, object> parts) foreach (string[] b in Boxes) s[b[0]] = T(parts, b[0]);
            foreach (object f in Json.List(Json.At(o, "outfits"))) if (T(f, "name").Trim().Length > 0) s.Outfits.Add(new Outfit { Name = T(f, "name"), Words = T(f, "looks") });
            s.Cast.AddRange(Json.List(Json.At(o, "characters")).OfType<string>().Distinct()); s.Places.AddRange(Json.List(Json.At(o, "scenes")).OfType<string>().Distinct()); s.Earlier.AddRange(Json.List(Json.At(o, "earlier_names")).OfType<string>().Distinct());
            return s;
        }
        internal static string SheetFile(string file, string end) => Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + "_sheet" + end);
        /// Something was written that is not kept yet.
        public bool Differs(Saved old) => Write() != (old ?? new Saved()).Write() || Picture != old?.Picture || Sheet != old?.Sheet;
    }

    /// Saved characters, places or series. Each is one text file and maybe a picture with the same name, so they can be passed on.
    public class SavedList
    {
        public readonly string Folder; public readonly SavedKind Kind; public bool Places => Kind == SavedKind.Places;
        private readonly List<Saved> all = new List<Saved>(); private bool read;
        public readonly List<Saved> Chosen = new List<Saved>();   // characters: up to three; places and series: one
        public int Close = 1;                          // of places: how closely the picture is followed, as with poses
        public const int Most = 3;
        public string Word => Kind == SavedKind.Places ? "scene" : Kind == SavedKind.Series ? "series" : "character";
        public SavedList(string folder, SavedKind kind) { Folder = folder; Kind = kind; }

        public List<Saved> All
        {
            get
            {
                if (read) return all; read = true;
                if (Directory.Exists(Folder)) foreach (string f in Directory.GetFiles(Folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    try { if (Saved.Read(f) is Saved s) all.Add(s); } catch (Exception) { }
                return all;
            }
        }
        public Saved Find(string stem) => stem == null ? null : All.FirstOrDefault(s => string.Equals(s.Stem, stem, StringComparison.OrdinalIgnoreCase));
        /// Looks again at what is in the folder, for files somebody put there.
        public void Again()
        {
            List<Saved> old = all.ToList(), had = Chosen.ToList(); read = false; all.Clear(); Chosen.Clear();
            foreach (Saved s in All) if (old.FirstOrDefault(o => o.File == s.File) is Saved o) { s.Zoom = o.Zoom; s.X = o.X; s.Y = o.Y; s.Wear = o.Wear < s.Outfits.Count ? o.Wear : -1; }
            Chosen.AddRange(All.Where(s => had.Any(h => h.File == s.File)));
        }

        public void Choose(Saved s, bool on)
        {
            Chosen.Remove(s); if (!on) return;
            if (Kind != SavedKind.People) Chosen.Clear(); else if (Chosen.Count >= Most) throw new Exception("Up to " + Most + " characters fit in one picture.");
            Chosen.Add(s);
        }

        /// Keeps a new one, or a changed one in place of the old. If wanted, it is chosen for the next pictures too.
        public void Keep(Saved s, Saved old, bool choose = true)
        {
            s.Name = s.Name.Trim(); s.Words = s.Words.Trim(); s.Outfits.RemoveAll(o => o.Name.Trim().Length == 0 && o.Words.Trim().Length == 0);
            if (s.Name.Length == 0) throw new Exception("Give the " + Word + " a name.");
            if (Kind == SavedKind.Places && s.Words.Length == 0 && s.Picture == null) throw new Exception("Write what the scene looks like, or add a picture of it.");
            if (Kind == SavedKind.People)
            {
                if (s.Looks.Length == 0) throw new Exception("Write what the character looks like. The model draws them from these words.");
                foreach (Outfit o in s.Outfits) { o.Name = o.Name.Trim(); if (o.Name.Length == 0) throw new Exception("Give every outfit a name."); if (o.Words.Trim().Length == 0) throw new Exception("Write what the outfit \u201C" + o.Name + "\u201D looks like."); }
                if (s.Wear >= s.Outfits.Count) s.Wear = -1;
            }
            if (All.Any(x => x != old && string.Equals(x.Name, s.Name, StringComparison.OrdinalIgnoreCase))) throw new Exception("There is already a " + Word + " with that name.");
            if (Kind == SavedKind.Series && old?.File != null && !string.Equals(old.Name, s.Name, StringComparison.OrdinalIgnoreCase))
            {
                s.Earlier.RemoveAll(n => string.Equals(n, s.Name, StringComparison.OrdinalIgnoreCase)); if (!s.Earlier.Contains(old.Name)) s.Earlier.Add(old.Name);
            }
            Directory.CreateDirectory(Folder);
            if (old?.File == null)
            {
                string stem = new string(s.Name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-'); if (stem.Length == 0) stem = Word; if (stem.Length > 40) stem = stem.Substring(0, 40);
                string f = stem; for (int i = 2; new[] { ".json", ".png", ".jpg" }.Any(e => File.Exists(Path.Combine(Folder, f + e))); i++) f = stem + "-" + i; s.File = Path.Combine(Folder, f + ".json");
            }
            else s.File = old.File;
            foreach (string e in new[] { ".png", ".jpg" }) if (old?.File != null && old.Picture != s.Picture) File.Delete(Path.ChangeExtension(s.File, e));
            if (s.Picture != null && (old?.File == null || old.Picture != s.Picture)) File.WriteAllBytes(Path.ChangeExtension(s.File, s.Picture.Length > 1 && s.Picture[0] == 0xFF && s.Picture[1] == 0xD8 ? ".jpg" : ".png"), s.Picture);
            foreach (string e in new[] { ".png", ".jpg" }) if (old?.File != null && old.Sheet != s.Sheet) File.Delete(Saved.SheetFile(s.File, e));
            if (s.Sheet != null && (old?.File == null || old.Sheet != s.Sheet)) File.WriteAllBytes(Saved.SheetFile(s.File, s.Sheet.Length > 1 && s.Sheet[0] == 0xFF && s.Sheet[1] == 0xD8 ? ".jpg" : ".png"), s.Sheet);
            File.WriteAllText(s.File, s.Write(), new UTF8Encoding(false));
            int at = old != null ? All.IndexOf(old) : -1; if (at >= 0) all[at] = s; else All.Add(s);
            at = old != null ? Chosen.IndexOf(old) : -1; if (at >= 0) Chosen[at] = s; else if (choose && (Kind != SavedKind.People || Chosen.Count < Most)) Choose(s, true);
        }
        public void Drop(Saved s)
        {
            foreach (string e in new[] { ".json", ".png", ".jpg" }) File.Delete(Path.ChangeExtension(s.File, e));
            foreach (string e in new[] { ".png", ".jpg" }) File.Delete(Saved.SheetFile(s.File, e));
            all.Remove(s); Chosen.Remove(s);
        }
    }

    /// The items that belong to a series, and new ones that start from it. An item belongs to the series whose name is in its Series box.
    public static class StoryItems
    {
        /// What a character can be put on: what the button says, the type, and which kind of goods.
        public static readonly string[][] Goods =
        {
            new[] { "Poster", "poster_framed", "" }, new[] { "Cutout", "cutout", "" }, new[] { "Keychain", CustomItems.Shared.Charm.Id, "" }, new[] { "Tapestry", "tapestry", "" }, new[] { "Dakimakura", "dakimakura", "" },
            new[] { "Clear file", "goods", "goods_file_yukemuri" }, new[] { "Mouse pad", "goods", "goods_pad_rin" }, new[] { "Boxed figure", "figure", "" }, new[] { "Floor sticker", "floor_sticker", "" },
        };
        private static bool Same(string a, string b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        private static bool Book(Item it) => it.Format.Pages == "Pages";

        public static List<Item> All() => ItemFolders.All().Select(d => Item.Load(d, false)).ToList();
        public static List<Item> Of(Saved s, List<Item> items, List<Saved> series) => items.Where(i => !string.IsNullOrWhiteSpace(i.Series) && (Same(i.Series, s.Name) || s.Earlier.Any(n => Same(n, i.Series)) && !series.Any(o => Same(o.Name, i.Series))))
            .OrderBy(i => Book(i) ? 0 : 1).ThenBy(i => Array.IndexOf(Format.All, Format.Get(i.Format.Id))).ThenBy(i => Number(i) ?? 0).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();

        // "Vol. 3", "#3", "\u7B2C3\u5DFB", or a number at the end or before a subtitle
        private static readonly Regex Marked = new Regex("(?<=\\b(?:vol|volume|no|ch|chapter|part|book|issue)\\.?\\s*|[#\\uFF03\\u7B2C]\\s*)[0-9]{1,3}(?![0-9])", RegexOptions.IgnoreCase), Plain = new Regex("(?<![0-9.,])[0-9]{1,3}(?=\\s*$|\\s*[:\\uFF1A(\\uFF08\\u5DFB]|\\s+[-\\u2013\\u2014])");
        /// Where the volume number is. A number that belongs to the name of the series is none.
        private static Match Find(string title, string series)
        {
            int from = !string.IsNullOrWhiteSpace(series) && title.StartsWith(series.Trim(), StringComparison.OrdinalIgnoreCase) ? series.Trim().Length : 0;
            Match m = Marked.Match(title, from); return m.Success ? m : Plain.Match(title, from);
        }
        private static int? Number(Item it) { Match m = Find(it.Title, it.Series); return m.Success ? int.Parse(m.Value) : (int?)null; }
        private static string Renumber(string title, string series, int n, string between)
        {
            Match m = Find(title, series); return m.Success ? title.Substring(0, m.Index) + n.ToString().PadLeft(m.Value.StartsWith("0") ? m.Length : 1, '0') + title.Substring(m.Index + m.Length) : title.Trim() + between + n;
        }

        /// The last volume, null when there is none.
        public static Item Last(List<Item> of) => of.Where(Book).OrderByDescending(i => Number(i) ?? 1).ThenByDescending(i => Directory.GetCreationTimeUtc(i.Dir)).FirstOrDefault();
        /// The volume after the last one: everything that stays the same is filled in, and it goes into the same folder.
        public static Item Next(Saved s, List<Item> of)
        {
            Item last = Last(of); if (last == null) return new Item { Format = Format.Get("manga"), Title = s.Name + " Vol. 1", Series = s.Name, Circle = Maker(of) };
            int n = (Number(last) ?? 1) + 1;
            return new Item
            {
                Format = Format.Get(last.Format.Id), Title = Renumber(last.Title, last.Series, n, " Vol. "), TitleJa = last.TitleJa.Length > 0 ? Renumber(last.TitleJa, null, n, " ") : "", Circle = last.Circle, Series = last.Series, Heat = last.Heat, Tags = last.Tags.ToList(),
                Retail = last.Retail, Wholesale = last.Wholesale, Quality = last.Quality, Hype = last.Hype, Appeal = new Dictionary<string, double>(last.Appeal), Into = Path.GetDirectoryName(last.Dir)
            };
        }
        private static string Maker(List<Item> of) => (Last(of) ?? of.FirstOrDefault(i => i.Circle.Length > 0))?.Circle ?? "";
        /// Something with a character on it.
        public static Item Good(string[] kind, Saved who, Saved s, List<Item> of, List<Item> all)
        {
            Item last = Last(of); string title = who.Name + " " + kind[0], free = title;
            for (int i = 2; all.Any(x => Same(x.Title, free)); i++) free = title + " " + i;
            var it = new Item { Format = Format.Get(kind[1]), Model = kind[2], Title = free, Series = last?.Series ?? s?.Name ?? "" };
            if (it.Format.Decor == null) { it.Circle = Maker(of); if (last != null) it.Tags = last.Tags.ToList(); }
            return it;
        }
    }

    /// What the window for characters and series knows and does, the same on the desktop and in the game.
    public class StoryDesk
    {
        public readonly PictureWork Work; public SavedKind Kind { get; private set; } = SavedKind.Series;
        public Saved Now { get; private set; }         // what is being written, null when nothing is open
        public Saved Was { get; private set; }         // and what it was before, null for a new one
        public string Error;
        private string joins;                          // the series a new character or scene goes into
        public static readonly string[] Tabs = { "Characters", "Scenes", "Series" };   // in the order of SavedKind
        public const string Intro = "Save your characters and places once, and keep the ones that belong together in a series. The picture maker uses them, so everybody looks the same in every volume.";

        public StoryDesk(PictureWork work) { Work = work; if (!work.Busy) work.ReadSaved(); if (List.All.Count == 0 && Work.People.All.Count > 0) Kind = SavedKind.People; }
        public SavedList List => Of(Kind);
        public SavedList Of(SavedKind k) => k == SavedKind.People ? Work.People : k == SavedKind.Places ? Work.Places : Work.Series;
        public Saved Joins => Work.Series.Find(joins);
        public bool Dirty => Now != null && Now.Differs(Was);

        public void Show(SavedKind k) { Kind = k; Now = Was = null; joins = null; Error = null; Coming = null; }
        public void Open(Saved s) { joins = null; Error = null; Coming = null; Was = s; Now = s?.Copy() ?? new Saved(); }
        public void Close() { Now = Was = null; Error = null; joins = null; Coming = null; }

        /// Keeps what is open. False when something is missing, and Error says what. A new part of a series leads back to the series, unless it should stay open.
        public bool Save(bool stay = false)
        {
            Error = null;
            try { List.Keep(Now, Was, false); }
            catch (Exception e) { Error = e.Message; return false; }
            Saved kept = Now; Was = kept; Now = kept.Copy();
            if (Joins is Saved s)
            {
                Saved more = s.Copy(); more.Members(Kind == SavedKind.Places).Add(kept.Stem);
                try { Work.Series.Keep(more, s, false); } catch (Exception e) { Error = e.Message; return false; }
                joins = null; if (!stay) { Kind = SavedKind.Series; Open(more); }
            }
            return true;
        }
        /// From an open series: a new character or scene that goes into it.
        public bool Add(SavedKind k)
        {
            if ((Dirty || Was == null) && !Save()) return false;
            string to = Was.Stem; Show(k); Open(null); joins = to; return true;
        }
        public void Drop()
        {
            Error = null;
            try { Work.Drop(List, Was); Close(); } catch (Exception e) { Error = "It could not be deleted: " + e.Message; }
        }
        public string Sure => "\u201C" + Was.Name + "\u201D is deleted for good. " + (Kind == SavedKind.Series ? "Its characters and scenes stay." : "Pictures you made with it stay.");

        // ---- sharing

        public StoryPack Coming { get; private set; }  // a file from somebody that is looked at and not added yet
        public bool Both;                              // when somebody has the name of one that is here: keep both, or use the one that is here
        public const string ShareHint = "Saves the series with its characters, scenes, pictures and style as one file for others. Items are shared with Export in the main window.", ShareNotes = "Include what it is about, and the personality and story of the characters";
        /// Writes the open series into a file, and says how it went.
        public string Share(string to, bool notes)
        {
            Error = null;
            try { StoryPack.Write(Work, Was, to, notes); return "Saved as " + Path.GetFileName(to) + " (" + Math.Max(.1, new FileInfo(to).Length / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB)."; }
            catch (Exception e) { Error = "The series could not be saved as a file. " + e.Message; return null; }
        }
        public string ShareLora => StoryPack.Lora(Work.Set, Was) is string l ? "Its style uses the LoRA " + l + ". It is not put into the file, so others need to get it themselves." : null;
        /// Looks at a file from somebody else.
        public void Receive(string file)
        {
            Show(SavedKind.Series); Both = false;
            try { Coming = StoryPack.Read(file, Work); } catch (Exception e) { Error = "The file could not be opened. " + e.Message; }
        }
        /// Adds it and opens the series.
        public bool Accept()
        {
            Error = null;
            try { Saved s = Coming.Add(Work, Both && Coming.Clash); Kind = SavedKind.Series; Open(Work.Series.Find(s.Stem)); return true; }
            catch (Exception e) { Error = "The series could not be added. " + e.Message; return false; }
        }

        // ---- items

        /// Everything that can be sold or put up, as it was when this was opened.
        public List<Item> Items { get { if (items == null) items = StoryItems.All(); return items; } }
        private List<Item> items;
        public List<Item> Of(Saved s) => StoryItems.Of(s, Items, Work.Series.All);
        public const string FaceHint = "For you, to recognise them. The model reads the words. A workflow of your own can follow the picture too.", SheetHint = "Front, side and back in one picture, to look things up while you draw. A workflow of your own can follow it too.";
        public const string GoodsHint = "Opens a new item with this character already chosen for its picture.", ItemsHint = "Items with this name in their Series box are listed here.";
        /// The next volume of a series. The picture maker is set to the series.
        public Item Volume(string series)
        {
            items = null; Saved s = Work.Series.Find(series); Work.Choose(s); return StoryItems.Next(s, Of(s));
        }
        /// A new product with a character. The picture maker is set to them, and to their series when they have one.
        public Item Good(string[] kind, string character)
        {
            items = null; Saved who = Work.People.Find(character), s = Home(who); Work.Choose(s);
            Work.People.Chosen.Clear(); Work.Places.Chosen.Clear(); Work.People.Choose(who, true);
            return StoryItems.Good(kind, who, s, s != null ? Of(s) : new List<Item>(), Items);
        }
        /// The series somebody belongs to: the one that is chosen, or the first.
        private Saved Home(Saved who) => Work.Story is Saved now && now.Cast.Contains(who.Stem) ? now : Work.Series.All.FirstOrDefault(x => x.Cast.Contains(who.Stem));

        /// One line about an entry of the list.
        public string Line(Saved s)
        {
            string N(int n, string one) => n + " " + one + (n == 1 ? "" : "s");
            if (Kind == SavedKind.Series) return N(s.Cast.Count(c => Work.People.Find(c) != null), "character") + ", " + N(s.Places.Count(c => Work.Places.Find(c) != null), "scene");
            string[] of = Work.Series.All.Where(x => x.Members(Kind == SavedKind.Places).Contains(s.Stem)).Select(x => x.Name).ToArray(); return of.Length > 0 ? string.Join(", ", of) : "In no series";
        }
    }
}
