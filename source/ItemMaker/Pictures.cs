using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ItemMaker
{
    /// Describe a picture, let ComfyUI draw a few, choose. Also takes the background out of a picture that is there already.
    internal class PictureWindow : Window
    {
        public string[] Chosen { get; private set; }
        public int At { get; private set; }            // for which of the uses

        private static string lastText = "";
        private readonly ResourceDictionary res;
        private readonly PictureWork work;
        private readonly List<PictureUse> uses;
        private readonly Pic cutting;                  // the picture whose background goes, null when drawing
        private readonly bool many;
        private readonly StackPanel form = new StackPanel { Margin = new Thickness(24, 20, 24, 20) }, foot = new StackPanel { Margin = new Thickness(24, 12, 24, 20) }, side = new StackPanel();
        private readonly WrapPanel wall = new WrapPanel { Margin = new Thickness(20, 20, 8, 8) };
        private readonly TextBlock wallEmpty, status;
        private readonly Button go, use;
        private readonly System.Windows.Threading.DispatcherTimer timer;
        private readonly HashSet<string> picked = new HashSet<string>();
        private TextBlock sizes; private Button clean;
        private int seen = -1, shown;
        private int before;                   // pictures of an earlier time, shown but not chosen
        private bool started, more, clear;
        private string text = lastText;
        private object state;
        private ComfyStyle editing, original; private string styleError;   // the style that is being written, and the one it changes

        private Comfy C => work.Comfy;
        private PictureUse Use => uses[At];
        private ComfyModel Model => C == null ? null : C.Models.FirstOrDefault(m => m.File == work.Set.Model) ?? C.Models.FirstOrDefault();

        public PictureWindow(Window owner, ResourceDictionary res, PictureWork work, List<PictureUse> uses, Pic cutting, bool many, int at = 0)
        {
            this.res = res; this.work = work; this.uses = uses; this.cutting = cutting; this.many = many; At = at;
            Owner = owner; Title = "Custom Item Maker"; Icon = owner.Icon; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 940; Height = Math.Min(720, SystemParameters.WorkArea.Height); MinWidth = 760; MinHeight = 480;
            Background = Ui.Brush("#FCF3F5"); Foreground = Ui.Brush("#2A1830"); FontFamily = new FontFamily("Segoe UI, Yu Gothic UI"); FontSize = 14; UseLayoutRounding = true;
            Resources.MergedDictionaries.Add(res);
            clear = Use.Cut;
            before = work.For(Use).Length; shown = cutting != null ? before : 0;

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new DockPanel();
            status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            go = new Button { Style = (Style)res["Primary"], Padding = new Thickness(14, 11, 14, 11), FontSize = 15 };
            go.Click += (s, e) => { if (work.Busy) work.Stop(); else Go(); };
            foot.Children.Add(status); foot.Children.Add(go);
            DockPanel.SetDock(foot, Dock.Bottom); left.Children.Add(foot);
            left.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = form });
            g.Children.Add(left);

            var right = new DockPanel { Background = Brushes.White };
            use = new Button { Style = (Style)res["Primary"], IsEnabled = false, Margin = new Thickness(8, 0, 0, 0) };
            use.Click += (s, e) => { lock (work.Done) Chosen = work.Done.Where(picked.Contains).ToArray(); DialogResult = true; };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(20, 12, 20, 20) };
            row.Children.Add(new Button { Content = "Close", IsCancel = true }); row.Children.Add(use);
            clean = new Button { Content = "Delete all", Style = (Style)res["Link"], HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 8) }; clean.Click += (s, e) => Delete(work.For(Use));
            var low = new Grid(); low.Children.Add(clean); low.Children.Add(row); DockPanel.SetDock(low, Dock.Bottom); right.Children.Add(low);
            wallEmpty = new TextBlock { Style = (Style)res["Hint"], TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 280 };
            var inside = new Grid(); inside.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = wall }); inside.Children.Add(wallEmpty);
            right.Children.Add(inside);
            Grid.SetColumn(right, 1); g.Children.Add(right);
            Content = g;

            AllowDrop = cutting == null;
            DragOver += (s, e) => { e.Effects = Droppable && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) => { if (Droppable && e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) AddPose(f[0]); };

            if (Use.OwnText) text = Use.Look;
            timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += (s, e) => Look();
            timer.Start();
            Closed += (s, e) => { timer.Stop(); if (!Use.OwnText) lastText = text; else Use.Look = text; work.Set.Save(); if (work.Busy && !work.Fetching) work.Stop(); };
            if (!work.Busy && Use.Of == null) work.ReadSaved();
            if (work.Comfy == null || !work.Busy) work.Connect();
            Look();
        }

        private void Go()
        {
            if (C == null) { work.Connect(); return; }
            if (cutting != null) { work.Cut(Use, cutting.Bytes); return; }
            if (Use.Words != null && C.PoseFile(Model) == null) { Status("This model cannot paint text yet. See what is missing on the left.", true); return; }
            if (text.Trim().Length == 0) { Status(Use.Words != null ? "Choose a look first, or describe one." : "Describe the picture first.", true); (form.Children.OfType<TextBox>().FirstOrDefault())?.Focus(); return; }
            if (editing != null) { Status("Save the style first, or cancel it.", true); return; }
            if (saving != null) { Status("Save the " + savingIn.Word + " first, or cancel it.", true); return; }
            work.Set.Save(); if (!Use.OwnText) lastText = text; else Use.Look = text;
            work.Draw(Model, Use, text, clear && C.CanCut);
        }

        private void Status(string s, bool bad = false) { status.Text = s ?? ""; status.Foreground = bad ? Ui.Bad : Ui.Soft; status.Visibility = string.IsNullOrEmpty(s) ? Visibility.Collapsed : Visibility.Visible; }

        private void Look()
        {
            if (seen == work.Version) return;
            seen = work.Version;
            bool busy = work.Busy;
            // the form is made again only when it would be another one, so that nobody loses the cursor
            object now = (C, busy && C == null, C?.Models.Count, C?.CanCut, work.Fetching, work.Set.Model);
            if (!Equals(now, state)) { state = now; Form(); }
            if (!busy && C != null && cutting != null && C.CanCut && !started) { started = true; work.Cut(Use, cutting.Bytes); return; }
            Status(busy ? work.Status + "\u2026" : work.Error, !busy);
            if (work.Error != null && C == null) Status(null);
            bool can = C != null && (cutting != null ? C.CanCut : C.Models.Count > 0);
            go.Visibility = can && C != null || busy && C != null ? Visibility.Visible : Visibility.Collapsed;
            go.Content = busy ? "Stop" : cutting != null ? "Try again" : work.Set.Count == 1 ? "Make a picture" : "Make " + work.Set.Count + " pictures";
            go.Style = (Style)(busy ? res[typeof(Button)] : res["Primary"]);
            form.IsEnabled = !busy;
            Wall();
        }

        private void Wall()
        {
            string[] all = work.For(Use);
            for (; shown < all.Length; shown++)
            {
                string file = all[shown];
                Pic p;
                try { p = Pic.Load(file); } catch (Exception) { continue; }
                double k = Math.Min(220.0 / p.Image.PixelWidth, 260.0 / p.Image.PixelHeight), w = p.Image.PixelWidth * k, h = p.Image.PixelHeight * k;
                var pic = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(4), Background = Checks, Child = new Border { CornerRadius = new CornerRadius(4), Background = new ImageBrush(p.Image) } };
                var see = new Button { Style = (Style)res["Tiny"], Content = Ui.Icon("M9,9 L13,13 M5.5,0.5 A5,5 0 1 1 5.49,0.5 Z", Ui.Brush("#2A1830"), 1.8), ToolTip = "See it large", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6), Background = Brushes.White };
                AutomationProperties.SetName(see, "See picture " + (shown + 1) + " large");
                see.Click += (s, e) => { e.Handled = true; Enlarge(file); };
                see.MouseDoubleClick += (s, e) => e.Handled = true;
                var both = new Grid { MinHeight = Use.Words != null ? h + 40 : 0, MinWidth = Use.Words != null ? 76 : 0 }; if (Use.Words != null) pic.VerticalAlignment = VerticalAlignment.Top; both.Children.Add(pic); both.Children.Add(see); both.Children.Add(Bin(file));
                var b = new ToggleButton { Style = (Style)res["Pick"], Content = both, Tag = file };
                AutomationProperties.SetName(b, "Picture " + (shown + 1));
                b.Click += (s, e) => Pick(b);
                b.MouseDoubleClick += (s, e) => { if (many) return; b.IsChecked = true; Pick(b); use.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
                wall.Children.Insert(0, b);
                if (shown >= before && (cutting != null || !many && picked.Count == 0)) { b.IsChecked = true; Pick(b); }
            }
            clean.Visibility = wall.Children.Count > 1 && cutting == null ? Visibility.Visible : Visibility.Collapsed; clean.IsEnabled = !work.Busy;
            wallEmpty.Visibility = wall.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            wallEmpty.Text = cutting != null ? "The picture without its background appears here." : "Your pictures appear here." + (many ? " Pick as many as you like." : " Pick the one you like best.");
            use.Content = picked.Count > 1 ? "Use " + picked.Count + " pictures" : "Use this picture";
            use.IsEnabled = picked.Count > 0;
        }

        internal static Func<Window, string, bool> Sure = (w, s) => MessageBox.Show(w, s, "Delete from this computer?", MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK;
        private Button Bin(string file)
        {
            var b = new Button { Style = (Style)res["Tiny"], Content = Ui.Icon("M0,2 H11 M4,2 V0 H7 V2 M1.5,2 L2.3,12 H8.7 L9.5,2 M4.2,5 V9 M6.8,5 V9", Ui.Bad, 1.5), ToolTip = "Delete it from this computer", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6), Background = Brushes.White };
            AutomationProperties.SetName(b, "Delete this picture"); b.MouseDoubleClick += (s, e) => e.Handled = true;
            b.Click += (s, e) => { e.Handled = true; Delete(new[] { file }); };
            return b;
        }
        private void Delete(string[] files)
        {
            if (files.Length == 0 || work.Busy || !Sure(this, (files.Length == 1 ? "This picture is" : "All " + files.Length + " pictures made for this are") + " deleted for good. Items that already use " + (files.Length == 1 ? "it" : "one") + " keep their own copy.")) return;
            try { work.Delete(files); } catch (Exception ex) { Status("It could not be deleted: " + ex.Message, true); }
            string[] left = work.For(Use);
            foreach (ToggleButton t in wall.Children.OfType<ToggleButton>().ToList()) if (!left.Contains((string)t.Tag)) { wall.Children.Remove(t); picked.Remove((string)t.Tag); }
            before = Math.Min(before, left.Length); shown = left.Length; Wall();
        }
        private void Sized()
        {
            if (sizes == null || C == null || Model == null) return;
            Use.Final(Model, out int w, out int h); sizes.Text = Use.SizeText(w, h);
        }

        private void Enlarge(string file)
        {
            var all = wall.Children.OfType<ToggleButton>().ToList(); var shots = all.Select((t, i) => new ZoomWindow.Shot("Picture " + (i + 1) + " of " + all.Count, (string)t.Tag)).ToList();
            var z = new ZoomWindow(this, res, shots, all.FindIndex(t => (string)t.Tag == file), many ? "Pick this picture" : "Use this picture");
            if (z.ShowDialog() != true) return;
            ToggleButton b = all[z.At]; b.IsChecked = true; Pick(b);
            if (!many) use.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        private void Pick(ToggleButton b)
        {
            if (!many) foreach (ToggleButton o in wall.Children) if (o != b) { o.IsChecked = false; picked.Remove((string)o.Tag); }
            if (b.IsChecked == true) picked.Add((string)b.Tag); else picked.Remove((string)b.Tag);
            use.Content = picked.Count > 1 ? "Use " + picked.Count + " pictures" : "Use this picture";
            use.IsEnabled = picked.Count > 0;
        }

        /// The usual squares behind a see-through picture.
        internal static readonly Brush Checks = new DrawingBrush(new GeometryDrawing(Ui.Brush("#E9DCE1"), null, Geometry.Parse("M0,0 H8 V8 H0 Z M8,8 H16 V16 H8 Z"))) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 16, 16), ViewboxUnits = BrushMappingMode.Absolute };

        // ---- the left side

        private TextBlock Say(string s, string style = "Hint", double top = 0, double bottom = 0) { var t = new TextBlock { Text = s, Style = (Style)res[style], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, bottom) }; form.Children.Add(t); return t; }
        private Button Press(Panel to, string s, string style, Action act) { var b = new Button { Content = s, Margin = new Thickness(0, 0, 8, 0) }; if (style != null) b.Style = (Style)res[style]; b.Click += (x, e) => act(); to.Children.Add(b); return b; }
        private WrapPanel Row(double top) { var p = new WrapPanel { Margin = new Thickness(0, top, 0, 0) }; form.Children.Add(p); return p; }
        private TextBox Write(string name, string value, Action<string> set, string style = null, double height = 0, string hint = null)
        {
            var t = new TextBox { Text = value, Tag = hint }; if (style != null) t.Style = (Style)res[style]; if (height > 0) t.Height = height;
            AutomationProperties.SetName(t, name); t.TextChanged += (s, e) => set(t.Text); return t;
        }
        private static void Web(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { } }

        private TextBlock advice, follow;
        private void Followed() { if (follow == null) return; follow.Text = Comfy.Following(Model, Use.Of != null ? new[] { Use.Of } : work.People.Chosen.ToArray()) ?? ""; follow.Visibility = follow.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
        internal static Func<string, bool> Put = s => { try { Clipboard.SetDataObject(s, true); return true; } catch (System.Runtime.InteropServices.ExternalException) { return false; } };   // another program can hold it for a moment

        private void Form()
        {
            form.Children.Clear(); advice = follow = null;
            form.Children.Add(new TextBlock { Text = cutting != null ? "Remove the background" : Use.Words != null ? "Paint this text" : Use.Of != null ? "Make a " + (Use.IsSheet ? "sheet" : "picture") + " of " + Use.Of.Name : many ? "Make pictures" : "Make a picture", TextWrapping = TextWrapping.Wrap, FontSize = 24, FontWeight = FontWeights.SemiBold });
            if (C == null) { if (!work.Busy) Lost(); return; }
            if (cutting != null)
            {
                var pic = new Border { Background = Ui.Crop(cutting.Image, (double)cutting.Image.PixelWidth / cutting.Image.PixelHeight), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
                double k = Math.Min(300.0 / cutting.Image.PixelWidth, 320.0 / cutting.Image.PixelHeight); pic.Width = cutting.Image.PixelWidth * k; pic.Height = cutting.Image.PixelHeight * k;
                form.Children.Add(pic);
                if (!C.CanCut) Cutter();
                return;
            }
            if (C.Models.Count == 0) { NoModel(); return; }

            Say(C.Local ? "Drawn by ComfyUI on your computer." : "Drawn by ComfyUI at " + C.Url + ".", "Hint", 4);
            if (uses.Count > 1)
            {
                TextBlock tip = null; WrapPanel r = Row(16);
                for (int i = 0; i < uses.Count; i++)
                {
                    int n = i;
                    var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "use", Content = uses[n].SideName, IsChecked = At == n };
                    c.Checked += (s, e) => { At = n; clear = Use.Cut; wall.Children.Clear(); picked.Clear(); shown = 0; before = work.For(Use).Length; Wall(); Sized(); if (tip != null) { tip.Text = Use.Tip; tip.Visibility = Use.Tip.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }; r.Children.Add(c);
                }
            }
            if (Use.Words != null) LookPart();
            else
            {
            if (Use.Of != null && !Use.OfPlace && !Use.IsSheet)
            {
                WrapPanel r = Row(16);
                foreach (bool b in new[] { false, true }) { bool full = b; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "frame", Content = full ? "Full body" : "Portrait", IsChecked = Use.Full == full }; c.Click += (s, e) => { Use.Look = text; Use.Frame(full); text = Use.Look; Form(); }; r.Children.Add(c); }
            }
            Say("What should it show?", "Label", uses.Count > 1 || Use.Of != null && !Use.OfPlace && !Use.IsSheet ? 6 : 16, 5);
            form.Children.Add(Write("What should it show?", text, v => text = v, "Area", 96, "For example: 1girl, witch, red cloak, holding a lantern, night forest, smile"));
            sizes = Say("", "Hint", 6); Sized();
            advice = Say(Comfy.Advice(Model, many), "Hint", 6);
            WrapPanel whole = Row(2); Press(whole, "Copy the whole description", "Link", () => { bool ok = Put(work.Prompt(Use, text, clear && C.CanCut)); ((Button)whole.Children[0]).Content = ok ? "Copied" : "Could not copy, try again"; }); ((Button)whole.Children[0]).Margin = new Thickness(-8, 0, 0, 0);
            ((Button)whole.Children[0]).ToolTip = "Your words with everything that is added: characters, scene and style"; ((Button)whole.Children[0]).MouseLeave += (s, e) => ((Button)whole.Children[0]).Content = "Copy the whole description";

            if (Use.Of != null) { if (Use.Of.Looks.Length > 0) Say("Added for you: " + Use.Of.Looks, "Hint", 8); if (!Use.OfPlace) { Wearing(Use.Of); follow = Say(Comfy.Following(Model, new[] { Use.Of }) ?? "", "Hint", 6); Followed(); } }
            else if (Use.Posed) { SeriesPart(); SavedPart(work.People); }
            if (Use.Placed) SavedPart(work.Places);
            Styles();
            if (Use.Posed) PosePart();
            }

            if (Use.Cut)
            {
                var c = new CheckBox { Content = "Make the background transparent", IsChecked = clear && C.CanCut, IsEnabled = C.CanCut, Margin = new Thickness(0, 16, 0, 0) };
                c.Click += (s, e) => clear = c.IsChecked == true;
                form.Children.Add(c);
                if (!C.CanCut) Cutter();
            }

            Say("How many", "Label", 18, 7);
            WrapPanel count = Row(0);
            foreach (int n in new[] { 1, 2, 4, 8 })
            {
                int v = n;
                var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "count", Content = n.ToString(), IsChecked = work.Set.Count == n };
                AutomationProperties.SetName(c, n + (n == 1 ? " picture" : " pictures"));
                c.Checked += (s, e) => { work.Set.Count = v; seen = -1; }; count.Children.Add(c);
            }

            Say("Model", "Label", 10, 5);
            var box = new ComboBox(); AutomationProperties.SetName(box, "Model");
            foreach (ComfyModel m in C.Models) box.Items.Add(new ComboBoxItem { Content = m.Label, Tag = m, IsSelected = m == Model });
            box.SelectionChanged += (s, e) => { if (box.SelectedItem is ComboBoxItem i) { work.Set.Model = ((ComfyModel)i.Tag).File; work.Set.Steps = null; work.Set.Cfg = null; seen = -1; if (advice != null) advice.Text = Comfy.Advice(Model, many); Followed(); } };
            form.Children.Add(box);
            if (!C.Models.Any(m => m.Kind == "anima")) Anime(false);

            Press(Row(14), more ? "Fewer settings" : "More settings", "Link", () => { more = !more; Form(); });
            if (!more) return;
            Say("Always added", "Label", 8, 5); form.Children.Add(Write("Always added", work.Set.Always, v => work.Set.Always = v, "Area", 56));
            Say("Keep out", "Label", 12, 5); form.Children.Add(Write("Keep out", work.Set.Never, v => work.Set.Never = v, "Area", 78));
            if (Model.Kind != "own")
            {
                var g = new Grid { Margin = new Thickness(0, 12, 0, 0) };
                foreach (GridLength l in new[] { new GridLength(1, GridUnitType.Star), new GridLength(14), new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = l });
                void Num(int col, string name, string v, string auto, Action<string> set) { var p = new StackPanel(); p.Children.Add(new TextBlock { Text = name, Style = (Style)res["Label"] }); p.Children.Add(Write(name, v, set, null, 0, "Automatic: " + auto)); Grid.SetColumn(p, col); g.Children.Add(p); }
                Num(0, "Steps", work.Set.Steps?.ToString() ?? "", Model.Steps.ToString(), v => work.Set.Steps = int.TryParse(v, out int n) && n > 0 && n <= 150 ? n : (int?)null);
                Num(2, "Guidance (CFG)", work.Set.Cfg?.ToString(CultureInfo.InvariantCulture) ?? "", Model.Cfg.ToString(CultureInfo.InvariantCulture), v => work.Set.Cfg = double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && n > 0 && n <= 30 ? n : (double?)null);
                form.Children.Add(g);
            }
            Say("Your own workflow", "Label", 16, 5);
            Say("Any workflow that makes a picture. In ComfyUI, save it with Export (API). Write %prompt% where the description goes, or leave your text there and it is replaced.");
            Press(Row(8), "Choose a workflow", "Small", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a workflow", Filter = "ComfyUI workflow (API)|*.json" };
                if (d.ShowDialog(this) == true) work.Use(d.FileName);
            });
            Address();
        }

        /// For painted words: what they are made of. The letters themselves come from the font.
        private void LookPart()
        {
            Layer l = Use.Words; Say("\u201C" + l.Label + "\u201D in " + (FontFile.Get(l.Font)?.Name ?? "its font") + ". The letters keep this shape, so the spelling stays right.", "Hint", 10);
            if (C.PoseFile(Model) == null) Shapes();
            Say("What should it look like?", "Label", 14, 7); WrapPanel looks = Row(0);
            TextBox box = Write("What should it look like?", text, v => text = v, "Area", 72, "For example: autumn leaves, orange and red");
            for (int i = 0; i < PaintedWords.Looks.GetLength(0); i++) { string words = PaintedWords.Looks[i, 1]; Press(looks, PaintedWords.Looks[i, 0], "Small", () => box.Text = words).Margin = new Thickness(0, 0, 6, 6); }
            form.Children.Add(box); Say("Pick a look and change its words if you like. Every picture turns out differently, so make a few.", "Hint", 6);
        }
        private void Shapes()
        {
            if (Model.Kind == "own") { Say("Your own workflows cannot paint text. Choose another model below.", "Hint", 10); return; }
            if (C.PoseTooOld(Model)) { Say("Painting text needs a newer ComfyUI. Update ComfyUI, then open this window again.", "Hint", 10); return; }
            if (Model.Kind == "sd15") { Say("To paint text with this model, put a depth ControlNet for SD 1.5 into ComfyUI's models/controlnet folder, or choose another model below.", "Hint", 10); return; }
            Say("This needs one more file for ComfyUI, the same one as for poses.", "Hint", 10); bool anime = Model.Kind == "anima"; Starter[] set = anime ? Starter.AnimePose : Starter.XlPose;
            Offer(set, "Download it (" + Starter.Gb(PictureWork.Left(C, set)) + ")", anime ? Starter.AnimePosePage : Starter.XlPosePage, "", false);
        }

        // ---- characters and scenes that stay the same

        private Saved saving, savedAs; private SavedList savingIn; private string savedError;
        /// Narrows the characters and scenes down to those of one series.
        private void SeriesPart()
        {
            if (work.Series.All.Count == 0) return;
            Say("Series", "Label", 14, 5); Saved now = work.Story;
            var box = new ComboBox(); AutomationProperties.SetName(box, "Series"); box.Items.Add(new ComboBoxItem { Content = "All characters and scenes", IsSelected = now == null });
            foreach (Saved s in work.Series.All) box.Items.Add(new ComboBoxItem { Content = s.Name, Tag = s, IsSelected = s == now });
            box.SelectionChanged += (a, e) => { if (box.SelectedItem is ComboBoxItem i) { work.Choose((Saved)i.Tag); saving = null; Again(); } }; form.Children.Add(box);
        }
        /// Which of their clothes somebody has on.
        private void Wearing(Saved s)
        {
            if (s.Outfits.Count == 0) return;
            Say(s.Name + " wears", "Label", 6, 6); WrapPanel r = Row(0);
            for (int i = -1; i < s.Outfits.Count; i++) { int n = i; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "wear-" + s.Stem, Content = n < 0 ? "Usual clothes" : s.Outfits[n].Name, ToolTip = n < 0 ? s["clothes"] : s.Outfits[n].Words, IsChecked = s.Wear == n }; c.Click += (a, e) => { s.Wear = n; Form(); }; r.Children.Add(c); }
        }
        private void SavedPart(SavedList list)
        {
            bool places = list.Places;
            Say(places ? "Scene" : "Characters", "Label", 14, 5);
            if (saving != null && savingIn == list) { EditSaved(); return; }
            List<Saved> all = work.For(list);
            if (all.Count > 0)
            {
                var tiles = new WrapPanel();
                foreach (Saved x in all)
                {
                    Saved s = x; UIElement face = s.Picture != null && Shown(s) is Pic p ? (UIElement)new Border { CornerRadius = new CornerRadius(4), Background = new ImageBrush(p.Image) { Stretch = Stretch.UniformToFill, AlignmentY = places ? AlignmentY.Center : AlignmentY.Top } } : null;
                    var one = new StackPanel { Width = places ? 104 : 72 }; one.Children.Add(new Border { Height = places ? 66 : 84, CornerRadius = new CornerRadius(4), Background = Ui.Panel, Child = face ?? new TextBlock { Text = "No picture", Style = (Style)res["Hint"], FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
                    one.Children.Add(new TextBlock { Text = s.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                    var t = new ToggleButton { Style = (Style)res["Pick"], IsChecked = list.Chosen.Contains(s), ToolTip = s.Looks.Length > 0 ? s.Looks : s.Name, Content = one }; AutomationProperties.SetName(t, (places ? "Scene " : "Character ") + s.Name);
                    t.Click += (a, e) => { savedError = null; try { list.Choose(s, t.IsChecked == true); } catch (Exception ex) { savedError = ex.Message; savingIn = list; } Form(); }; tiles.Children.Add(t);
                }
                form.Children.Add(new ScrollViewer { MaxHeight = 236, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = tiles });
            }
            else if (list.All.Count > 0) Say("\u201C" + work.Story.Name + "\u201D has no " + (places ? "scenes" : "characters") + " yet. New ones go into it.");
            else Say(places ? "Save a place once, and use it as the background of many pictures." : "Save how somebody looks once, and they look the same in every picture you choose them for.");
            if (savedError != null && savingIn == list) form.Children.Add(new TextBlock { Text = savedError, Visibility = Visibility.Visible, Style = (Style)res["Error"] });
            Saved now = places ? list.Chosen.FirstOrDefault() : null;
            if (now?.Picture != null)
            {
                if (Model.Kind == "own") Say("Only the words go into your own workflow, not the picture of the scene.");
                else
                {
                    Say("How closely to follow its picture", "Label", 4, 6); WrapPanel way = Row(0);
                    for (int i = 0; i < Poses.Ways.Length; i++) { int n = i; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "near", Content = Poses.Ways[n], IsChecked = list.Close == n }; c.Checked += (s, e) => list.Close = n; way.Children.Add(c); }
                    Say("Closely keeps the place the same and makes people small in it. Loosely gives people more room, but changes the place.");
                }
            }
            else if (list.Chosen.Count > 0 && !places) Say(list.Chosen.Count > 1 ? "Their looks are added to your description. Models sometimes mix up the looks of two people." : "The look is added to your description, so only write what happens.");
            if (!places) { follow = Say(Comfy.Following(Model, list.Chosen) ?? "", "Hint", 4); Followed(); }
            if (!places) foreach (Saved x in list.Chosen) Wearing(x);
            WrapPanel r = Row(8);
            Press(r, "New " + list.Word, "Small", () => { savedAs = null; saving = new Saved(); savingIn = list; savedError = null; Form(); }).Margin = new Thickness(0, 0, 8, 6);
            if (now?.Picture != null && Model.Kind != "own") Press(r, "Choose the part", "Small", () => { Model.Size(Use.Aspect, out int w, out int h); var c = new CropWindow(this, res, now.Part((double)w / h)); if (c.ShowDialog() == true) { now.Zoom = c.Art.Zoom; now.X = c.Art.X; now.Y = c.Art.Y; } }).Margin = new Thickness(0, 0, 8, 6);
            foreach (Saved x in list.Chosen) { Saved s = x; Press(r, "Change " + s.Name, "Small", () => { savedAs = s; saving = s.Copy(); savingIn = list; savedError = null; Form(); }).Margin = new Thickness(0, 0, 8, 6); }
        }
        private static Pic Shown(Saved s) { try { return s.Shown; } catch (Exception) { return null; } }

        private void EditSaved()
        {
            Saved e = saving; SavedList list = savingIn; bool places = list.Places;
            var p = new StackPanel(); form.Children.Add(new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 14), Child = p });
            void Name(string s, double top) => p.Children.Add(new TextBlock { Text = s, Style = (Style)res["Label"], Margin = new Thickness(0, top, 0, 5) });
            void Hint(string s) => p.Children.Add(new TextBlock { Text = s, Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0) });
            Name("Name", 0); TextBox name = Write((places ? "Scene" : "Character") + " name", e.Name, v => e.Name = v, null, 0, places ? "For example: Old library" : "For example: Yuki"); name.MaxLength = 40; p.Children.Add(name);
            if (places) { Name("What it looks like", 12); p.Children.Add(Write("What the scene looks like", e.Words, v => e.Words = v, "Area", 96, "For example: old library, green walls, round window, wooden stairs")); }
            else StoryWindow.Boxed(e, p, (n, v, set, hint, h, most) => { TextBox t = Write(n, v, set, h > 0 ? "Area" : null, h, hint); t.MaxLength = most; p.Children.Add(t); }, Name);
            Hint(places ? "Name what makes the place special. With a picture, a few words are enough." : "Write everything that must never change. The more exact, the more alike your pictures get. Leave out the pose and the place.");
            Name("Picture", 12);
            if (e.Picture != null && Shown(e) is Pic pic) { double k = Math.Min(200.0 / pic.Image.PixelWidth, 170.0 / pic.Image.PixelHeight); p.Children.Add(new Border { Width = pic.Image.PixelWidth * k, Height = pic.Image.PixelHeight * k, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = new ImageBrush(pic.Image), Margin = new Thickness(0, 0, 0, 8) }); }
            var b = new WrapPanel(); p.Children.Add(b);
            void Take(string file) { try { byte[] bytes = Pic.Load(file).Bytes; e.Picture = bytes; e.Forget(); savedError = null; } catch (Exception x) { savedError = x.Message; } Form(); }
            Press(b, "Use the picked picture", "Small", () => { if (picked.Count != 1) { savedError = "Pick one picture on the right first."; Form(); } else Take(picked.First()); }).Margin = new Thickness(0, 0, 8, 6);
            Press(b, "Choose a picture", "Small", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a picture", Filter = MainWindow.PictureFilter }; if (d.ShowDialog(this) == true) Take(d.FileName); }).Margin = new Thickness(0, 0, 8, 6);
            if (e.Picture != null) Press(b, "Remove", "Link", () => { e.Picture = null; e.Forget(); Form(); });
            Hint(places ? "New pictures start from this one, so the room stays the same. A picture without people works best." : StoryDesk.FaceHint);
            if (savedError != null) p.Children.Add(new TextBlock { Text = savedError, Visibility = Visibility.Visible, Style = (Style)res["Error"] });
            var r = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; p.Children.Add(r);
            Press(r, "Save " + list.Word, "Small", () => { try { list.Keep(e, savedAs); work.Join(list, e); saving = null; savedError = null; } catch (Exception x) { savedError = x.Message; } Form(); });
            Press(r, "Cancel", "Small", () => { saving = null; savedError = null; Form(); });
            if (savedAs != null) Press(r, "Delete", "Link", () => { if (!Sure(this, "\u201C" + savedAs.Name + "\u201D is deleted for good. Pictures you made with it stay.")) return; try { work.Drop(list, savedAs); saving = null; savedError = null; } catch (Exception x) { savedError = "It could not be deleted: " + x.Message; } Form(); });
        }

        // ---- the pose

        private string poseError;
        private bool Droppable => Use.Words == null && cutting == null && C != null && !work.Busy && Use.Posed && C.PoseFile(Model) != null;
        internal void AddPose(string file)
        {
            poseError = null;
            try { work.Poses.Add(file); } catch (Exception e) { poseError = e.Message; }
            Form();
        }
        private void PosePart()
        {
            Poses all = work.Poses;
            var head = new DockPanel { Margin = new Thickness(0, 14, 0, 3), LastChildFill = false }; form.Children.Add(head);
            head.Children.Add(new TextBlock { Text = "Pose", Style = (Style)res["Label"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0) });
            if (all.Chosen != null && C.PoseFile(Model) != null)
                DockPanel.SetDock(Press(head, "Delete pose", "Link", () =>
                {
                    if (!Sure(this, "This pose is deleted for good. Pictures you made with it stay.")) return;
                    try { all.Delete(all.Chosen); poseError = null; } catch (Exception e) { poseError = "It could not be deleted: " + e.Message; }
                    Form();
                }), Dock.Right);
            if (C.PoseFile(Model) == null)
            {
                if (Model.Kind == "own") { Say("Poses do not go into your own workflows. Choose another model to use one."); return; }
                if (C.PoseTooOld(Model)) { Say("Poses need a newer ComfyUI. Update ComfyUI, then open this window again."); return; }
                if (Model.Kind == "sd15") { Say("For poses with this model, put a depth ControlNet for SD 1.5 into ComfyUI's models/controlnet folder."); return; }
                Say("You can choose how the figure stands or sits. This needs one more file for ComfyUI.");
                bool anime = Model.Kind == "anima"; Starter[] set = anime ? Starter.AnimePose : Starter.XlPose;
                Offer(set, "Download it (" + Starter.Gb(PictureWork.Left(C, set)) + ")", anime ? Starter.AnimePosePage : Starter.XlPosePage, "", false);
                return;
            }
            string[] files = all.All;
            if (files.Length > 0)
            {
                var tiles = new WrapPanel();
                void Tile(string file, string name, UIElement inside)
                {
                    var t = new ToggleButton { Style = (Style)res["Pick"], IsChecked = all.Chosen == file, ToolTip = name, Content = new Border { Width = 66, Height = 88, CornerRadius = new CornerRadius(4), Background = file == null ? Ui.Panel : Brushes.Black, Child = inside } };
                    AutomationProperties.SetName(t, name); t.Click += (s, e) => { all.Chosen = file; poseError = null; Form(); }; tiles.Children.Add(t);
                }
                Tile(null, "No pose", new TextBlock { Text = "No pose", FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                for (int i = 0; i < files.Length; i++) try { Tile(files[i], "Pose " + (i + 1), new Image { Source = Pic.Load(files[i]).Image, Stretch = Stretch.Uniform }); } catch (Exception) { }
                form.Children.Add(new ScrollViewer { MaxHeight = 218, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = tiles });
            }
            else Say("Choose how the figure stands or sits. Without a pose, the model decides.");
            if (all.Chosen != null)
            {
                Say("How closely to follow it", "Label", 4, 6);
                WrapPanel way = Row(0);
                for (int i = 0; i < Poses.Ways.Length; i++)
                {
                    int n = i; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "close", Content = Poses.Ways[n], IsChecked = all.Close == n };
                    c.Checked += (s, e) => all.Close = n; way.Children.Add(c);
                }
                Say("Name the pose in your description too, for example \u201Csitting\u201D or \u201Cwaving\u201D. That helps a lot.");
            }
            WrapPanel r = Row(8);
            Press(r, "Use my own pose", "Small", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a depth picture", Filter = "Pictures|*.png;*.jpg;*.jpeg" };
                if (d.ShowDialog(this) == true) AddPose(d.FileName);
            });
            Press(r, "Find poses online", "Small", () => Web(Poses.Site));
            if (poseError != null) form.Children.Add(new TextBlock { Text = poseError, Visibility = Visibility.Visible, Style = (Style)res["Error"], TextWrapping = TextWrapping.Wrap });
            Say("The website is in Japanese and also has 18+ poses. Open a pose, press the download button below it, then choose the file here or drop it on this window.", "Hint", 8);
        }

        /// The look all pictures share.
        private void Styles()
        {
            ComfySettings set = work.Set;
            Say("Style", "Label", 14, 5);
            if (editing != null) { EditStyle(); return; }
            var box = new ComboBox(); AutomationProperties.SetName(box, "Style");
            box.Items.Add(new ComboBoxItem { Content = "No style", Tag = "", IsSelected = set.Look == null });
            foreach (ComfyStyle s in set.AllStyles) box.Items.Add(new ComboBoxItem { Content = s.Name, Tag = s.Name, IsSelected = s == set.Look });
            box.SelectionChanged += (s, e) => { if (box.SelectedItem is ComboBoxItem i) { set.Style = (string)i.Tag; set.Save(); Again(); } };
            form.Children.Add(box);
            Say(set.Look == null ? "A style gives all your pictures the same look." : (set.Look.Words + (set.Look.Lora.Length > 0 ? (set.Look.Words.Length > 0 ? ", " : "") + "LoRA " + Path.GetFileNameWithoutExtension(set.Look.Lora) : "")) + ". Used for every picture until you change it.", "Hint", 6);
            WrapPanel r = Row(6);
            Press(r, "New style", "Small", () => { original = null; editing = set.Look?.Copy() ?? new ComfyStyle(); editing.Name = ""; Again(); });
            if (set.Look != null && set.Own(set.Look)) Press(r, "Change it", "Small", () => { original = set.Look; editing = original.Copy(); Again(); });
        }
        private void Again() { styleError = null; state = null; seen = -1; }

        private void EditStyle()
        {
            ComfyStyle e = editing;
            var p = new StackPanel(); form.Children.Add(new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 14), Child = p });
            void Name(string s, double top) => p.Children.Add(new TextBlock { Text = s, Style = (Style)res["Label"], Margin = new Thickness(0, top, 0, 5) });
            Name("Name", 0); var name = Write("Style name", e.Name, v => e.Name = v, null, 0, "For example: My shop"); name.MaxLength = 40; p.Children.Add(name);
            Name("What it looks like", 12); p.Children.Add(Write("What it looks like", e.Words, v => e.Words = v, "Area", 76, "For example: watercolor, soft colors, thin lines"));
            if (C.Loras.Count > 0 || e.Lora.Length > 0)
            {
                Name("LoRA", 12);
                var box = new ComboBox(); AutomationProperties.SetName(box, "LoRA");
                box.Items.Add(new ComboBoxItem { Content = "None", Tag = "", IsSelected = e.Lora.Length == 0 });
                foreach (string l in C.Loras.Concat(C.Loras.Contains(e.Lora) || e.Lora.Length == 0 ? new string[0] : new[] { e.Lora })) box.Items.Add(new ComboBoxItem { Content = Path.GetFileNameWithoutExtension(l.Replace('/', '\\')), Tag = l, IsSelected = l == e.Lora });
                p.Children.Add(box);
                var strength = new StackPanel { Visibility = e.Lora.Length > 0 ? Visibility.Visible : Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
                var a = new AutoSlider("Strength", .8, res, v => v.ToString("0.0", CultureInfo.InvariantCulture), 2, .1); a.Set(e.Strength); a.Changed = () => e.Strength = Math.Round(a.Value ?? .8, 1); strength.Children.Add(a); p.Children.Add(strength);
                box.SelectionChanged += (s, x) => { if (box.SelectedItem is ComboBoxItem i) { e.Lora = (string)i.Tag; strength.Visibility = e.Lora.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } };
                p.Children.Add(new TextBlock { Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0), Text = "A LoRA is an add-on file that teaches a style. It has to be made for the kind of model you use, and it does not go into your own workflows." });
            }
            var wrong = new TextBlock { Style = (Style)res["Error"], Text = styleError ?? "", Visibility = styleError != null ? Visibility.Visible : Visibility.Collapsed }; p.Children.Add(wrong);
            var r = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; p.Children.Add(r);
            Press(r, "Save style", "Small", () => { try { work.Set.Keep(e, original); editing = null; Again(); } catch (Exception x) { wrong.Text = styleError = x.Message; wrong.Visibility = Visibility.Visible; } });
            Press(r, "Cancel", "Small", () => { editing = null; Again(); });
            if (original != null) Press(r, "Delete style", "Link", () => { work.Set.Drop(original); editing = null; Again(); });
        }

        /// ComfyUI does not answer.
        private void Lost()
        {
            Say(work.Set.Url.Length > 0 ? work.Error : "ComfyUI is not running", "H2", 18, 6);
            Say("Pictures are drawn by ComfyUI, a free program that runs on your own computer. Start it, then try again. A graphics card with 6 GB of memory or more is best.");
            WrapPanel r = Row(14);
            Press(r, "Try again", "Primary", work.Connect);
            Press(r, "Get ComfyUI", null, () => Web("https://www.comfy.org/download"));
            Address();
        }

        private void Address()
        {
            Say("Address of ComfyUI", "Label", 20, 5);
            string url = work.Set.Url;
            var d = new DockPanel();
            var b = new Button { Content = "Connect", Margin = new Thickness(8, 0, 0, 0) }; DockPanel.SetDock(b, Dock.Right);
            b.Click += (s, e) => { work.Set.Url = url.Trim(); work.Set.Save(); work.Connect(); };
            d.Children.Add(b); d.Children.Add(Write("Address of ComfyUI", url, v => url = v, null, 0, "Automatic: this computer")); form.Children.Add(d);
        }

        private void NoModel()
        {
            Say("One more thing: a model", "H2", 18, 6);
            Say("ComfyUI is running, but it has no model that draws pictures yet. If you have one, put it in ComfyUI's checkpoints folder and try again.");
            Anime(true);
            Press(Row(8), "Try again", null, work.Connect);
        }

        private void Anime(bool first)
        {
            long size = PictureWork.Left(C, Starter.Anime);
            if (first) Say("Or start with Anima Turbo, a small model made for anime pictures.", "Hint", 12);
            else Say("Anima Turbo is a small model made for anime pictures.", "Hint", 8);
            Offer(Starter.Anime, "Download Anima (" + Starter.Gb(size) + ")", Starter.AnimePage, "Its licence allows non-commercial use of the model.", first);
        }

        private void Cutter()
        {
            if (!C.HasCutNode) { Say("This needs a newer ComfyUI. Update ComfyUI, then open this window again.", "Hint", 8); return; }
            Say("This needs BiRefNet, a small free model that cuts out the background.", "Hint", 8);
            Offer(Starter.Cutter, "Download BiRefNet (" + Starter.Gb(PictureWork.Left(C, Starter.Cutter)) + ")", Starter.CutterPage, "", cutting != null);
        }

        private void Offer(Starter[] set, string label, string page, string licence, bool main)
        {
            bool here = set.All(s => C.FolderFor(s.Folder) != null);
            if (licence.Length > 0) Say(licence, "Hint", 4);
            if (!here) Say("ComfyUI runs somewhere this program cannot save to. Download " + string.Join(", ", C.Missing(set).Select(s => s.Name + " into models/" + s.Folder)) + ".", "Hint", 4);
            WrapPanel r = Row(8);
            if (here) Press(r, label, main ? "Primary" : "Small", () => work.Fetch(set));
            Press(r, "Its page", main ? null : "Link", () => Web(page));
        }
    }
}
