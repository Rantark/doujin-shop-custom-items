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
            protected void Empty() { lines.Clear(); list.Clear(); foreach (Texture2D t in textures) UnityEngine.Object.Destroy(t); textures.Clear(); }
            public override void Close() { if (closed || working) return; closed = true; Empty(); Gone(); RemoveFromHierarchy(); }
            protected virtual void Gone() { }

            private readonly List<(Button tick, Action<bool> show, Func<int, bool> inside)> folders = new List<(Button, Action<bool>, Func<int, bool>)>();
            /// A line for a folder, which ticks everything in it. `inside` says which of the lines those are.
            protected void Folder(string name, string about, int depth, Func<int, bool> inside)
            {
                Button tick = Check(name + "  (" + about + ")", v => { foreach (Line l in lines.Where((l, n) => l.Can && inside(n))) { l.On = v; l.Show(v); } Count(); }, out Action<bool> show); tick.style.alignSelf = Align.FlexStart;
                folders.Add((tick, show, inside)); list.Add(tick.Gap(4, 0, 10, 22 * depth));
            }
            protected void ShowFolders() { foreach (var f in folders) { List<Line> of = lines.Where((l, n) => l.Can && f.inside(n)).ToList(); f.show(of.Count > 0 && of.All(l => l.On)); f.tick.SetEnabled(of.Count > 0); } }

            protected VisualElement Add(string picture, string name, string about, string note, bool bad, bool on, bool can)
            {
                var line = new Line { On = on && can, Can = can }; lines.Add(line);
                Button tick = Check("", v => { line.On = v; Count(); }, out line.Show); line.Show(line.On); tick.SetEnabled(can); tick.style.alignSelf = Align.Center;
                VisualElement pic = Col().Size(38, 50).Round(4).Back(Panel).Gap(0, 12, 0, 4); pic.style.flexShrink = 0; Texture2D t = screen.Thumb(picture); if (t != null) { screen.thumbs.Remove(t); textures.Add(t); pic.Picture(t); }
                VisualElement text = Col().Put(Text(name, 17, true, null, false), about.Length > 0 ? Text(about, 15, false, Soft, false) : null, string.IsNullOrEmpty(note) ? null : Text(note, 15, false, bad ? Bad : Soft)); text.style.flexShrink = 1; text.style.flexGrow = 1; text.style.minWidth = 0;
                VisualElement row = Row().Gap(0, 0, 10).Put(tick, pic, text); row.style.flexShrink = 0; list.Add(row); return row;
            }
        }

        /// Makes a folder, or changes one: its name, and what lies in it.
        internal class FolderPanel : SharePanel
        {
            private readonly List<Item> items; private readonly string old; private readonly Box name;
            public FolderPanel(MakerScreen screen, string folder) : base(screen, folder == null ? "New folder" : "Change folder", "Tick the items that belong in it. Folders only sort your list, the store stays the same.")
            {
                old = folder; items = ItemFolders.All().Select(d => Item.Load(d, false)).OrderBy(i => folder != null && ItemFolders.Under(i.Dir) == folder ? 0 : 1).ToList();
                head.Add(Caption("Name").Gap(14)); head.Add(name = new Box("", 100, v => Count())); name.Value = folder ?? ""; name.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return && go.enabledSelf) { e.StopPropagation(); if (!working) Go(); } }, TrickleDown.TrickleDown);
                head.Add(Hint("For a folder inside a folder, write both: Series/Volumes. A name that starts with _ switches everything in it off.").Gap(6));
                foreach (Item i in items) { string under = ItemFolders.Under(i.Dir); Add(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Format.Name + (under.Length > 0 && under != folder ? ", in " + under : ""), null, false, folder != null && under == folder, true); }
                if (items.Count == 0) list.Add(Hint("There are no items yet."));
                if (folder != null) { Button away = Link("Remove this folder and keep its items", () => { if (!working) End(() => Folders.Remove(old) ? "The folder was removed. Its items are still here." : "The items were taken out. The folder has other files in it, so it is still there."); }); away.style.alignSelf = Align.FlexStart; away.Q<Label>().style.color = Bad; options.Add(away); }
                Count(); if (folder == null) schedule.Execute(() => name.Focus()).StartingIn(80);
            }
            private void End(Func<string> act) { bool ok = false; working = true; Say("One moment\u2026", true); schedule.Execute(() => { string wrong = screen.Arrange(act); ok = wrong == null; working = false; if (ok) Close(); else Say(wrong, false); }).StartingIn(60); }
            protected override void Count() { if (name == null) return; go.Rename(old == null ? "Create folder" : "Save folder"); go.SetEnabled(Folders.Clean(name.Value).Length > 0); all.Rename(lines.Any(l => !l.On) ? "Select all" : "Select none"); all.SetEnabled(lines.Count > 0); Say(null, true); }
            protected override void Go()
            {
                if (Folders.Wrong(name.Value, old) is string wrong) { Say(wrong, false); return; }
                string now = Folders.Clean(name.Value); List<string> some = items.Where((x, n) => lines[n].On).Select(i => i.Dir).ToList();
                End(() => { Folders.Arrange(old, now, some); return old == null ? "The folder \u201C" + Folds.Name(now) + "\u201D was made." : "The folder was saved."; });
            }
        }

        private void EditFolder(string folder) => LeaveItem(() => { if (panel == null && !busy) Lay(new FolderPanel(this, folder)); });

        /// Moves items and folders around. The open item goes along, and the game looks where everything is now. Gives back what went wrong.
        private string Arrange(Func<string> act)
        {
            string wrong = null, done = null, was = Item.Dir; Folders.Begin(); Folds.Still = true;
            try { done = act(); } catch (Exception e) { wrong = e.Message; }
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
            if (ItemFolders.Under(dir).Equals(folder, StringComparison.OrdinalIgnoreCase)) return;
            bool open = dir == Item.Dir;   // saving it first can give its folder another name
            LeaveItem(() => Root.schedule.Execute(() => { if (open) dir = Item.Dir; Arrange(() => { Folders.Put(dir, folder); return folder.Length == 0 ? "The item is not in a folder any more." : "The item is in \u201C" + Folds.Name(folder) + "\u201D now."; }); }));
        }

        internal class ExportPanel : SharePanel
        {
            private readonly List<Item> items; private bool editable; private Box name, author, version; private bool named, signed, numbered;
            public ExportPanel(MakerScreen screen) : base(screen, "Export items", "Packs items or whole folders into one zip file that you can upload or send. Others press Import and choose the file, or unzip it into the folder of their game.")
            {
                List<KeyValuePair<string, List<Item>>> groups = Folds.Of(ItemFolders.All().Select(d => Item.Load(d, false)).ToList()); items = groups.SelectMany(g => g.Value).ToList();
                foreach (var g in groups)
                {
                  int depth = Folds.Depth(g.Key), inside = g.Key.Length == 0 ? 0 : items.Count(i => Folds.In(i, g.Key));
                  if (inside > 0) Folder(Folds.Name(g.Key), inside == 1 ? "1 item" : inside + " items", depth - 1, n => Folds.In(items[n], g.Key));
                  foreach (Item i in g.Value)
                    Add(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Problem != null ? "" : i.Format.Name, i.Problem != null ? "Needs fixing first" : null, true, i.Dir == screen.Item.Dir, i.Problem == null).Gap(0, 0, 10, 22 * depth);
                }
                if (items.Count == 0) list.Add(Hint("There are no items yet. Make one first."));
                name = new Box("", 100, v => { named = true; Count(); }); author = new Box("", 100, v => { signed = true; Count(); }); version = new Box("", 100, v => { numbered = true; Count(); });
                VisualElement last = Field("Version", version); last.style.flexGrow = 0; last.style.flexBasis = 110; last.style.marginLeft = 16; VisualElement by = Field("Made by", author); by.style.marginLeft = 16;
                VisualElement about = Row().Put(Field("Name of the pack", name), by, last).Gap(0, 0, 12); about.style.alignItems = Align.FlexStart; options.Add(about);
                options.Add(Check("Include text that can still be edited, and uncropped pictures", v => editable = v, out _));
                Count();
            }
            private PackInfo Pack => new PackInfo { Name = PackInfo.Clean(name.Value), Author = PackInfo.Clean(author.Value), Version = PackInfo.Clean(version.Value) };
            /// What nobody typed yet follows what is ticked.
            private void Suggest() { PackInfo p = PackInfo.For(Picked); if (!named) name.Value = p.Name; if (!signed) author.Value = p.Author; if (!numbered) version.Value = p.Version; }
            private List<Item> Picked => items.Where((x, n) => lines[n].On).ToList();
            protected override void Count() { if (version == null) return; int n = Picked.Count; Suggest(); ShowFolders(); go.Rename(n == 1 ? "Export 1 item" : "Export " + n + " items"); go.SetEnabled(n > 0 && Pack.Name.Length > 0); all.Rename(lines.Any(l => l.Can && !l.On) ? "Select all" : "Select none"); all.SetEnabled(lines.Any(l => l.Can)); Say(null, true); }
            protected override void Go()
            {
                List<Item> some = Picked; PackInfo pack = Pack; Dialogs.Save("Save the pack", "Zip file|*.zip", Export.FileName(pack), to => Write(some, to, pack));
            }
            private void Write(List<Item> some, string to, PackInfo pack)
            {
                if (!to.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) to += ".zip";
                Work("Packing\u2026", () => { try { Export.Write(some, to, editable, pack); pack.Keep(some); Say("Saved as " + Path.GetFileName(to) + " (" + Math.Max(.1, new FileInfo(to).Length / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB).", true); } catch (Exception e) { Say("The items could not be exported. " + e.Message, false); } });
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
            public ImportPanel(MakerScreen screen) : base(screen, "Import items", "Choose a zip file with items, or a folder. A folder is searched with everything in it. Items made with other programs are read as well as possible.")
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
                foreach (Import.Found f in found.Items) Add(f.Picture, f.Title, f.Type + (f.Under.Length > 0 ? (f.Type.Length > 0 ? ", in " : "In ") + f.Under : ""), f.Problem ?? (f.Same ? "You already have this one." : f.Have != null ? "You have another version of it. " + f.Note : f.Note), !f.Can, f.Take, f.Can && !f.Same);
                same.Show(found.Items.Any(f => f.Can && f.Have != null && !f.Same));
                Count();
                if (found.Items.Count == 0) Say("There are no items in \u201C" + found.Name + "\u201D.", false); else if (found.Cut) Say("This folder is very large, so only a part of it was searched. Choose a folder closer to the items.", false); else if (found.About != null) Say(found.About, true);
            });
            private int Ready() { if (found == null) return 0; for (int i = 0; i < lines.Count; i++) found.Items[i].Take = lines[i].On; return found.Items.Count(f => f.Take && f.Can && !(f.Have != null && known == Known.Skip)); }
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
