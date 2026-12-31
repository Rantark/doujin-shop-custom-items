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

        private readonly List<KeyValuePair<CheckBox, Func<int, bool>>> folders = new List<KeyValuePair<CheckBox, Func<int, bool>>>();
        /// A line for a folder, which ticks everything in it. `inside` says which of the rows those are.
        protected void Folder(string name, string about, int depth, Func<int, bool> inside)
        {
            var text = new StackPanel { Orientation = Orientation.Horizontal }; text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Foreground = Ui.Berry }); text.Children.Add(new TextBlock { Text = about, FontSize = 13, Foreground = Ui.Soft, Margin = new Thickness(8, 1, 0, 0) });
            var box = new CheckBox { Content = text, Margin = new Thickness(18 * depth, 4, 0, 10) }; AutomationProperties.SetName(box, "All of the folder " + name);
            box.Click += (s, e) => { List<CheckBox> of = boxes.Where((b, n) => b.IsEnabled && inside(n)).ToList(); bool on = of.Any(b => b.IsChecked != true); foreach (CheckBox b in of) b.IsChecked = on; Count(); };
            folders.Add(new KeyValuePair<CheckBox, Func<int, bool>>(box, inside)); list.Children.Add(box);
        }
        /// Ticked when all of a folder is, half when a part of it is.
        protected void ShowFolders()
        {
            foreach (var f in folders) { List<CheckBox> of = boxes.Where((b, n) => b.IsEnabled && f.Value(n)).ToList(); int on = of.Count(b => b.IsChecked == true); f.Key.IsEnabled = of.Count > 0; f.Key.IsChecked = on == 0 ? false : on == of.Count ? true : (bool?)null; }
        }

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
        private readonly List<Item> items; private readonly string old; private readonly TextBox name; private readonly Func<Func<string>, string> run;

        /// The owner does the work, as it has an item of its own open: it gives back what went wrong.
        public FolderWindow(Window owner, ResourceDictionary res, List<Item> all, string folder, Func<Func<string>, string> run) : base(owner, res, folder == null ? "New folder" : "Change folder", "Tick the items that belong in it. Folders only sort your list, the store stays the same.")
        {
            old = folder; this.run = run; items = all.OrderBy(i => folder != null && ItemFolders.Under(i.Dir) == folder ? 0 : 1).ToList();
            head.Children.Add(new TextBlock { Text = "Name", Style = (Style)res["Label"], Margin = new Thickness(0, 14, 0, 4) });
            head.Children.Add(name = new TextBox { Text = folder ?? "", MaxLength = 100 }); AutomationProperties.SetName(name, "Name"); name.TextChanged += (s, e) => Count(); name.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter && go.IsEnabled) { e.Handled = true; Go(); } };
            head.Children.Add(new TextBlock { Text = "For a folder inside a folder, write both: Series/Volumes. A name that starts with _ switches everything in it off.", TextWrapping = TextWrapping.Wrap, Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0) });
            foreach (Item i in items) { string under = ItemFolders.Under(i.Dir); Row(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Format.Name + (under.Length > 0 && under != folder ? ", in " + under : ""), null, false, folder != null && under == folder, true); }
            if (items.Count == 0) list.Children.Add(new TextBlock { Text = "There are no items yet.", Style = (Style)res["Hint"] });
            if (folder != null) { var away = new Button { Style = (Style)res["Link"], Content = "Remove this folder and keep its items", Foreground = Ui.Bad, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) }; away.Click += (s, e) => End(() => Folders.Remove(old) ? "The folder was removed. Its items are still here." : "The items were taken out. The folder has other files in it, so it is still there."); options.Children.Add(away); }
            Loaded += (s, e) => { name.Focus(); name.CaretIndex = name.Text.Length; }; Count();
        }
        private void End(Func<string> act) { string wrong = run(act); if (wrong == null) Close(); else Say(wrong, false); }
        protected override void Count() { go.Content = old == null ? "Create folder" : "Save folder"; go.IsEnabled = Folders.Clean(name.Text).Length > 0; all.Content = boxes.Any(b => b.IsChecked != true) ? "Select all" : "Select none"; all.IsEnabled = boxes.Count > 0; Say(null, true); }
        protected override void Go()
        {
            if (Folders.Wrong(name.Text, old) is string wrong) { Say(wrong, false); return; }
            string now = Folders.Clean(name.Text); List<string> some = items.Where((x, n) => boxes[n].IsChecked == true).Select(i => i.Dir).ToList();
            End(() => { Folders.Arrange(old, now, some); return old == null ? "The folder \u201C" + Folds.Name(now) + "\u201D was made." : "The folder was saved."; });
        }
    }

    internal class ExportWindow : ShareWindow
    {
        private readonly List<Item> items; private bool editable; private readonly TextBox name, author, version; private bool named, signed, numbered, filling;
        internal Func<string, string> Where;      // tests replace it

        public ExportWindow(Window owner, ResourceDictionary res, List<Item> items, string now) : base(owner, res, "Export items", "Packs items or whole folders into one zip file that you can upload or send. Others press Import and choose the file, or unzip it into the folder of their game.")
        {
            List<KeyValuePair<string, List<Item>>> groups = Folds.Of(items); this.items = items = groups.SelectMany(g => g.Value).ToList();
            Where = name => { var d = new Microsoft.Win32.SaveFileDialog { Title = "Save the pack", Filter = "Zip file|*.zip", FileName = name, AddExtension = true, DefaultExt = ".zip" }; return d.ShowDialog(this) == true ? d.FileName : null; };
            foreach (var g in groups)
            {
              int depth = Folds.Depth(g.Key), inside = g.Key.Length == 0 ? 0 : items.Count(i => Folds.In(i, g.Key));
              if (inside > 0) { List<Item> sorted = items; Folder(Folds.Name(g.Key), inside == 1 ? "1 item" : inside + " items", depth - 1, n => Folds.In(sorted[n], g.Key)); }
              foreach (Item i in g.Value)
                Row(Item.Find(i.Dir, "cover") ?? Item.Find(i.Dir, "pack") ?? Item.Find(i.Dir, "header"), i.Name, i.Problem != null ? "" : i.Format.Name, i.Problem != null ? "Needs fixing first" : null, true, i.Dir == now, i.Problem == null).Margin = new Thickness(18 * depth, 0, 0, 10);
            }
            if (items.Count == 0) list.Children.Add(new TextBlock { Text = "There are no items yet. Make one first.", Style = (Style)res["Hint"] });
            var edit = new CheckBox { Content = "Include text that can still be edited, and uncropped pictures", Margin = new Thickness(0, 0, 0, 14) }; edit.Click += (s, e) => editable = edit.IsChecked == true; options.Children.Add(edit);
            var about = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            TextBox Field(string label, int col, double wide, Action typed)
            {
                about.ColumnDefinitions.Add(new ColumnDefinition { Width = wide > 0 ? new GridLength(wide) : new GridLength(1, GridUnitType.Star) });
                var p = new StackPanel { Margin = new Thickness(col > 0 ? 12 : 0, 0, 0, 0) }; p.Children.Add(new TextBlock { Text = label, Style = (Style)res["Label"] }); var t = new TextBox { MaxLength = 100 }; AutomationProperties.SetName(t, label); p.Children.Add(t);
                t.TextChanged += (s, e) => { if (filling) return; typed(); Count(); }; Grid.SetColumn(p, col); about.Children.Add(p); return t;
            }
            name = Field("Name of the pack", 0, 0, () => named = true); author = Field("Made by", 1, 0, () => signed = true); version = Field("Version", 2, 92, () => numbered = true); options.Children.Insert(0, about);
            Count();
        }
        private PackInfo Pack => new PackInfo { Name = PackInfo.Clean(name.Text), Author = PackInfo.Clean(author.Text), Version = PackInfo.Clean(version.Text) };
        /// What nobody typed yet follows what is ticked.
        private void Suggest() { PackInfo p = PackInfo.For(Picked); filling = true; if (!named) name.Text = p.Name; if (!signed) author.Text = p.Author; if (!numbered) version.Text = p.Version; filling = false; }
        private List<Item> Picked => items.Where((x, n) => boxes[n].IsChecked == true).ToList();
        protected override void Count() { if (version == null) return; int n = Picked.Count; Suggest(); ShowFolders(); go.Content = n == 1 ? "Export 1 item" : "Export " + n + " items"; go.IsEnabled = n > 0 && Pack.Name.Length > 0; all.Content = boxes.Any(b => b.IsEnabled && b.IsChecked != true) ? "Select all" : "Select none"; all.IsEnabled = boxes.Any(b => b.IsEnabled); Say(null, true); }
        protected override void Go()
        {
            List<Item> some = Picked; PackInfo pack = Pack; string to = Where(Export.FileName(pack)); if (to == null) return;
            try { Export.Write(some, to, editable, pack); pack.Keep(some); Say("Saved as " + Path.GetFileName(to) + " (" + Math.Max(.1, new FileInfo(to).Length / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB).", true); }
            catch (Exception e) { Say("The items could not be exported. " + e.Message, false); }
        }
    }

    internal class ImportWindow : ShareWindow
    {
        public List<string> Added = new List<string>();
        private Import found; private Known known = Known.Skip; private readonly StackPanel same = new StackPanel { Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };

        public ImportWindow(Window owner, ResourceDictionary res) : base(owner, res, "Import items", "Choose a zip file with items, or a folder. A folder is searched with everything in it. Items made with other programs are read as well as possible.")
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
                foreach (Import.Found f in found.Items) Row(f.Picture, f.Title, f.Type + (f.Under.Length > 0 ? (f.Type.Length > 0 ? ", in " : "In ") + f.Under : ""), f.Problem ?? (f.Same ? "You already have this one." : f.Have != null ? "You have another version of it. " + f.Note : f.Note), !f.Can, f.Take && f.Can, f.Can && !f.Same);
                same.Visibility = found.Items.Any(f => f.Can && f.Have != null && !f.Same) ? Visibility.Visible : Visibility.Collapsed;
                Count();
                if (found.Items.Count == 0) Say("There are no items in \u201C" + found.Name + "\u201D.", false); else if (found.Cut) Say("This folder is very large, so only a part of it was searched. Choose a folder closer to the items.", false); else if (found.About != null) Say(found.About, true);
            }
            catch (Exception e) { Say(e.Message, false); }
            finally { System.Windows.Input.Mouse.OverrideCursor = null; }
        }
        private int Mark() { if (found == null) return 0; for (int i = 0; i < boxes.Count; i++) found.Items[i].Take = boxes[i].IsChecked == true; return found.Items.Count(f => f.Take && f.Can && !(f.Have != null && known == Known.Skip)); }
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
