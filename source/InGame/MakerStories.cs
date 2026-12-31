using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems.Maker
{
    using ItemMaker;
    using static Kit;

    internal partial class MakerScreen
    {
        internal void OpenStories()
        {
            if (panel != null || busy) return;
            drawing = drawing ?? new PictureWork(ComfySettings.Load(Plugin.ItemsDir), Plugin.ItemsDir); Lay(new StoryPanel(this, drawing));
        }

        /// Characters, scenes, and the series they belong to, the same as in the desktop program.
        internal class StoryPanel : Sheet
        {
            internal readonly StoryDesk Desk; private readonly MakerScreen screen; private readonly PictureWork work;
            private readonly VisualElement tabs = Row(true), list, form; private readonly ScrollView page; private readonly Label status = Text("", 15, true); private readonly Button add, open, save, drop; private bool notes;

            public StoryPanel(MakerScreen screen, PictureWork work)
            {
                this.screen = screen; this.work = work; Desk = new StoryDesk(work); style.flexDirection = FlexDirection.Row; this.Back(Page).Round(10);
                VisualElement left = Col().Back(Pink).Round(10).Pad(20, 16); left.style.width = 376; left.style.flexShrink = 0; Add(left);
                left.Put(Text("Characters and series", 22, true).Gap(0, 0, 14), tabs); ScrollView s = Scroll(); s.style.flexBasis = 0; list = s.contentContainer; left.Add(s);
                left.Add(add = Small("New series", () => Leaving(() => { Desk.Open(null); Fill(true); })).Pad(10, 13).Gap(10));
                left.Add(open = Small("Open a series file", () => Leaving(() => { Fill(); Dialogs.Choose("Choose a series file", StoryPack.Filter, false, f => { if (parent != null) Leaving(() => Receive(f[0])); }); })).Pad(10, 13).Gap(8));

                VisualElement right = Col(); right.style.flexGrow = 1; right.style.flexBasis = 0; right.style.minWidth = 0; Add(right);
                page = Scroll(); page.style.flexBasis = 0; form = page.contentContainer.Pad(22, 28); right.Add(page);
                status.style.flexShrink = 1;
                right.Add(Row().Pad(12, 24).Put(drop = Link("Delete", () => Hshop.UI.HsConfirm.Show(screen.Root, "Delete from this computer?", Desk.Sure, "Delete", () => { Desk.Drop(); Fill(true); })), status.Gap(0, 12, 0, 8), Kit.Fill(), Small("Close", Back).Pad(12, 18), save = Primary("Save series", Save).Gap(0, 0, 0, 8)));
                RegisterCallback<KeyDownEvent>(e => { if (e.ctrlKey && e.keyCode == KeyCode.S && Desk.Now != null && !Hshop.UI.HsConfirm.IsOpen && screen.panel == this) { Save(); e.StopPropagation(); } }, TrickleDown.TrickleDown);
                Fill(true);
            }
            public override void Close() { RemoveFromHierarchy(); Uncover(); }
            public override void Back() => Leaving(Close);

            /// Before something else is shown. The game's question has only two answers, so changes are thrown away or the page stays.
            internal void Leaving(Action then)
            {
                if (!Desk.Dirty) { then(); return; }
                string name = Desk.Now.Name.Trim();
                Hshop.UI.HsConfirm.Show(screen.Root, "Leave without saving?", "The changes to " + (name.Length > 0 ? "\u201C" + name + "\u201D" : "the new " + Desk.List.Word) + " are not saved yet.", "Leave", () => { Desk.Close(); then(); });
            }
            internal void Receive(string file) { Desk.Receive(file); Fill(true); }
            internal void Save() { if (Desk.Coming != null) { bool added = Desk.Accept(); Fill(added); if (added) Say("The series was added.", true); return; } bool ok = Desk.Save(); Fill(); if (ok) Say("Saved.", true); }
            private void Say(string s, bool good) { status.text = s ?? ""; status.style.color = good ? Good : Bad; }
            private void Tell(string s, float top = 6, float bottom = 0) => form.Add(Hint(s).Gap(top, 0, bottom));
            private void Name(string s, float top = 18) => form.Add(Caption(s).Gap(top, 0, 6));
            private void Put(string name, string value, Action<string> set, string hint, double height, int most) => form.Add(Entry(value, set, hint, height, most));
            private VisualElement Entry(string value, Action<string> set, string hint, double height, int most)
            {
                void Set(string v) { set(v); if (status.text.Length > 0) Say(null, true); }
                return height > 0 ? PicturePanel.Many(hint, most, value, (float)height + 8, Set) : new Box(hint, most, Set) { Value = value };
            }
            private static Texture2D Shown(Saved s) { try { return s.Shown?.Image.Texture; } catch (Exception) { return null; } }
            private static VisualElement Face(Saved s, float w, float h)
            {
                VisualElement f = Col().Size(w, h).Round(4).Back(Panel); f.style.flexShrink = 0; f.style.alignItems = Align.Center; f.style.justifyContent = Justify.Center;
                if (Shown(s) is Texture2D t) { f.Picture(t); if (w <= h) f.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top); }
                else if (s.Name.Trim().Length > 0) f.Add(Text(new System.Globalization.StringInfo(s.Name.Trim()).SubstringByTextElements(0, 1).ToUpper(), 21, true, Soft, false));
                return f;
            }

            internal void Fill(bool top = false)
            {
                SavedList all = Desk.List; Saved now = Desk.Now; tabs.Clear(); list.Clear(); form.Clear();
                foreach (SavedKind k in new[] { SavedKind.Series, SavedKind.People, SavedKind.Places }) { SavedKind kind = k; tabs.Add(new Choice(StoryDesk.Tabs[(int)k], () => { if (kind != Desk.Kind) Leaving(() => { Desk.Show(kind); Fill(true); }); }) { On = k == Desk.Kind }); }
                foreach (Saved x in all.All)
                {
                    Saved s = x; bool on = Desk.Was == s; VisualElement words = Col().Gap(0, 0, 0, 10).Put(Text(s.Name, 16, true, null, false), Text(Desk.Line(s), 14, false, Soft, false)); words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.flexBasis = 0; words.style.minWidth = 0;
                    Button b = Tap(() => { if (Desk.Was != s) Leaving(() => { Desk.Open(all.Find(s.Stem)); Fill(true); }); }, Face(s, all.Places ? 70 : 50, 50), words).Pad(7, 7).Gap(0, 0, 4).Hover(on ? White : None, on ? White : Page); b.style.justifyContent = Justify.FlexStart; b.style.flexShrink = 0; list.Add(b);
                }
                if (all.All.Count == 0) list.Add(Hint(Desk.Kind == SavedKind.Series ? "No series yet." : Desk.Kind == SavedKind.Places ? "No scenes yet." : "No characters yet.").Gap(8, 0, 0, 6));
                add.Rename("New " + all.Word); open.Show(Desk.Kind == SavedKind.Series); save.SetEnabled(true); save.Rename("Save " + all.Word); save.Show(now != null); drop.Show(Desk.Was != null); Say(Desk.Error, false);
                if (Desk.Coming is StoryPack pack) { save.Rename("Add series"); save.Show(true); save.SetEnabled(!pack.Nothing); Coming(pack); }
                else if (now == null) { form.Add(Text("What this is for", 20, true)); Tell(StoryDesk.Intro, 8); Tell(Desk.Kind == SavedKind.Series ? "Start with a new series, then add its characters from there. You can also save characters without any series. Got a series from somebody? Press Open a series file." : "Choose one on the left, or make a new one.", 10); }
                else
                {
                    form.Add(Text(Desk.Was != null ? Desk.Was.Name : "New " + all.Word, 26, true, null, false)); if (Desk.Joins is Saved to) Tell("It goes into \u201C" + to.Name + "\u201D.", 2, 4);
                    if (Desk.Was != null && Desk.Kind == SavedKind.Series) Items(Desk.Was); else if (Desk.Was != null && Desk.Kind == SavedKind.People) Goods(Desk.Was);
                    Name("Name", 12); Put("Name", now.Name, v => now.Name = v, Desk.Kind == SavedKind.Series ? "For example: The Clockwork Café" : all.Places ? "For example: Old library" : "For example: Yuki", 0, 40);
                    if (Desk.Kind == SavedKind.Series) Series(now); else if (Desk.Kind == SavedKind.People) Person(now); else Place(now);
                }
                if (top) page.scrollOffset = Vector2.zero;
            }

            private void Share()
            {
                Name("Share this series"); Button c = Check(StoryDesk.ShareNotes, v => notes = v, out Action<bool> show); show(notes); form.Add(c);
                form.Add(Row().Gap(8).Put(Small("Save as a file", () =>
                {
                    if (Desk.Dirty && !Desk.Save(true)) { Fill(); return; }
                    Fill(); Saved of = Desk.Was; Dialogs.Save("Save the series", StoryPack.Filter, StoryPack.FileName(of), to => { if (parent != null && Desk.Was == of) ShareTo(to); });
                })));
                Tell(StoryDesk.ShareHint); if (Desk.ShareLora is string l) Tell(l);
            }
            internal void ShareTo(string to) { string done = Desk.Share(to, notes); Say(done ?? Desk.Error, done != null); }
            /// What is in a file from somebody else, before it is added.
            private void Coming(StoryPack p)
            {
                form.Add(Text(p.Series.Name, 26, true, null, false)); Tell("A series from a file. Nothing is added until you press Add series.", 2, 4); if (p.Tells(work.Set) is string t && t.Length > 0) Tell(t, 4);
                if (p.Series.Note.Trim().Length > 0) { Name("What it is about"); form.Add(Text(p.Series.Note.Trim(), 16)); }
                foreach (bool places in new[] { false, true })
                {
                    var of = p.Parts.Where(x => x.Place == places).ToList(); if (of.Count == 0) continue;
                    Name(places ? "Scenes" : "Characters"); VisualElement tiles = Row(true); form.Add(tiles); float w = places ? 146 : 116;
                    foreach (StoryPack.Part x in of) { Label name = Text(x.Saved.Name, 15, true, null, false).Gap(4); name.style.maxWidth = w; VisualElement one = Col().Gap(0, 12, 10).Put(Face(x.Saved, w, places ? 94 : 134), name, Hint(p.About(x))); one.style.width = w; tiles.Add(one); }
                }
                if (p.Clash)
                {
                    Name("Names you already use"); VisualElement r = Row(true); form.Add(r);
                    foreach (bool b in new[] { false, true }) { bool both = b; r.Add(new Choice(StoryPack.Ways[b ? 1 : 0], () => { Desk.Both = both; Fill(); }) { On = Desk.Both == b }); }
                    Tell(StoryPack.WayHints[Desk.Both ? 1 : 0], 4);
                }
                form.Add(Row().Gap(12).Put(Small("Don't add it", () => { Desk.Close(); Fill(true); })));
            }

            private void Go(Func<Item> item, string tells) => Leaving(() => { Close(); screen.LeaveItem(() => screen.Try("The item could not be opened. ", () => { Item it = item(); screen.Open(it); if (it.Dir == null) { screen.Touch(); screen.Say(tells, true); } })); });
            private readonly List<Texture2D> covers = new List<Texture2D>();
            private void Uncover() { foreach (Texture2D t in covers) UnityEngine.Object.Destroy(t); covers.Clear(); }
            private void Items(Saved s)
            {
                Uncover(); string stem = s.Stem; List<Item> of = Desk.Of(s); Name("Volumes and products", 12);
                if (of.Count > 0)
                {
                    ScrollView v = Scroll(); v.style.flexGrow = 0; v.style.maxHeight = 196; VisualElement tiles = v.contentContainer; tiles.style.flexDirection = FlexDirection.Row; tiles.style.flexWrap = Wrap.Wrap;
                    foreach (Item x in of)
                    {
                        string dir = x.Dir;
                        VisualElement pic = Col().Size(38, 50).Round(4).Back(Panel).Gap(0, 10); pic.style.flexShrink = 0; Thumb(pic, Item.Find(dir, "cover"), covers, () => pic.panel != null);
                        VisualElement words = Col().Put(Text(x.Name, 15, true, null, false), Text(x.Format.Name + (x.On ? "" : ", off"), 14, false, Soft, false)); words.style.width = 210; words.style.flexShrink = 0;
                        Button b = Tap(() => Go(() => Item.Load(dir, true), null), pic, words).Pad(6, 8).Gap(0, 6, 4).Hover(None, White); b.style.justifyContent = Justify.FlexStart; b.tooltip = "Open " + x.Name; tiles.Add(b);
                    }
                    form.Add(v);
                }
                form.Add(Row().Gap(4).Put(Small(StoryItems.Last(of) != null ? "Next volume" : "First volume", () => Go(() => Desk.Volume(stem), "A new volume of \u201C" + s.Name + "\u201D. Add its cover, then save it.")))); Tell(StoryDesk.ItemsHint);
            }
            private void Goods(Saved who)
            {
                string stem = who.Stem; Name("Put " + who.Name + " on", 12); VisualElement r = Row(true); form.Add(r);
                foreach (string[] g in StoryItems.Goods) { string[] kind = g; r.Add(Small(g[0], () => Go(() => Desk.Good(kind, stem), who.Name + " is chosen already. Press Make a picture.")).Gap(0, 6, 6)); }
                Tell(StoryDesk.GoodsHint, 0);
            }

            private void Series(Saved s)
            {
                Name("What it is about"); Put("", s.Note, v => s.Note = v, "For example: Two students find a café that only opens at midnight.", 92, 2000);
                Name("Genre"); Put("", s.Genre, v => s.Genre = v, "For example: mystery, slice of life", 0, 80); Tell("Both are notes for you. The model does not read them.");
                Name("Style"); var names = new List<string> { "" }; names.AddRange(work.Set.AllStyles.Select(x => x.Name));
                PicturePanel.Menu(form, names.Contains(s.Style) ? s.Style : "", names, n => n.Length == 0 ? "No style of its own" : n, n => { s.Style = n; Fill(); }); Tell("Chosen for you when you pick this series in the picture maker.");
                Members(s, SavedKind.People); Members(s, SavedKind.Places); Picture(s, "A cover or a logo, so you find it quickly.", false); if (Desk.Was != null) Share();
            }
            private void Members(Saved s, SavedKind kind)
            {
                bool places = kind == SavedKind.Places; List<string> of = s.Members(places); SavedList all = Desk.Of(kind); Name(StoryDesk.Tabs[(int)kind]);
                if (all.All.Count > 0)
                {
                    ScrollView v = Scroll(); v.style.flexGrow = 0; v.style.maxHeight = 270; VisualElement tiles = v.contentContainer; tiles.style.flexDirection = FlexDirection.Row; tiles.style.flexWrap = Wrap.Wrap;
                    foreach (Saved x in all.All)
                    {
                        Saved m = x; float w = places ? 112 : 82, h = places ? 70 : 94; Label name = Text(m.Name, 13, true, null, false).Gap(3); name.style.maxWidth = w; VisualElement one = Col().Put(Face(m, w, h), name); one.style.alignItems = Align.Center; one.style.width = w;
                        Button b = null; b = Tap(() => { if (!of.Remove(m.Stem)) of.Add(m.Stem); b.Border(2.5f, of.Contains(m.Stem) ? Berry : None).Round(8); }, one).Pad(4, 4).Gap(0, 6, 6).Border(2.5f, of.Contains(m.Stem) ? Berry : None).Round(8); b.tooltip = m.Name; tiles.Add(b);
                    }
                    form.Add(v); Tell("Click the ones that belong to this series.", 0, 8);
                }
                form.Add(Row().Put(Small("New " + all.Word, () => { Desk.Add(kind); Fill(true); })));
            }
            private void Person(Saved s)
            {
                foreach (string[] b in Saved.Boxes) { string key = b[0]; Name(b[1], 14); Put("", s[key], v => s[key] = v, b[2], key == "more" ? 76 : 0, 1000); }
                Tell("Write everything that must never change. The more exact, the more alike your pictures get. Leave out the pose and the place.");
                Name("Other outfits"); if (s.Outfits.Count == 0) Tell("For example a uniform, a swimsuit or winter clothes. An outfit takes the place of the usual clothes, so keep clothes out of the other boxes.", 0, 4);
                foreach (Outfit x in s.Outfits)
                {
                    Outfit o = x; VisualElement name = Entry(o.Name, v => o.Name = v, "Name, for example: Uniform", 0, 40); name.style.flexGrow = 1; name.style.flexBasis = 0;
                    form.Add(Col().Back(Panel).Round(8).Pad(12, 12).Gap(0, 0, 8).Put(Row().Put(name, Link("Remove", () => { s.Outfits.Remove(o); Fill(); }).Gap(0, 0, 0, 8)), Entry(o.Words, v => o.Words = v, "For example: white sailor uniform, blue skirt, red ribbon", 56, 600).Gap(8)));
                }
                form.Add(Row().Gap(2).Put(Small("Add an outfit", () => { s.Outfits.Add(new Outfit()); Fill(); })));
                Name("Personality and story"); Put("", s.Note, v => s.Note = v, "For example: Quiet, loves old books, afraid of cats.", 76, 2000); Tell("A note for you. The model does not read it.");
                Picture(s, StoryDesk.FaceHint, true); Sheet(s);
            }
            private void Place(Saved s)
            {
                Name("What it looks like"); Put("", s.Words, v => s.Words = v, "For example: old library, green walls, round window, wooden stairs", 92, 1000); Tell("Name what makes the place special. With a picture, a few words are enough.");
                Picture(s, "New pictures start from this one, so the room stays the same. A picture without people works best.", true);
            }
            private void Picture(Saved s, string hint, bool make)
            {
                Name("Picture");
                if (Shown(s) is Texture2D t) { float k = Mathf.Min(280f / t.width, 250f / t.height); VisualElement pic = Col().Size(t.width * k, t.height * k).Round(4).Gap(0, 0, 10); pic.Picture(t); form.Add(pic); }
                form.Add(Row(true).Put(make ? Small("Make a picture", () => Make(false)).Gap(0, 6, 6) : null, Small("Choose a picture", () => { Saved to = Desk.Now; Dialogs.Choose("Choose a picture", Dialogs.Pictures, false, f => { if (parent != null && Desk.Now == to) Take(f[0]); }); }).Gap(0, 6, 6), s.Picture != null ? Link("Remove", () => { s.Picture = null; s.Forget(); Fill(); }).Gap(0, 0, 6) : null));
                Tell(hint, 2);
            }
            private void Sheet(Saved s)
            {
                Name("Character sheet"); Texture2D t = null; try { t = s.ShownSheet?.Image.Texture; } catch (Exception) { }
                if (t != null) { float k = Mathf.Min(540f / t.width, 360f / t.height); VisualElement pic = Col().Size(t.width * k, t.height * k).Round(4).Gap(0, 0, 10); pic.Picture(t); form.Add(pic); }
                form.Add(Row(true).Put(Small("Make a sheet", () => Make(true)).Gap(0, 6, 6), Small("Choose a sheet", () => { Saved to = Desk.Now; Dialogs.Choose("Choose a character sheet", Dialogs.Pictures, false, f => { if (parent != null && Desk.Now == to) Take(f[0], true); }); }).Gap(0, 6, 6), s.Sheet != null ? Link("Remove", () => { s.Sheet = null; s.Forget(); Fill(); }).Gap(0, 0, 6) : null));
                Tell(StoryDesk.SheetHint, 2);
            }
            internal void Take(string file, bool sheet = false) { try { byte[] b = Pic.Load(file).Bytes; if (sheet) Desk.Now.Sheet = b; else Desk.Now.Picture = b; Desk.Now.Forget(); Desk.Error = null; } catch (Exception e) { Desk.Error = "This picture could not be read. " + e.Message; } Fill(); }
            /// Lets the model draw them. Kept first, because the pictures belong to somebody with a name.
            internal void Make(bool sheet)
            {
                if ((Desk.Dirty || Desk.Was == null) && !Desk.Save(true)) { Fill(); return; }
                Fill(); Saved of = Desk.Was;
                screen.Draw(new List<PictureUse> { sheet ? PictureUse.Sheet(of) : PictureUse.Portrait(of, Desk.Kind == SavedKind.Places) }, null, false, (f, at) => { if (Desk.Was != of) return; Take(f[0], sheet); if (Desk.Error == null) Save(); }, 0, true);
            }
        }
    }
}
