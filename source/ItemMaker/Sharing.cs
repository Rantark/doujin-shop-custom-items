using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ItemMaker
{
    /// What the windows for packing and for adding items have in common: a list to tick, and a button below it.
    internal abstract class ShareWindow : Window
    {
        protected readonly ResourceDictionary res;
        protected readonly StackPanel head = new StackPanel { Margin = new Thickness(24, 20, 24, 12) }, list = new StackPanel { Margin = new Thickness(24, 4, 24, 12) }, foot = new StackPanel { Margin = new Thickness(24, 12, 24, 20) };
        protected readonly TextBlock status; protected readonly Button go, all; protected readonly StackPanel options = new StackPanel();
        protected readonly List<CheckBox> boxes = new List<CheckBox>();

        protected ShareWindow(Window owner, ResourceDictionary res, string title, string text)
        {
            this.res = res; Owner = owner; Title = "Custom Item Maker"; Icon = owner.Icon; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 620; Height = Math.Min(700, SystemParameters.WorkArea.Height); MinWidth = 480; MinHeight = 420;
            Background = Ui.Brush("#FCF3F5"); Foreground = Ui.Brush("#2A1830"); FontFamily = new FontFamily("Segoe UI, Yu Gothic UI"); FontSize = 14; UseLayoutRounding = true;
            Resources.MergedDictionaries.Add(res);
            head.Children.Add(new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeights.SemiBold });
            head.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0) });
            status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed };
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            go = new Button { Style = (Style)res["Primary"], Margin = new Thickness(8, 0, 0, 0) }; go.Click += (s, e) => Go();
            all = new Button { Style = (Style)res["Link"], Content = "Select all", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            all.Click += (s, e) => { bool on = boxes.Any(b => b.IsEnabled && b.IsChecked != true); foreach (CheckBox b in boxes) if (b.IsEnabled) b.IsChecked = on; Count(); };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            row.Children.Add(new Button { Content = "Close", IsCancel = true }); row.Children.Add(go);
            var low = new Grid(); low.Children.Add(all); low.Children.Add(row);
            foot.Children.Add(options); foot.Children.Add(status); foot.Children.Add(low);
            var d = new DockPanel(); DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(head); d.Children.Add(foot);
            d.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = list }); Content = d;
        }

        protected abstract void Go();
        protected abstract void Count();
        protected void Say(string s, bool good) { status.Text = s ?? ""; status.Foreground = (Brush)res[good ? "Good" : "Bad"]; status.Visibility = string.IsNullOrEmpty(s) ? Visibility.Collapsed : Visibility.Visible; }

        protected CheckBox Row(string picture, string name, string about, string note, bool bad, bool on, bool can)
        {
            var row = new DockPanel { Opacity = can ? 1 : .7 };
            var thumb = new Border { Width = 34, Height = 46, CornerRadius = new CornerRadius(3), Background = Ui.Panel, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
            if (picture != null) try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelHeight = 92; b.StreamSource = new MemoryStream(File.ReadAllBytes(picture)); b.EndInit(); b.Freeze(); thumb.Background = Ui.Crop(b, 34 / 46.0); } catch (Exception) { }
            row.Children.Add(thumb);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (about.Length > 0) text.Children.Add(new TextBlock { Text = about, FontSize = 13, Foreground = Ui.Soft, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(note)) text.Children.Add(new TextBlock { Text = note, FontSize = 13, Foreground = bad ? Ui.Bad : Ui.Soft, TextWrapping = TextWrapping.Wrap });
            row.Children.Add(text);
            var box = new CheckBox { Content = row, IsChecked = on, IsEnabled = can, Margin = new Thickness(0, 0, 0, 10), HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(box, name);
            box.Click += (s, e) => Count();
            boxes.Add(box); list.Children.Add(box); return box;
        }
    }

    /// Makes a folder, or changes one: its name, and what lies in it.
    internal class FolderWindow : ShareWindow
    {
        private readonly List<Item> items; private readonly string old; private readonly TextBox name, author, version, url; private readonly Func<Func<string>, string> run; private bool pack; private readonly TextBlock hint; private readonly StackPanel more = new StackPanel(); private readonly Button turn, page, away, sub;
        internal string Inner;                    // a folder is wanted in this pack or folder
        internal Action<string> Made = f => { };   // where the new one is

        /// The owner does the work, as it has an item of its own open: it gives back what went wrong.
        public FolderWindow(Window owner, ResourceDictionary res, List<Item> all, string folder, bool pack, Func<Func<string>, string> run, string start = "") : base(owner, res, "", " ")
        {
            PackInfo was = folder != null ? PackInfo.Read(Folders.Full(folder)) : null; this.pack = pack || was != null || folder != null && Folders.IsPack(folder); old = folder; this.run = run; items = all.OrderBy(i => folder != null && ItemFolders.Under(i.Dir) == folder ? 0 : 1).ToList();
            head.Children.Add(new TextBlock { Text = "Name", Style = (Style)res["Label"], Margin = new Thickness(0, 14, 0, 4) });
            head.Children.Add(name = new TextBox { Text = folder == null ? start : this.pack ? Folders.PackTyped(folder) : folder, MaxLength = 100 }); AutomationProperties.SetName(name, "Name"); name.TextChanged += (s, e) => Count(); name.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter && go.IsEnabled) { e.Handled = true; Go(); } };
            var two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) }); more.Children.Add(two);
            TextBox Field(string label, string text, Panel to, int col) { var p = new StackPanel { Margin = new Thickness(col * 12, 10, 0, 0) }; p.Children.Add(new TextBlock { Text = label, Style = (Style)res["Label"], Margin = new Thickness(0, 0, 0, 4) }); var t = new TextBox { Text = text, MaxLength = to == two ? 100 : 500 }; AutomationProperties.SetName(t, label); t.TextChanged += (s, e) => Count(); p.Children.Add(t); Grid.SetColumn(p, col); to.Children.Add(p); return t; }
            author = Field("Made by", was?.Author ?? PackInfo.Me, two, 0); version = Field("Version", was?.Version ?? "1.0.0", two, 1); url = Field("Web page with updates (optional)", was?.Url ?? "", more, 0);
            page = new Button { Style = (Style)res["Link"], Content = "Open this page", HorizontalAlignment = HorizontalAlignment.Left }; page.Click += (s, e) => { if (PackInfo.Link(url.Text) is string l && l.Length > 0) try { System.Diagnostics.Process.Start(l); } catch (Exception x) { Say(x.Message, false); } }; more.Children.Add(page); head.Children.Add(more);
            head.Children.Add(hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0) });
            foreach (Item i in items) { string under = ItemFolders.Under(i.Dir); Row(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Format.Name + (under.Length > 0 && under != folder ? ", in " + under : ""), null, false, folder != null && under == folder, true); }
            if (items.Count == 0) list.Children.Add(new TextBlock { Text = "There are no items yet.", Style = (Style)res["Hint"] });
            turn = new Button { Style = (Style)res["Link"], Content = "Make this folder a pack", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) }; turn.Click += (s, e) => { this.pack = true; name.Text = Folders.PackTyped(old); Kind(); }; options.Children.Add(turn);
            sub = new Button { Style = (Style)res["Link"], Content = "Add a folder inside this pack", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) }; sub.Click += (s, e) => { Inner = old; Close(); }; options.Children.Add(sub);
            if (folder != null) { away = new Button { Style = (Style)res["Link"], Content = "", Foreground = Ui.Bad, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) }; away.Click += (s, e) => End(() => Folders.Remove(old) ? "Removed. Its items are still here." : "The items were taken out. The folder has other files in it, so it is still there."); options.Children.Add(away); }
            Loaded += (s, e) => { name.Focus(); name.CaretIndex = name.Text.Length; }; Kind();
        }
        private void Kind()
        {
            string what = pack ? "pack" : "folder"; ((TextBlock)head.Children[0]).Text = (old == null ? "New " : "Change ") + what; more.Visibility = pack ? Visibility.Visible : Visibility.Collapsed; turn.Visibility = old != null && !pack ? Visibility.Visible : Visibility.Collapsed; sub.Visibility = old != null ? Visibility.Visible : Visibility.Collapsed; sub.Content = "Add a folder inside this " + what;
            ((TextBlock)head.Children[1]).Text = pack ? "Tick the items that belong in it. A pack is a folder that you can share as a whole, and the Custom tab in the game can show it alone." : "Tick the items that belong in it. Folders only sort your list, the store stays the same.";
            hint.Text = pack ? "A name that starts with _ switches everything in it off." : "For a folder inside a folder, write both: Series/Volumes. A name that starts with _ switches everything in it off."; if (away != null) away.Content = "Remove this " + what + " and keep its items"; Count();
        }
        private void End(Func<string> act) { string wrong = run(act); if (wrong == null) Close(); else Say(wrong, false); }
        protected override void Count() { if (away == null && old != null || turn == null) return; go.Content = (old == null ? "Create " : "Save ") + (pack ? "pack" : "folder"); go.IsEnabled = (pack ? Folders.ForPack(old, name.Text) : Folders.Clean(name.Text)).Length > 0; page.Visibility = PackInfo.Link(url.Text)?.Length > 0 ? Visibility.Visible : Visibility.Collapsed; all.Content = boxes.Any(b => b.IsChecked != true) ? "Select all" : "Select none"; all.IsEnabled = boxes.Count > 0; Say(null, true); }
        protected override void Go()
        {
            string now = pack ? Folders.ForPack(old, name.Text) : Folders.Clean(name.Text);
            if (Folders.Wrong(now, old) is string wrong) { Say(wrong.Replace("folder with this name", pack ? "pack or folder with this name" : "folder with this name"), false); return; }
            if (pack && PackInfo.Link(url.Text) == null) { Say("This is not the address of a web page. It should look like https://example.com/my-pack.", false); return; }
            List<string> some = items.Where((x, n) => boxes[n].IsChecked == true).Select(i => i.Dir).ToList();
            var info = new PackInfo { Name = name.Text, Author = PackInfo.Clean(author.Text), Version = PackInfo.Clean(version.Text), Url = PackInfo.Link(url.Text) ?? "" };
            End(() => { if (pack) Folders.ArrangePack(old, info, some); else Folders.Arrange(old, now, some); if (old == null) Made(now); return "The " + (pack ? "pack" : "folder") + (old == null ? " \u201C" + Folds.Name(now) + "\u201D was made." : " was saved."); });
        }
    }

    /// Puts one item into another pack or folder.
    internal class MoveWindow : ShareWindow
    {
        private readonly List<string> to; private CheckBox now; private readonly Action<string> move;
        public MoveWindow(Window owner, ResourceDictionary res, Item item, Action<string> move) : base(owner, res, "Move \u201C" + item.Name + "\u201D", "Choose the pack or folder it should be in. The item stays the same for your shop and your saves.")
        {
            this.move = move; to = Folders.Places(); string at = ItemFolders.Under(item.Dir); if (at.Length == 0) at = Folds.Other;
            foreach (string f in to) { bool here = f.Equals(at, StringComparison.OrdinalIgnoreCase); CheckBox b = Row(null, Folds.Name(f), here ? "It is here now" : Folders.Kind(f), null, false, false, !here); ((DockPanel)b.Content).Children.RemoveAt(0); b.Margin = new Thickness(18 * Math.Max(0, Folds.Depth(f) - 1), 0, 0, 10); }
            all.Visibility = Visibility.Collapsed; go.Content = "Move it here"; Count();
        }
        protected override void Count() { CheckBox next = boxes.FirstOrDefault(b => b != now && b.IsChecked == true) ?? (now?.IsChecked == true ? now : null); foreach (CheckBox b in boxes) b.IsChecked = b == next; now = next; go.IsEnabled = now != null; }
        protected override void Go() { string f = to[boxes.IndexOf(now)]; Close(); move(f); }
    }

    internal class ExportWindow : ShareWindow
    {
        private readonly List<Export.Parcel> rows = new List<Export.Parcel>(); private readonly List<TextBlock> tells = new List<TextBlock>(); private bool editable; private readonly CheckBox next;
        internal Func<string, string> Where;      // tests replace it

        public ExportWindow(Window owner, ResourceDictionary res, List<Item> items, string now) : base(owner, res, "Export packs", "Puts packs into one zip file that you can upload or send. Others press Import and choose the file, or unzip it into the folder of their game.")
        {
            Where = name => { var d = new Microsoft.Win32.SaveFileDialog { Title = "Save the pack", Filter = "Zip file|*.zip", FileName = name, AddExtension = true, DefaultExt = ".zip" }; return d.ShowDialog(this) == true ? d.FileName : null; };
            foreach (Export.Parcel p in Export.Split(items))
                if (p.Folder != null)
                {
                    List<Item> good = p.Items.Where(i => i.Problem == null).ToList(); int bad = p.Items.Count - good.Count; bool on = p.Items.Any(i => i.Dir == now); if (good.Count > 0) p.Items = good;
                    CheckBox b = Row(Picture(p.Items[0]), p.Info.Name, " ", bad > 0 ? (bad == 1 ? "1 item needs" : bad + " items need") + " fixing first and " + (bad == 1 ? "is" : "are") + " left out" : null, true, on && good.Count > 0, good.Count > 0);
                    rows.Add(p); tells.Add((TextBlock)((StackPanel)((DockPanel)b.Content).Children[1]).Children[1]);
                }
                else
                {
                    list.Children.Add(new TextBlock { Text = "Single items", Style = (Style)res["Label"], Margin = new Thickness(0, 6, 0, 10) });
                    foreach (Item i in p.Items) { Row(Picture(i), i.Name, i.Problem != null ? "" : i.Format.Name, i.Problem != null ? "Needs fixing first" : null, true, i.Dir == now, i.Problem == null); rows.Add(new Export.Parcel { Info = p.Info, Items = { i } }); tells.Add(null); }
                }
            if (items.Count == 0) list.Children.Add(new TextBlock { Text = "There are no items yet. Make one first.", Style = (Style)res["Hint"] });
            next = new CheckBox { Content = "Increment version, for example from 1.0.0 to 1.1.0", Margin = new Thickness(0, 0, 0, 10) }; next.Click += (s, e) => Count(); options.Children.Add(next);
            var edit = new CheckBox { Content = "Include text that can still be edited, and uncropped pictures", Margin = new Thickness(0, 0, 0, 14) }; edit.Click += (s, e) => editable = edit.IsChecked == true; options.Children.Add(edit);
            Count();
        }
        private static string Picture(Item i) => Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header");
        private List<Export.Parcel> Picked => rows.Where((x, n) => boxes[n].IsChecked == true).ToList();
        protected override void Count()
        {
            if (next == null) return; List<Export.Parcel> p = Picked; int packs = p.Count(x => x.Folder != null);
            for (int n = 0; n < rows.Count; n++) if (tells[n] != null) tells[n].Text = Export.Tell(rows[n], next.IsChecked == true && boxes[n].IsChecked == true);
            go.Content = "Export " + Export.Words(packs, p.Count - packs); go.IsEnabled = p.Count > 0; next.IsEnabled = packs > 0; all.Content = boxes.Any(b => b.IsEnabled && b.IsChecked != true) ? "Select all" : "Select none"; all.IsEnabled = boxes.Any(b => b.IsEnabled); Say(null, true);
        }
        protected override void Go()
        {
            List<Export.Parcel> p = Picked; List<Item> some = p.SelectMany(x => x.Items).ToList(); string to = Where(Export.FileName(some)); if (to == null) return;
            try
            {
                bool raise = next.IsChecked == true && next.IsEnabled; Export.Write(some, to, editable, raise);
                if (raise) foreach (Export.Parcel x in p) if (x.Folder != null) x.Info.Version = PackInfo.Next(x.Info.Version);
                next.IsChecked = false; Count(); Say("Saved as " + Path.GetFileName(to) + " (" + Math.Max(.1, new FileInfo(to).Length / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB).", true);
            }
            catch (Exception e) { Say("The packs could not be exported. " + e.Message, false); }
        }
    }

    internal class ImportWindow : ShareWindow
    {
        public List<string> Added = new List<string>();
        private Import found; private Known known = Known.Skip; private readonly StackPanel same = new StackPanel { Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };

        public ImportWindow(Window owner, ResourceDictionary res) : base(owner, res, "Import packs", "Choose a zip file with packs or items, or a folder. A folder is searched with everything in it. Items made with other programs are read as well as possible.")
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            var file = new Button { Content = "Choose a zip file" }; file.Click += (s, e) => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a zip file with items", Filter = "Zip file|*.zip" }; if (d.ShowDialog(this) == true) Read(d.FileName); };
            var folder = new Button { Content = "Choose a folder", Margin = new Thickness(8, 0, 0, 0) }; folder.Click += (s, e) => { string d = FolderDialog.Show(new WindowInteropHelper(this).Handle, "Choose a folder with items"); if (d != null) Read(d); };
            row.Children.Add(file); row.Children.Add(folder); head.Children.Add(row);
            same.Children.Add(new TextBlock { Text = "Items you already have", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            foreach (var o in new[] { (Known.Skip, "Leave mine as they are"), (Known.Replace, "Replace mine. The old ones go to the Recycle Bin"), (Known.Both, "Keep both. The new ones get their own ID") })
            {
                var r = new RadioButton { Content = o.Item2, Tag = o.Item1, IsChecked = o.Item1 == known, GroupName = "known", Margin = new Thickness(0, 0, 0, 4) }; r.Checked += (s, e) => { known = (Known)r.Tag; Count(); }; same.Children.Add(r);
            }
            options.Children.Add(same); AllowDrop = true;
            Drop += (s, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) Read(f[0]); };
            Closed += (s, e) => found?.Dispose(); Count();
        }

        internal void Read(string path)
        {
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                Import next = Import.Read(path); found?.Dispose(); found = next; boxes.Clear(); list.Children.Clear();
                foreach (Import.Group g in found.Groups) Row(g.Picture, g.Name, g.About, g.Note, !g.Items.Any(f => f.Can), g.Take && g.Can, g.Can);
                same.Visibility = found.Items.Any(f => f.Can && f.Have != null && !f.Same) ? Visibility.Visible : Visibility.Collapsed;
                Count();
                if (found.Items.Count == 0) Say("There are no items in \u201C" + found.Name + "\u201D.", false); else if (found.Cut) Say("This folder is very large, so only a part of it was searched. Choose a folder closer to the items.", false); else if (found.Links != null) Say(found.Links, true);
            }
            catch (Exception e) { Say(e.Message, false); }
            finally { System.Windows.Input.Mouse.OverrideCursor = null; }
        }
        private int Mark() { if (found == null) return 0; for (int i = 0; i < boxes.Count; i++) found.Groups[i].Set(boxes[i].IsChecked == true); return found.Items.Count(f => f.Take && f.Can && !(f.Have != null && known == Known.Skip)); }
        protected override void Count() { int n = Mark(); go.Content = n == 1 ? "Add 1 item" : "Add " + n + " items"; go.IsEnabled = n > 0; all.Visibility = boxes.Any(b => b.IsEnabled) ? Visibility.Visible : Visibility.Hidden; all.Content = boxes.Any(b => b.IsEnabled && b.IsChecked != true) ? "Select all" : "Select none"; Say(null, true); }
        protected override void Go()
        {
            if (Mark() == 0) return;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                List<string> now = found.Add(known, out List<string> wrong); Added.AddRange(now);
                boxes.Clear(); list.Children.Clear(); found.Dispose(); found = null; same.Visibility = Visibility.Collapsed; Count();
                Say((now.Count == 1 ? "1 item was added." : now.Count + " items were added.") + (wrong.Count > 0 ? " Not added: " + string.Join(" ", wrong) : ""), wrong.Count == 0);
            }
            catch (Exception e) { Say("The items could not be added. " + e.Message, false); }
            finally { System.Windows.Input.Mouse.OverrideCursor = null; }
        }
    }

    /// Picture files that are larger than the game can show, made smaller, and their originals brought back.
    internal class SlimWindow : ShareWindow
    {
        public bool Changed; private List<Slim> items; private bool working, stop; private readonly Button back, forget;
        internal Func<string, bool> Sure;         // tests replace it

        public SlimWindow(Window owner, ResourceDictionary res) : base(owner, res, Slim.Title, Slim.About)
        {
            Sure = q => MessageBox.Show(this, q, "Custom Item Maker", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(back = new Button { Style = (Style)res["Link"], Content = "Bring back the originals" }); back.Click += (s, e) => Bring();
            row.Children.Add(forget = new Button { Style = (Style)res["Link"], Content = "Delete the kept originals", Margin = new Thickness(12, 0, 0, 0) }); forget.Click += (s, e) => Forget();
            options.Children.Add(row); Closing += (s, e) => { if (working) { stop = true; e.Cancel = true; } };
            Look();
        }
        private List<Slim> Picked => items.Where((x, n) => boxes[n].IsChecked == true).ToList();
        private void Look()
        {
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                items = Slim.Find(); boxes.Clear(); list.Children.Clear();
                foreach (Slim i in items) { string under = ItemFolders.Under(i.Dir); Row(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Item.Name, i.Item.Format.Name + (under.Length > 0 ? ", in " + under : ""), i.Note, false, i.Pictures.Count > 0, true); }
                if (items.Count == 0) list.Children.Add(new TextBlock { Text = "None of your items has a picture that is too large.", Style = (Style)res["Hint"] });
            }
            finally { System.Windows.Input.Mouse.OverrideCursor = null; }
            Count();
        }
        protected override void Count()
        {
            List<Slim> p = Picked; int n = p.Sum(s => s.Pictures.Count); go.Content = n == 1 ? "Shrink 1 picture" : "Shrink " + n + " pictures"; go.IsEnabled = n > 0 && !working;
            back.IsEnabled = forget.IsEnabled = p.Any(s => s.Originals > 0) && !working; back.Visibility = forget.Visibility = items.Any(s => s.Originals > 0) ? Visibility.Visible : Visibility.Collapsed;
            all.Content = boxes.Any(b => b.IsChecked != true) ? "Select all" : "Select none"; all.IsEnabled = boxes.Count > 0 && !working; list.IsEnabled = !working; if (!working) Say(null, true);
        }
        protected override void Go()
        {
            var job = new Slim.Job(); IEnumerator<string> steps = Slim.Run(Picked, job).GetEnumerator(); working = true; stop = false; Count();
            void Next()
            {
                if (!stop && steps.MoveNext()) { Say(steps.Current, true); Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Render, new Action(() => { })); Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(Next)); return; }
                steps.Dispose(); working = false; Changed |= job.Done > 0; Look(); Say(job.Text, job.Failed == 0); if (stop) Close();
            }
            Next();
        }
        private void Bring()
        {
            int n = 0, left = 0; string wrong = null;
            foreach (Slim s in Picked.Where(s => s.Originals > 0)) try { n += s.Restore(out int l); left += l; } catch (Exception e) { wrong = e.Message; }
            Changed |= n > 0; Look(); Say(wrong ?? (n == 1 ? "1 original is back." : n + " originals are back.") + (left > 0 ? " " + left + " stayed kept, because their pictures were changed since." : ""), wrong == null);
        }
        private void Forget()
        {
            List<Slim> p = Picked.Where(s => s.Originals > 0).ToList(); if (!Sure("Move the kept originals of " + (p.Count == 1 ? "this item" : "these " + p.Count + " items") + " to the Recycle Bin? The smaller pictures stay.")) return;
            string wrong = null; foreach (Slim s in p) try { s.Forget(); } catch (Exception e) { wrong = e.Message; }
            Look(); Say(wrong ?? "The kept originals are in the Recycle Bin.", wrong == null);
        }
    }
}
