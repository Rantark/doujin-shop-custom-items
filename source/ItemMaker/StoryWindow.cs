using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ItemMaker
{
    /// Characters, scenes, and the series they belong to.
    internal class StoryWindow : Window
    {
        public readonly StoryDesk Desk;
        private readonly ResourceDictionary res; private readonly PictureWork work;
        private readonly StackPanel list = new StackPanel { Margin = new Thickness(0, 0, 6, 0) }, form = new StackPanel { Margin = new Thickness(28, 22, 28, 28) };
        private readonly WrapPanel tabs = new WrapPanel(); private readonly ScrollViewer page; private readonly DockPanel foot; private readonly TextBlock status; private readonly Button add, open, save, drop, cancel; private bool notes;
        /// Asks where a file goes. Null for nowhere.
        internal static Func<Window, string, string> Where = (w, name) => { var d = new Microsoft.Win32.SaveFileDialog { Title = "Save the series", Filter = StoryPack.Filter, FileName = name, AddExtension = true, DefaultExt = ".zip" }; return d.ShowDialog(w) == true ? d.FileName : null; };
        /// Yes, no, or null for staying here.
        internal static Func<Window, string, bool?> Leave = (w, s) => { MessageBoxResult r = MessageBox.Show(w, s, "Save your changes?", MessageBoxButton.YesNoCancel, MessageBoxImage.Question); return r == MessageBoxResult.Cancel ? (bool?)null : r == MessageBoxResult.Yes; };

        /// An item to go on with after this window is closed, and what to say about it.
        public Func<Item> Opens; public string Tells;

        public StoryWindow(Window owner, ResourceDictionary res, PictureWork work)
        {
            this.res = res; this.work = work; Desk = new StoryDesk(work);
            Owner = owner; Title = "Custom Item Maker"; Icon = owner.Icon; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 980; Height = Math.Min(760, SystemParameters.WorkArea.Height); MinWidth = 780; MinHeight = 480;
            Background = Ui.Brush("#FCF3F5"); Foreground = Ui.Brush("#2A1830"); FontFamily = new FontFamily("Segoe UI, Yu Gothic UI"); FontSize = 14; UseLayoutRounding = true; Resources.MergedDictionaries.Add(res);

            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(316) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new DockPanel { Margin = new Thickness(18, 20, 12, 18) };
            var head = new StackPanel(); DockPanel.SetDock(head, Dock.Top); left.Children.Add(head);
            head.Children.Add(new TextBlock { Text = "Characters and series", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) }); head.Children.Add(tabs);
            open = new Button { Content = "Open a series file", Margin = new Thickness(0, 8, 6, 0) }; open.Click += (s, e) => { if (!Leaving()) return; var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a series file", Filter = StoryPack.Filter }; if (d.ShowDialog(this) == true) Receive(d.FileName); else Fill(); }; DockPanel.SetDock(open, Dock.Bottom); left.Children.Add(open);
            add = new Button { Margin = new Thickness(0, 10, 6, 0) }; add.Click += (s, e) => { if (Leaving()) { Desk.Open(null); Fill(true); } }; DockPanel.SetDock(add, Dock.Bottom); left.Children.Add(add);
            left.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = list });
            g.Children.Add(new Border { Background = Ui.Brush("#F6DDE4"), Child = left });

            var right = new DockPanel(); Grid.SetColumn(right, 1); g.Children.Add(right);
            foot = new DockPanel { Margin = new Thickness(28, 12, 24, 20), LastChildFill = true }; DockPanel.SetDock(foot, Dock.Bottom); right.Children.Add(foot);
            drop = new Button { Content = "Delete", Style = (Style)res["Link"], VerticalAlignment = VerticalAlignment.Center }; drop.Click += (s, e) => { if (PictureWindow.Sure(this, Desk.Sure)) { Desk.Drop(); Fill(true); } }; DockPanel.SetDock(drop, Dock.Left); foot.Children.Add(drop);
            save = new Button { Style = (Style)res["Primary"], Margin = new Thickness(8, 0, 0, 0) }; save.Click += (s, e) => Save(); DockPanel.SetDock(save, Dock.Right); foot.Children.Add(save);
            cancel = new Button { Content = "Close" }; cancel.Click += (s, e) => Close(); DockPanel.SetDock(cancel, Dock.Right); foot.Children.Add(cancel);
            status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0) }; AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite); foot.Children.Add(status);
            right.Children.Add(page = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = form });
            Content = g;
            Closing += (s, e) => e.Cancel = !Leaving();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control && Desk.Now != null) { e.Handled = true; Save(); } else if (e.Key == Key.Escape && !(e.OriginalSource is ComboBoxItem)) { e.Handled = true; Close(); } };
            Fill(true);
        }

        /// Before something else is shown: what is written can be kept. False to stay.
        private bool Leaving()
        {
            if (!Desk.Dirty) return true;
            string name = Desk.Now.Name.Trim(); bool? keep = Leave(this, "Save the changes to " + (name.Length > 0 ? "\u201C" + name + "\u201D" : "the new " + Desk.List.Word) + "?");
            if (keep == null) return false;
            if (keep == false) { Desk.Close(); return true; }
            bool ok = Desk.Save(); if (!ok) Fill(); return ok;
        }
        internal void Receive(string file) { Desk.Receive(file); Fill(true); }
        private void Save() { if (Desk.Coming != null) { bool added = Desk.Accept(); Fill(added); if (added) Say("The series was added.", true); return; } bool ok = Desk.Save(); Fill(); if (ok) Say("Saved.", true); }
        private void Say(string s, bool good) { status.Text = s ?? ""; status.Foreground = good ? (Brush)res["Good"] : Ui.Bad; }

        internal void Fill(bool top = false)
        {
            SavedList all = Desk.List; Saved now = Desk.Now;
            tabs.Children.Clear();
            foreach (SavedKind k in new[] { SavedKind.Series, SavedKind.People, SavedKind.Places })
            {
                SavedKind kind = k; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "tab", Content = StoryDesk.Tabs[(int)k], IsChecked = k == Desk.Kind };
                c.Click += (s, e) => { if (kind != Desk.Kind && Leaving()) Desk.Show(kind); Fill(true); }; tabs.Children.Add(c);
            }
            list.Children.Clear();
            foreach (Saved x in all.All)
            {
                Saved s = x; bool on = Desk.Was == s;
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) };
                words.Children.Add(new TextBlock { Text = s.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                words.Children.Add(new TextBlock { Text = Desk.Line(s), Style = (Style)res["Hint"], FontSize = 12, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
                var line = new DockPanel(); UIElement face = Face(s, all.Places ? 66 : 46, 46); DockPanel.SetDock(face, Dock.Left); line.Children.Add(face); line.Children.Add(words);
                var b = new Button { Style = (Style)res["Link"], Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(7), Margin = new Thickness(0, 0, 0, 3), Foreground = Foreground }; if (on) b.Background = Brushes.White;
                AutomationProperties.SetName(b, s.Name); b.Click += (o, e) => { if (Desk.Was == s || !Leaving()) return; Desk.Open(all.Find(s.Stem)); Fill(true); }; list.Children.Add(b);
            }
            if (all.All.Count == 0) list.Children.Add(new TextBlock { Text = Desk.Kind == SavedKind.Series ? "No series yet." : Desk.Kind == SavedKind.Places ? "No scenes yet." : "No characters yet.", Style = (Style)res["Hint"], Margin = new Thickness(6, 8, 0, 0) });
            add.Content = "New " + all.Word; open.Visibility = Desk.Kind == SavedKind.Series ? Visibility.Visible : Visibility.Collapsed;

            form.Children.Clear(); drop.Visibility = Desk.Was != null ? Visibility.Visible : Visibility.Collapsed; save.Visibility = now != null ? Visibility.Visible : Visibility.Collapsed; save.Content = "Save " + all.Word; Say(Desk.Error, false);
            save.IsEnabled = true; if (Desk.Coming is StoryPack pack) { save.Visibility = Visibility.Visible; save.Content = "Add series"; save.IsEnabled = !pack.Nothing; Coming(pack); }
            else if (now == null) { Tell("What this is for", "H2", 0, 8); Tell(StoryDesk.Intro); Tell(Desk.Kind == SavedKind.Series ? "Start with a new series, then add its characters from there. You can also save characters without any series. Got a series from somebody? Press Open a series file." : "Choose one on the left, or make a new one.", "Hint", 10); }
            else
            {
                Head(now.Name.Trim().Length > 0 && Desk.Was != null ? Desk.Was.Name : "New " + all.Word);
                if (Desk.Joins is Saved to) Tell("It goes into \u201C" + to.Name + "\u201D.", "Hint", 0, 4);
                if (Desk.Was != null && Desk.Kind == SavedKind.Series) Items(Desk.Was); else if (Desk.Was != null && Desk.Kind == SavedKind.People) Goods(Desk.Was);
                Caption("Name", 12); Put("Name", now.Name, v => now.Name = v, Desk.Kind == SavedKind.Series ? "For example: The Clockwork Café" : all.Places ? "For example: Old library" : "For example: Yuki", 0, 40);
                if (Desk.Kind == SavedKind.Series) Series(now); else if (Desk.Kind == SavedKind.People) Person(now); else Place(now);
            }
            if (top) page.ScrollToTop();
        }

        // ---- sharing

        private void Share(Saved s)
        {
            Caption("Share this series"); var c = new CheckBox { Content = StoryDesk.ShareNotes, IsChecked = notes, Margin = new Thickness(0, 2, 0, 10) }; c.Click += (o, e) => notes = c.IsChecked == true; form.Children.Add(c);
            Press(Row(0), "Save as a file", "Small", () =>
            {
                if (Desk.Dirty && !Desk.Save(true)) { Fill(); return; }
                Fill(); string to = Where(this, StoryPack.FileName(Desk.Was)); if (to == null) return;
                string done = Desk.Share(to, notes); Say(done ?? Desk.Error, done != null);
            });
            Tell(StoryDesk.ShareHint, "Hint", 8); if (Desk.ShareLora is string l) Tell(l, "Hint", 6);
        }
        /// What is in a file from somebody else, before it is added.
        private void Coming(StoryPack p)
        {
            Head(p.Series.Name); Tell("A series from a file. Nothing is added until you press Add series.", "Hint", 0, 4); if (p.Tells(work.Set) is string t && t.Length > 0) Tell(t, "Hint", 4);
            if (p.Series.Note.Trim().Length > 0) { Caption("What it is about"); form.Children.Add(new TextBlock { Text = p.Series.Note.Trim(), TextWrapping = TextWrapping.Wrap }); }
            foreach (bool places in new[] { false, true })
            {
                var of = p.Parts.Where(x => x.Place == places).ToList(); if (of.Count == 0) continue;
                Caption(places ? "Scenes" : "Characters"); var tiles = new WrapPanel(); form.Children.Add(tiles); double w = places ? 130 : 104;
                foreach (StoryPack.Part x in of)
                {
                    var one = new StackPanel { Width = w, Margin = new Thickness(0, 0, 12, 10), ToolTip = x.Saved.Looks.Length > 0 ? x.Saved.Looks : x.Saved.Name }; one.Children.Add(Face(x.Saved, w, places ? 84 : 120));
                    one.Children.Add(new TextBlock { Text = x.Saved.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0) }); one.Children.Add(new TextBlock { Text = p.About(x), Style = (Style)res["Hint"], FontSize = 12, TextWrapping = TextWrapping.Wrap }); tiles.Children.Add(one);
                }
            }
            if (p.Clash)
            {
                Caption("Names you already use"); WrapPanel r = Row(0);
                foreach (bool b in new[] { false, true }) { bool both = b; var c = new RadioButton { Style = (Style)res["Chip"], GroupName = "both", Content = StoryPack.Ways[b ? 1 : 0], IsChecked = Desk.Both == b }; c.Click += (o, e) => { Desk.Both = both; Fill(); }; r.Children.Add(c); }
                Tell(StoryPack.WayHints[Desk.Both ? 1 : 0], "Hint", 4);
            }
            Press(Row(12), "Don't add it", "Small", () => { Desk.Close(); Fill(true); });
        }

        // ---- items

        private void Go(Func<Item> item, string tells) { if (!Leaving()) return; Opens = item; Tells = tells; Close(); }
        private void Items(Saved s)
        {
            string stem = s.Stem; List<Item> of = Desk.Of(s); Caption("Volumes and products", 12);
            var tiles = new WrapPanel();
            foreach (Item x in of)
            {
                string dir = x.Dir; var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Width = 190 };
                words.Children.Add(new TextBlock { Text = x.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); words.Children.Add(new TextBlock { Text = x.Format.Name + (x.On ? "" : ", off"), Style = (Style)res["Hint"], FontSize = 12 });
                var cover = new Border { Width = 34, Height = 46, CornerRadius = new CornerRadius(3), Background = Ui.Panel }; MainWindow.Thumb(cover, Item.Find(dir, "cover"));
                var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(cover); line.Children.Add(words);
                var b = new Button { Style = (Style)res["Link"], Content = line, Padding = new Thickness(6), Margin = new Thickness(0, 0, 6, 4), Foreground = Foreground, ToolTip = "Open " + x.Name }; AutomationProperties.SetName(b, "Open " + x.Name); b.Click += (o, e) => Go(() => Item.Load(dir, true), null); tiles.Children.Add(b);
            }
            if (of.Count > 0) form.Children.Add(new ScrollViewer { MaxHeight = 178, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = tiles, Margin = new Thickness(0, 0, 0, 6) });
            Press(Row(0), StoryItems.Last(of) != null ? "Next volume" : "First volume", "Small", () => Go(() => Desk.Volume(stem), "A new volume of \u201C" + s.Name + "\u201D. Add its cover, then save it.")); Tell(StoryDesk.ItemsHint, "Hint", 6);
        }
        private void Goods(Saved who)
        {
            string stem = who.Stem; Caption("Put " + who.Name + " on", 12); WrapPanel r = Row(0);
            foreach (string[] g in StoryItems.Goods) { string[] kind = g; Press(r, g[0], "Small", () => Go(() => Desk.Good(kind, stem), who.Name + " is chosen already. Press Make a picture.")); }
            foreach (Button b in r.Children) b.Margin = new Thickness(0, 0, 6, 6); Tell(StoryDesk.GoodsHint);
        }

        // ---- the three forms

        private void Series(Saved s)
        {
            Caption("What it is about"); Put("What it is about", s.Note, v => s.Note = v, "For example: Two students find a café that only opens at midnight.", 92, 2000);
            Caption("Genre"); Put("Genre", s.Genre, v => s.Genre = v, "For example: mystery, slice of life", 0, 80);
            Tell("Both are notes for you. The model does not read them.", "Hint", 6);
            Caption("Style"); var box = new ComboBox(); AutomationProperties.SetName(box, "Style"); var names = work.Set.AllStyles.Select(x => x.Name).ToList();
            box.Items.Add(new ComboBoxItem { Content = "No style of its own", Tag = "", IsSelected = !names.Contains(s.Style) }); foreach (string n in names) box.Items.Add(new ComboBoxItem { Content = n, Tag = n, IsSelected = n == s.Style });
            box.SelectionChanged += (o, e) => { if (box.SelectedItem is ComboBoxItem i) s.Style = (string)i.Tag; }; form.Children.Add(box);
            Tell("Chosen for you when you pick this series in the picture maker.", "Hint", 6);
            Members(s, SavedKind.People); Members(s, SavedKind.Places);
            Picture(s, "A cover or a logo, so you find it quickly.", false); if (Desk.Was != null) Share(s);
        }

        private void Members(Saved s, SavedKind kind)
        {
            bool places = kind == SavedKind.Places; List<string> of = s.Members(places); SavedList all = Desk.Of(kind); Caption(StoryDesk.Tabs[(int)kind]);
            var tiles = new WrapPanel();
            foreach (Saved x in all.All)
            {
                Saved m = x; var one = new StackPanel { Width = places ? 104 : 76 }; one.Children.Add(Face(m, places ? 104 : 76, places ? 66 : 88));
                one.Children.Add(new TextBlock { Text = m.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                var t = new ToggleButton { Style = (Style)res["Pick"], IsChecked = of.Contains(m.Stem), Content = one, ToolTip = m.Name }; AutomationProperties.SetName(t, (places ? "Scene " : "Character ") + m.Name);
                t.Click += (o, e) => { of.Remove(m.Stem); if (t.IsChecked == true) of.Add(m.Stem); }; tiles.Children.Add(t);
            }
            if (all.All.Count > 0) { form.Children.Add(new ScrollViewer { MaxHeight = 250, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = tiles }); Tell("Click the ones that belong to this series.", "Hint", 0, 8); }
            Press(Row(0), "New " + all.Word, "Small", () => { Desk.Add(kind); Fill(true); });
        }

        private void Person(Saved s)
        {
            Boxed(s, form, Put, (n, top) => Caption(n, top));
            Tell("Write everything that must never change. The more exact, the more alike your pictures get. Leave out the pose and the place.", "Hint", 6);
            Caption("Other outfits"); if (s.Outfits.Count == 0) Tell("For example a uniform, a swimsuit or winter clothes. An outfit takes the place of the usual clothes, so keep clothes out of the other boxes.", "Hint", 0, 4);
            foreach (Outfit x in s.Outfits)
            {
                Outfit o = x; var p = new StackPanel(); form.Children.Add(new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 8), Child = p });
                var d = new DockPanel(); var away = new Button { Style = (Style)res["Link"], Content = "Remove", Margin = new Thickness(8, 0, 0, 0) }; AutomationProperties.SetName(away, "Remove the outfit " + o.Name); away.Click += (a, e) => { s.Outfits.Remove(o); Fill(); }; DockPanel.SetDock(away, Dock.Right); d.Children.Add(away);
                d.Children.Add(Box("Outfit name", o.Name, v => o.Name = v, "Name, for example: Uniform", 0, 40)); p.Children.Add(d);
                TextBox w = Box("What the outfit looks like", o.Words, v => o.Words = v, "For example: white sailor uniform, blue skirt, red ribbon", 56, 600); w.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(w);
            }
            Press(Row(2), "Add an outfit", "Small", () => { s.Outfits.Add(new Outfit()); Fill(); All<TextBox>(form).Last(t => AutomationProperties.GetName(t) == "Outfit name").Focus(); });
            Caption("Personality and story"); Put("Personality and story", s.Note, v => s.Note = v, "For example: Quiet, loves old books, afraid of cats.", 76, 2000); Tell("A note for you. The model does not read it.", "Hint", 6);
            Picture(s, StoryDesk.FaceHint, true); Sheet(s);
        }

        private void Place(Saved s)
        {
            Caption("What it looks like"); Put("What the scene looks like", s.Words, v => s.Words = v, "For example: old library, green walls, round window, wooden stairs", 92, 1000);
            Tell("Name what makes the place special. With a picture, a few words are enough.", "Hint", 6);
            Picture(s, "New pictures start from this one, so the room stays the same. A picture without people works best.", true);
        }

        /// The boxes of a character, here and in the picture maker.
        internal static void Boxed(Saved s, Panel to, Action<string, string, Action<string>, string, double, int> put, Action<string, double> name)
        {
            foreach (string[] b in Saved.Boxes) { string key = b[0]; name(b[1], 14); put(b[1], s[key], v => s[key] = v, b[2], key == "more" ? 76 : 0, 1000); }
        }

        private void Picture(Saved s, string hint, bool make)
        {
            Caption("Picture");
            if (Shown(s) is Pic pic) { double k = Math.Min(260.0 / pic.Image.PixelWidth, 230.0 / pic.Image.PixelHeight); form.Children.Add(new Border { Width = pic.Image.PixelWidth * k, Height = pic.Image.PixelHeight * k, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = new ImageBrush(pic.Image), Margin = new Thickness(0, 0, 0, 10) }); }
            WrapPanel r = Row(0);
            if (make) Press(r, "Make a picture", "Small", () => Make(false));
            Press(r, "Choose a picture", "Small", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a picture", Filter = MainWindow.PictureFilter }; if (d.ShowDialog(this) == true) Take(d.FileName); });
            if (s.Picture != null) Press(r, "Remove", "Link", () => { s.Picture = null; Desk.Now.Forget(); Fill(); });
            Tell(hint, "Hint", 8);
        }
        private void Sheet(Saved s)
        {
            Caption("Character sheet"); Pic pic = null; try { pic = s.ShownSheet; } catch (Exception) { }
            if (pic != null) { double k = Math.Min(480.0 / pic.Image.PixelWidth, 320.0 / pic.Image.PixelHeight); form.Children.Add(new Border { Width = pic.Image.PixelWidth * k, Height = pic.Image.PixelHeight * k, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = new ImageBrush(pic.Image), Margin = new Thickness(0, 0, 0, 10) }); }
            WrapPanel r = Row(0); Press(r, "Make a sheet", "Small", () => Make(true));
            Press(r, "Choose a sheet", "Small", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a character sheet", Filter = MainWindow.PictureFilter }; if (d.ShowDialog(this) == true) Take(d.FileName, true); });
            if (s.Sheet != null) { Press(r, "Remove", "Link", () => { s.Sheet = null; s.Forget(); Fill(); }); AutomationProperties.SetName(r.Children[r.Children.Count - 1], "Remove the character sheet"); }
            Tell(StoryDesk.SheetHint, "Hint", 8);
        }
        internal void Take(string file, bool sheet = false) { try { byte[] b = Pic.Load(file).Bytes; if (sheet) Desk.Now.Sheet = b; else Desk.Now.Picture = b; Desk.Now.Forget(); Desk.Error = null; } catch (Exception e) { Desk.Error = "This picture could not be read. " + e.Message; } Fill(); }
        /// Lets the model draw them. Kept first, because the pictures belong to somebody with a name.
        private void Make(bool sheet)
        {
            if ((Desk.Dirty || Desk.Was == null) && !Desk.Save(true)) { Fill(); return; }
            Fill();
            var w = new PictureWindow(this, res, work, new List<PictureUse> { sheet ? PictureUse.Sheet(Desk.Was) : PictureUse.Portrait(Desk.Was, Desk.Kind == SavedKind.Places) }, null, false);
            if (w.ShowDialog() != true) return;
            Take(w.Chosen[0], sheet); if (Desk.Error == null) Save();
        }

        // ---- small things

        private static IEnumerable<T> All<T>(Panel p) where T : UIElement => p.Children.Cast<UIElement>().SelectMany(e => e is T t ? new[] { t } : e is Border b && b.Child is Panel q ? All<T>(q) : e is Panel r ? All<T>(r) : new T[0]);
        private static Pic Shown(Saved s) { try { return s.Shown; } catch (Exception) { return null; } }
        private UIElement Face(Saved s, double w, double h)
        {
            Pic p = Shown(s);
            return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(4), Background = p != null ? new ImageBrush(p.Image) { Stretch = Stretch.UniformToFill, AlignmentY = w > h ? AlignmentY.Center : AlignmentY.Top } : (Brush)Ui.Panel,
                Child = p != null ? null : new TextBlock { Text = s.Name.Trim().Length > 0 ? new System.Globalization.StringInfo(s.Name.Trim()).SubstringByTextElements(0, 1).ToUpper() : "", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Ui.Soft, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        }
        private void Head(string s) => form.Children.Add(new TextBlock { Text = s, FontSize = 24, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2) });
        private void Caption(string s, double top = 18) => form.Children.Add(new TextBlock { Text = s, Style = (Style)res["Label"], Margin = new Thickness(0, top, 0, 5) });
        private void Tell(string s, string style = "Hint", double top = 0, double bottom = 0) => form.Children.Add(new TextBlock { Text = s, Style = (Style)res[style], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, bottom) });
        private WrapPanel Row(double top) { var p = new WrapPanel { Margin = new Thickness(0, top, 0, 0) }; form.Children.Add(p); return p; }
        private void Press(Panel to, string s, string style, Action act) { var b = new Button { Content = s, Style = (Style)res[style], Margin = new Thickness(0, 0, 8, 0) }; b.Click += (x, e) => act(); to.Children.Add(b); }
        private TextBox Box(string name, string value, Action<string> set, string hint, double height, int most) { var t = new TextBox { Text = value, Tag = hint, MaxLength = most }; if (height > 0) { t.Style = (Style)res["Area"]; t.Height = height; } AutomationProperties.SetName(t, name); t.TextChanged += (s, e) => { set(t.Text); if (status.Text.Length > 0) Say(null, true); }; return t; }
        private void Put(string name, string value, Action<string> set, string hint, double height, int most) => form.Children.Add(Box(name, value, set, hint, height, most));
    }
}
