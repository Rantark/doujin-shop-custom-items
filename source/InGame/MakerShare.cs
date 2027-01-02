using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems.Maker
{
    using ItemMaker;
    using static Kit;

    /// Packing items for other people, and adding theirs.
    internal partial class MakerScreen
    {
        private void OpenExport() => LeaveItem(() => { if (panel == null && !busy) Lay(new ExportPanel(this)); });
        private void OpenImport() => LeaveItem(() => { if (panel == null && !busy) Lay(new ImportPanel(this)); });

        /// The game takes the new items in at once.
        private void Taken(List<string> dirs)
        {
            foreach (string d in dirs) Live.Update(d);
            if (Item.Dir != null && Directory.Exists(Item.Dir)) Open(Item.Load(Item.Dir, true)); else if (Item.Dir != null) Open(new Item());
            RefreshList();
        }

        internal abstract class SharePanel : Sheet
        {
            protected readonly MakerScreen screen; protected readonly VisualElement head, list, options; protected readonly Label status; protected readonly Button go, all;
            protected class Line { public bool On, Can; public Action<bool> Show; }
            protected readonly List<Line> lines = new List<Line>(); private readonly List<Texture2D> textures = new List<Texture2D>(); private bool closed; protected bool working;

            protected SharePanel(MakerScreen screen, string title, string text)
            {
                this.screen = screen; this.Back(Page).Round(10).Pad(18, 28);
                Add(head = Col().Put(Text(title, 24, true), Hint(text).Gap(6))); head.style.flexShrink = 0;
                ScrollView s = Scroll(); s.style.flexBasis = 0; list = s.contentContainer; Add(s.Gap(12, 0, 12));
                Add(options = Col()); options.style.flexShrink = 0;
                Add(status = Text("", 16, true).Gap(8)); status.style.flexShrink = 0; status.Show(false);
                go = Primary("", () => { if (!working) Go(); }).Gap(0, 0, 0, 8); all = Link("Select all", () => { bool on = lines.Any(l => l.Can && !l.On); foreach (Line l in lines) if (l.Can) { l.On = on; l.Show(on); } Count(); });
                VisualElement row = Row().Gap(12).Put(all, Kit.Fill(), Small("Close", Close).Pad(12, 18), go); row.style.flexShrink = 0; Add(row);
            }
            protected abstract void Go();
            protected abstract void Count();
            protected void Say(string s, bool good) { status.text = s ?? ""; status.style.color = good ? Good : Bad; status.Show(!string.IsNullOrEmpty(s)); }
            /// Shows what is going on first: large packs take a moment.
            protected void Work(string what, Action act) { working = true; Say(what, true); schedule.Execute(() => { try { act(); } catch (Exception e) { Say(e.Message, false); } finally { working = false; } }).StartingIn(60); }
            private int drawn;
            protected void Empty() { drawn++; lines.Clear(); list.Clear(); foreach (Texture2D t in textures) UnityEngine.Object.Destroy(t); textures.Clear(); }
            public override void Close() { if (closed || working) return; closed = true; Empty(); Gone(); RemoveFromHierarchy(); }
            protected virtual void Gone() { }

            protected VisualElement Add(string picture, string name, string about, string note, bool bad, bool on, bool can)
            {
                var line = new Line { On = on && can, Can = can }; lines.Add(line);
                Button tick = Check("", v => { line.On = v; Count(); }, out line.Show); line.Show(line.On); tick.SetEnabled(can); tick.style.alignSelf = Align.Center;
                VisualElement pic = Col().Size(38, 50).Round(4).Back(Panel).Gap(0, 12, 0, 4); pic.style.flexShrink = 0; int now = drawn; Thumb(pic, picture, textures, () => !closed && now == drawn);
                VisualElement text = Col().Put(Text(name, 17, true, null, false), about.Length > 0 ? Text(about, 15, false, Soft, false) : null, string.IsNullOrEmpty(note) ? null : Text(note, 15, false, bad ? Bad : Soft)); text.style.flexShrink = 1; text.style.flexGrow = 1; text.style.minWidth = 0;
                VisualElement row = Row().Gap(0, 0, 10).Put(tick, pic, text); row.style.flexShrink = 0; list.Add(row); return row;
            }
        }

        /// Makes a folder, or changes one: its name, and what lies in it.
        internal class FolderPanel : SharePanel
        {
            private readonly List<Item> items; private readonly string old; private readonly Box name, author, version, url; private bool pack; private readonly Label hint; private readonly VisualElement more; private readonly Button turn, page, away, sub;
            public FolderPanel(MakerScreen screen, string folder, bool pack, string start = "") : base(screen, "", " ")
            {
                PackInfo was = folder != null ? PackInfo.Read(Folders.Full(folder)) : null; this.pack = pack || was != null || folder != null && Folders.IsPack(folder); old = folder; items = ItemFolders.All().Select(d => Item.Load(d, false)).OrderBy(i => folder != null && ItemFolders.Under(i.Dir) == folder ? 0 : 1).ToList();
                head.Add(Caption("Name").Gap(14)); head.Add(name = new Box("", 100, v => Count())); name.Value = folder == null ? start : this.pack ? Folders.PackTyped(folder) : folder; name.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return && go.enabledSelf) { e.StopPropagation(); if (!working) Go(); } }, TrickleDown.TrickleDown);
                author = new Box("", 100, v => Count()); version = new Box("", 100, v => Count()); url = new Box("", 500, v => Count()); author.Value = was?.Author ?? PackInfo.Me; version.Value = was?.Version ?? "1.0.0"; url.Value = was?.Url ?? "";
                VisualElement last = Field("Version", version), web = Field("Web page with updates (optional)", url); last.style.flexGrow = 0; last.style.flexBasis = 110; last.style.marginLeft = web.style.marginLeft = 16; VisualElement line = Row().Put(Field("Made by", author), last, web); line.style.alignItems = Align.FlexStart;
                page = Link("Open this page", () => { if (PackInfo.Link(url.Value) is string l && l.Length > 0) Application.OpenURL(l); }); page.style.alignSelf = Align.FlexStart; head.Add(more = Col().Put(line, page).Gap(10)); head.Add(hint = Hint("").Gap(6));
                foreach (Item i in items) { string under = ItemFolders.Under(i.Dir); Add(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Format.Name + (under.Length > 0 && under != folder ? ", in " + under : ""), null, false, folder != null && under == folder, true); }
                if (items.Count == 0) list.Add(Hint("There are no items yet."));
                turn = Link("Make this folder a pack", () => { if (working) return; this.pack = true; name.Value = Folders.PackTyped(old); Kind(); }); turn.style.alignSelf = Align.FlexStart; options.Add(turn.Gap(0, 0, 6));
                sub = Link("Add a folder inside this pack", () => { if (working) return; Close(); screen.EditFolder(null, false, old + "/"); }); sub.style.alignSelf = Align.FlexStart; options.Add(sub.Gap(0, 0, 6));
                if (folder != null) { away = Link("Remove", () => { if (!working) End(() => Folders.Remove(old) ? "Removed. Its items are still here." : "The items were taken out. The folder has other files in it, so it is still there."); }); away.style.alignSelf = Align.FlexStart; away.Q<Label>().style.color = Bad; options.Add(away); }
                Kind(); if (folder == null) schedule.Execute(() => name.Focus()).StartingIn(80);
            }
            private void Kind()
            {
                string what = pack ? "pack" : "folder"; List<Label> l = head.Children().OfType<Label>().ToList(); l[0].text = (old == null ? "New " : "Change ") + what; more.Show(pack); turn.Show(old != null && !pack); sub.Show(old != null); sub.Rename("Add a folder inside this " + what);
                l[1].text = pack ? "Tick the items that belong in it. A pack is a folder that you can share as a whole, and the Custom tab can show it alone." : "Tick the items that belong in it. Folders only sort your list, the store stays the same.";
                hint.text = pack ? "A name that starts with _ switches everything in it off." : "For a folder inside a folder, write both: Series/Volumes. A name that starts with _ switches everything in it off."; away?.Rename("Remove this " + what + " and keep its items"); Count();
            }
            private void End(Func<string> act) { bool ok = false; working = true; Say("One moment\u2026", true); schedule.Execute(() => { string wrong = screen.Arrange(act); ok = wrong == null; working = false; if (ok) Close(); else Say(wrong, false); }).StartingIn(60); }
            protected override void Count() { if (turn == null) return; go.Rename((old == null ? "Create " : "Save ") + (pack ? "pack" : "folder")); go.SetEnabled((pack ? Folders.ForPack(old, name.Value) : Folders.Clean(name.Value)).Length > 0); page.Show(PackInfo.Link(url.Value)?.Length > 0); all.Rename(lines.Any(l => !l.On) ? "Select all" : "Select none"); all.SetEnabled(lines.Count > 0); Say(null, true); }
            protected override void Go()
            {
                string now = pack ? Folders.ForPack(old, name.Value) : Folders.Clean(name.Value);
                if (Folders.Wrong(now, old) is string wrong) { Say(wrong.Replace("folder with this name", pack ? "pack or folder with this name" : "folder with this name"), false); return; }
                if (pack && PackInfo.Link(url.Value) == null) { Say("This is not the address of a web page. It should look like https://example.com/my-pack.", false); return; }
                List<string> some = items.Where((x, n) => lines[n].On).Select(i => i.Dir).ToList();
                var info = new PackInfo { Name = name.Value, Author = PackInfo.Clean(author.Value), Version = PackInfo.Clean(version.Value), Url = PackInfo.Link(url.Value) ?? "" };
                End(() =>
                {
                    if (pack) Folders.ArrangePack(old, info, some); else Folders.Arrange(old, now, some); string into = "";
                    if (old == null && screen.Item.Dir == null) { screen.Item.Into = Folders.Full(now); into = " The new item goes into it when you save it."; }
                    return "The " + (pack ? "pack" : "folder") + (old == null ? " \u201C" + Folds.Name(now) + "\u201D was made." : " was saved.") + into;
                });
            }
        }

        /// Puts one item into another pack or folder.
        internal class MovePanel : SharePanel
        {
            private readonly List<string> to; private Line now;
            public MovePanel(MakerScreen screen) : base(screen, "Move \u201C" + screen.Item.Name + "\u201D", "Choose the pack or folder it should be in. The item stays the same for your shop and your saves.")
            {
                to = Folders.Places(); string at = ItemFolders.Under(screen.Item.Dir); if (at.Length == 0) at = Folds.Other;
                foreach (string f in to) { bool here = f.Equals(at, StringComparison.OrdinalIgnoreCase); VisualElement line = Add(null, Folds.Name(f), here ? "It is here now" : Folders.Kind(f), null, false, false, !here); line[1].Show(false); line.Gap(0, 0, 10, 22 * Math.Max(0, Folds.Depth(f) - 1)); }
                all.visible = false; go.Rename("Move it here"); Count();
            }
            protected override void Count() { Line next = lines.FirstOrDefault(l => l != now && l.On) ?? (now != null && now.On ? now : null); foreach (Line l in lines) { l.On = l == next; l.Show(l.On); } now = next; go.SetEnabled(now != null); }
            protected override void Go() { string f = to[lines.IndexOf(now)], dir = screen.Item.Dir; Close(); screen.PutInto(dir, f); }
        }
        private void OpenMove() => LeaveItem(() => { if (panel == null && !busy && Item.Dir != null) Lay(new MovePanel(this)); });

        /// An item that is just being made stays on screen, and goes into the new pack.
        private void EditFolder(string folder, bool pack = false, string start = "") { void Show() { if (panel == null && !busy) Lay(new FolderPanel(this, folder, pack, start)); } if (folder == null && Item.Dir == null) Show(); else LeaveItem(Show); }
        internal void NewIn(string folder) => LeaveItem(() => { Open(new Item { Into = Folders.Full(folder) }); title.Focus(); Say("The new item goes into \u201C" + Folds.Name(folder) + "\u201D when you save it.", true); });

        /// Moves items and folders around. The open item goes along, and the game looks where everything is now. Gives back what went wrong.
        private string Arrange(Func<string> act)
        {
            string wrong = null, done = null, was = Item.Dir; Folders.Begin(); Folds.Still = true;
            try { done = act(); } catch (Exception e) { wrong = e.Message; }
            if (was == null && Item.Into != null) Item.Into = Folders.Now(Item.Into);
            try { try { Live.Sync(); } catch (Exception e) { Plugin.Log.LogError(e); } RefreshList(); if (was != null) Open(Item.Load(Folders.Now(was), true)); } finally { Folds.Still = false; }
            Say(wrong ?? done, wrong == null); return wrong;
        }

        // ---- dragging an item onto a folder, or onto an item in one

        private string heldItem; private bool dragged; private Vector2 heldAt; private VisualElement ghost;
        private void CanDrag(Button b, string dir, string name)
        {
            b.RegisterCallback<PointerDownEvent>(e => { dragged = false; heldItem = e.button == 0 && !busy ? dir : null; heldAt = e.position; }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (heldItem != dir) return; Vector2 p = e.position; if (!dragged && (p - heldAt).magnitude < 8) return;
                if (!dragged) { dragged = true; ghost = Text(name, 15, true, White, false).Back(Berry).Round(8).Pad(6, 12); ghost.pickingMode = PickingMode.Ignore; ghost.style.position = Position.Absolute; ghost.style.maxWidth = 240; Root.Add(ghost); over = p; ghost.schedule.Execute(AtEdge).Every(25); }
                Vector2 l = Root.WorldToLocal(p); ghost.style.left = l.x + 14; ghost.style.top = l.y + 10; over = p; MarkFolder(Under(p));
            }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(e => { string to = dragged && heldItem == dir ? Under(e.position) : null; Drop(); Root.schedule.Execute(() => dragged = false); if (to != null) PutInto(dir, to); }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerCaptureOutEvent>(_ => Drop()); b.RegisterCallback<DetachFromPanelEvent>(_ => { if (heldItem == dir) Drop(); });
        }
        private Vector2 over;
        /// A long list goes on by itself while an item is held at its top or bottom.
        private void AtEdge()
        {
            ScrollView s = list.GetFirstAncestorOfType<ScrollView>(); Rect r = s.worldBound; if (ghost == null || over.x < r.xMin || over.x > r.xMax) return;
            float by = over.y < r.yMin + 30 ? -10 : over.y > r.yMax - 30 ? 10 : 0; if (by == 0) return;
            s.scrollOffset = new Vector2(0, Mathf.Clamp(s.scrollOffset.y + by, 0, Mathf.Max(0, list.layout.height - s.contentViewport.layout.height))); MarkFolder(Under(over));
        }
        private void Drop() { heldItem = null; ghost?.RemoveFromHierarchy(); ghost = null; MarkFolder(null); }
        private void MarkFolder(string folder) { foreach (var h in heads) h.Value.Item1.parent.parent.Back(h.Key == folder ? White : None); }
        /// The folder at a place on the screen: "" outside of all folders, null beside the list.
        private string Under(Vector2 p)
        {
            if (!list.GetFirstAncestorOfType<ScrollView>().worldBound.Contains(p)) return null;
            foreach (var h in heads) { VisualElement line = h.Value.Item1.parent.parent; if (line.Shown() && line.worldBound.Contains(p)) return h.Key; }
            foreach (var r in rows) if (r.Item1.Shown() && r.Item1.worldBound.Contains(p)) return r.Item2;
            return "";
        }
        internal void PutInto(string dir, string folder)
        {
            if (folder == Folds.Other) folder = "";
            if (ItemFolders.Under(dir).Equals(folder, StringComparison.OrdinalIgnoreCase)) return;
            bool open = dir == Item.Dir;   // saving it first can give its folder another name
            LeaveItem(() => Root.schedule.Execute(() => { if (open) dir = Item.Dir; Arrange(() => { Folders.Put(dir, folder); return folder.Length == 0 ? "The item is under Other now." : "The item is in \u201C" + Folds.Name(folder) + "\u201D now."; }); }));
        }

        internal class ExportPanel : SharePanel
        {
            private readonly List<Export.Parcel> rows = new List<Export.Parcel>(); private readonly List<Label> tells = new List<Label>(); private bool editable, raise; private readonly Button next; private readonly Action<bool> showNext;
            public ExportPanel(MakerScreen screen) : base(screen, "Export packs", "Puts packs into one zip file that you can upload or send. Others press Import and choose the file, or unzip it into the folder of their game.")
            {
                List<Item> items = ItemFolders.All().Select(d => Item.Load(d, false)).ToList(); string now = screen.Item.Dir;
                foreach (Export.Parcel p in Export.Split(items))
                    if (p.Folder != null)
                    {
                        List<Item> good = p.Items.Where(i => i.Problem == null).ToList(); int bad = p.Items.Count - good.Count; bool on = p.Items.Any(i => i.Dir == now); if (good.Count > 0) p.Items = good;
                        VisualElement row = Add(Picture(p.Items[0]), p.Info.Name, " ", bad > 0 ? (bad == 1 ? "1 item needs" : bad + " items need") + " fixing first and " + (bad == 1 ? "is" : "are") + " left out" : null, true, on && good.Count > 0, good.Count > 0);
                        rows.Add(p); tells.Add((Label)row[2][1]);
                    }
                    else
                    {
                        list.Add(Caption("Single items").Gap(8, 0, 10));
                        foreach (Item i in p.Items) { Add(Picture(i), i.Name, i.Problem != null ? "" : i.Format.Name, i.Problem != null ? "Needs fixing first" : null, true, i.Dir == now, i.Problem == null); rows.Add(new Export.Parcel { Info = p.Info, Items = { i } }); tells.Add(null); }
                    }
                if (items.Count == 0) list.Add(Hint("There are no items yet. Make one first."));
                options.Add(next = Check("Increment version, for example from 1.0.0 to 1.1.0", v => { raise = v; Count(); }, out showNext));
                options.Add(Check("Include text that can still be edited, and uncropped pictures", v => editable = v, out _));
                Count();
            }
            private static string Picture(Item i) => Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header");
            private List<Export.Parcel> Picked => rows.Where((x, n) => lines[n].On).ToList();
            protected override void Count()
            {
                if (next == null) return; List<Export.Parcel> p = Picked; int packs = p.Count(x => x.Folder != null);
                for (int n = 0; n < rows.Count; n++) if (tells[n] != null) tells[n].text = Export.Tell(rows[n], raise && lines[n].On);
                go.Rename("Export " + Export.Words(packs, p.Count - packs)); go.SetEnabled(p.Count > 0); next.SetEnabled(packs > 0); all.Rename(lines.Any(l => l.Can && !l.On) ? "Select all" : "Select none"); all.SetEnabled(lines.Any(l => l.Can)); Say(null, true);
            }
            protected override void Go() { List<Export.Parcel> p = Picked; Dialogs.Save("Save the pack", "Zip file|*.zip", Export.FileName(p.SelectMany(x => x.Items).ToList()), to => Write(p, to)); }
            private void Write(List<Export.Parcel> p, string to)
            {
                if (!to.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) to += ".zip";
                Work("Packing\u2026", () =>
                {
                    try
                    {
                        Export.Write(p.SelectMany(x => x.Items).ToList(), to, editable, raise);
                        if (raise) foreach (Export.Parcel x in p) if (x.Folder != null) x.Info.Version = PackInfo.Next(x.Info.Version);
                        raise = false; showNext(false); Count(); Say("Saved as " + Path.GetFileName(to) + " (" + Math.Max(.1, new FileInfo(to).Length / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB).", true);
                    }
                    catch (Exception e) { Say("The packs could not be exported. " + e.Message, false); }
                });
            }
        }

        /// Picture files that are larger than the game can show, made smaller, and their originals brought back.
        internal class SlimPanel : SharePanel
        {
            private List<Slim> items = new List<Slim>(); private readonly Button back, forget; private bool sure;
            public SlimPanel(MakerScreen screen) : base(screen, Slim.Title, Slim.About)
            {
                back = Link("Bring back the originals", () => { if (!working) Bring(); }); forget = Link("Delete the kept originals", () => { if (!working) Forget(); }); options.Add(Row().Gap(0, 0, 8).Put(back, forget.Gap(0, 0, 0, 16)));
                Work("Looking for large pictures\u2026", () => { Look(); Say(null, true); });
            }
            private List<Slim> Picked => items.Where((x, n) => lines[n].On).ToList();
            private void Look()
            {
                items = Slim.Find(); Empty();
                foreach (Slim i in items) { string under = ItemFolders.Under(i.Dir); Add(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Item.Name, i.Item.Format.Name + (under.Length > 0 ? ", in " + under : ""), i.Note, false, i.Pictures.Count > 0, true); }
                if (items.Count == 0) list.Add(Hint("None of your items has a picture that is too large."));
                Count();
            }
            protected override void Count()
            {
                List<Slim> p = Picked; int n = p.Sum(s => s.Pictures.Count); go.Rename(n == 1 ? "Shrink 1 picture" : "Shrink " + n + " pictures"); go.SetEnabled(n > 0);
                bool any = p.Any(s => s.Originals > 0); back.SetEnabled(any); forget.SetEnabled(any); back.Show(items.Any(s => s.Originals > 0)); forget.Show(items.Any(s => s.Originals > 0)); sure = false; forget.Rename("Delete the kept originals");
                all.Rename(lines.Any(l => !l.On) ? "Select all" : "Select none"); all.SetEnabled(lines.Count > 0); Say(null, true);
            }
            protected override void Go()
            {
                var job = new Slim.Job(); IEnumerator<string> steps = Slim.Run(Picked, job).GetEnumerator(); working = true; list.SetEnabled(false); go.SetEnabled(false); all.SetEnabled(false); back.SetEnabled(false); forget.SetEnabled(false);
                void Next()
                {
                    bool more; try { more = steps.MoveNext(); } catch (Exception e) { more = false; job.Failed++; job.Error = e.Message; }
                    if (more) { Say(steps.Current, true); schedule.Execute(Next).StartingIn(20); return; }
                    list.SetEnabled(true); try { screen.Taken(job.Dirs); Look(); Say(job.Text, job.Failed == 0); } catch (Exception e) { Say(e.Message, false); } finally { working = false; }
                }
                Next();
            }
            private void Bring() => Work("Bringing them back\u2026", () =>
            {
                int n = 0, left = 0; string wrong = null; var dirs = new List<string>();
                foreach (Slim s in Picked.Where(s => s.Originals > 0)) try { n += s.Restore(out int l); left += l; dirs.Add(s.Dir); } catch (Exception e) { wrong = e.Message; }
                screen.Taken(dirs); Look(); Say(wrong ?? (n == 1 ? "1 original is back." : n + " originals are back.") + (left > 0 ? " " + left + " stayed kept, because their pictures were changed since." : ""), wrong == null);
            });
            private void Forget()
            {
                if (!sure) { sure = true; forget.Rename("Really delete them?"); Say("They go to the Recycle Bin. The smaller pictures stay.", true); return; }
                Work("Deleting\u2026", () => { foreach (Slim s in Picked.Where(s => s.Originals > 0)) s.Forget(); Look(); Say("The kept originals are in the Recycle Bin.", true); });
            }
        }

        internal class ImportPanel : SharePanel
        {
            private Import found; private Known known = Known.Skip; private readonly VisualElement same;
            public ImportPanel(MakerScreen screen) : base(screen, "Import packs", "Choose a zip file with packs or items, or a folder. A folder is searched with everything in it. Items made with other programs are read as well as possible.")
            {
                head.Add(Row().Gap(12).Put(Small("Choose a zip file", () => { if (working) return; Dialogs.Choose("Choose a zip file with items", "Zip file|*.zip", false, f => Read(f[0])); }), Small("Choose a folder", () => { if (working) return; Dialogs.Folder("Choose a folder with items", Read); }).Gap(0, 0, 0, 8)));
                VisualElement choices = Row(true); options.Add(same = Col().Put(Caption("Items you already have"), choices)); same.Show(false);
                foreach (var o in new[] { (Known.Skip, "Leave mine as they are"), (Known.Replace, "Replace mine"), (Known.Both, "Keep both") }) { Known k = o.Item1; choices.Add(new Choice(o.Item2, () => { known = k; Mark(choices, c => (Known)c.Tag == k); Count(); }) { Tag = k, On = k == known }); }
                same.Add(Hint("Replaced items go to the Recycle Bin. With \u201CKeep both\u201D the new ones get their own ID."));
                Count();
            }
            internal void Read(string path) => Work("Looking for items\u2026", () =>
            {
                Import next = Import.Read(path); found?.Dispose(); found = next; Empty();
                foreach (Import.Group g in found.Groups) Add(g.Picture, g.Name, g.About, g.Note, !g.Items.Any(f => f.Can), g.Take, g.Can);
                same.Show(found.Items.Any(f => f.Can && f.Have != null && !f.Same));
                Count();
                if (found.Items.Count == 0) Say("There are no items in \u201C" + found.Name + "\u201D.", false); else if (found.Cut) Say("This folder is very large, so only a part of it was searched. Choose a folder closer to the items.", false); else if (found.Links != null) Say(found.Links, true);
            });
            private int Ready() { if (found == null) return 0; for (int i = 0; i < lines.Count; i++) found.Groups[i].Set(lines[i].On); return found.Items.Count(f => f.Take && f.Can && !(f.Have != null && known == Known.Skip)); }
            protected override void Count() { int n = Ready(); go.Rename(n == 1 ? "Add 1 item" : "Add " + n + " items"); go.SetEnabled(n > 0); all.Rename(lines.Any(l => l.Can && !l.On) ? "Select all" : "Select none"); all.visible = lines.Any(l => l.Can); Say(null, true); }
            protected override void Go()
            {
                if (Ready() == 0) return;
                Work("Adding\u2026", () =>
                {
                    List<string> now = found.Add(known, out List<string> wrong); Empty(); found.Dispose(); found = null; same.Show(false);
                    screen.Taken(now); Count();
                    Say((now.Count == 1 ? "1 item was added. It is" : now.Count + " items were added. They are") + " in the store now, under Custom." + (wrong.Count > 0 ? " Not added: " + string.Join(" ", wrong) : ""), wrong.Count == 0);
                });
            }
            protected override void Gone() => found?.Dispose();
        }
    }
}
