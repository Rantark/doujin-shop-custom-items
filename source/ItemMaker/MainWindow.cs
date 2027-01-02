using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CustomItems.Shared;

namespace ItemMaker
{
    public class MainWindow : Window
    {
        public const string PictureFilter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp";
        public readonly string ItemsDir;
        public Item Item = new Item();
        public bool Dirty { get; private set; }
        /// Asks a question; tests replace it. Returns the number of the chosen button, -1 for cancel.
        public Func<string, string, string[], int> Ask;

        private readonly Grid root;
        private readonly ResourceDictionary res;
        private readonly Slot cover, back, spine;
        private readonly Preview preview = new Preview();
        private readonly AutoSlider hype, quality, height, look, turn;
        private readonly List<AutoSlider> appeal = new List<AutoSlider>();
        private readonly EntryEditor entries;
        private readonly System.Windows.Threading.DispatcherTimer later;   // redraws the preview of a series shortly after the last change
        private bool filling, picking;

        public T Get<T>(string name) where T : class => root.FindName(name) as T;
        private TextBox Box(string n) => Get<TextBox>(n);
        private TextBlock Txt(string n) => Get<TextBlock>(n);

        public MainWindow(string itemsDir)
        {
            ItemsDir = ItemFolders.Root = itemsDir; FontFile.Folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(itemsDir, "..", "Fonts"));
            Assembly me = Assembly.GetExecutingAssembly();
            using (Stream s = me.GetManifestResourceStream("ui.xaml")) root = (Grid)XamlReader.Load(s);
            using (Stream s = me.GetManifestResourceStream("app.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            res = root.Resources;
            Content = root;
            Title = "Custom Item Maker";
            Width = 1220; Height = 820; MinWidth = 1000; MinHeight = 600;
            Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Ask = (title, text, buttons) => Question.Show(this, res, title, text, buttons);

            // type
            var types = Get<UniformGrid>("Types");
            types.SizeChanged += (s, e) => types.Columns = types.ActualWidth < 480 ? 4 : types.ActualWidth < 570 ? 5 : 6;
            types.SizeChanged += (s, e) => { foreach (string n in new[] { "Decor", "SetTypes" }) Get<UniformGrid>(n).Columns = types.ActualWidth < 520 ? 2 : 3; };
            foreach (Format f in Format.All)
            {
                bool deco = f.Decor != null || f.IsSet;
                var icon = new Grid { Width = 28, Height = 28 };
                var path = Ui.Icon(f.Icon, Ui.Berry); path.HorizontalAlignment = HorizontalAlignment.Left; path.VerticalAlignment = VerticalAlignment.Top;
                icon.Children.Add(path);
                var sp = new StackPanel { Orientation = deco ? Orientation.Horizontal : Orientation.Vertical }; sp.Children.Add(icon); sp.Children.Add(new TextBlock { Text = f.Name, Margin = deco ? new Thickness(8, 0, 0, 0) : new Thickness(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                var r = new RadioButton { Content = sp, Style = (Style)res["Chip"], GroupName = "type", Tag = f, Padding = new Thickness(4, 10, 4, 9) };
                AutomationProperties.SetName(r, f.Name);
                r.Checked += (s, e) => { path.Stroke = Brushes.White; if (filling) return; Item.Format = f; Item.Model = ""; Item.OwnShape = f.Id == "figure_loose"; Item.Height = null; Item.Retail = null; Box("RetailBox").Text = ""; Touch(); if (f.IsSet) entries.Open(); ShowFormat(); preview.TurnTo(-24); };
                r.Unchecked += (s, e) => path.Stroke = Ui.Berry;
                (f.IsSet ? Get<UniformGrid>("SetTypes") : deco ? Get<UniformGrid>("Decor") : types).Children.Add(r);
            }
            Get<ComboBox>("Model").SelectionChanged += (s, e) => { if (filling || !(Get<ComboBox>("Model").SelectedItem is ComboBoxItem c)) return; if (Item.Format.Id == Sets.Gacha) { Item.Kind = (string)c.Tag; Touch(); ShowModelHint(); entries.Refresh(); ShowPictures(); ShowNumbers(); preview.TurnTo(-24); return; } Item.OwnShape = (string)c.Tag == Rules.Own; Item.Model = Item.OwnShape ? "" : (string)c.Tag; Touch(); ShowModelHint(); ShowShape(); ShowPictures(); ShowNumbers(); };

            // series
            later = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            later.Tick += (s, e) => { later.Stop(); if (Item.Format.IsSet) ShowSeries(); };
            Closed += (s, e) => later.Stop();
            entries = new EntryEditor(res, () => Item) { Changed = () => { Touch(); ShowNumbers(); }, Say = Say };
            entries.Selected = () => { if (preview.Side != First) { Side(First); preview.TurnTo(-24); } ShowSeries(); };
            Get<StackPanel>("SetBox").Children.Add(entries);
            Bind("CodeBox", v => Item.Code = Regex.Replace(v.ToUpperInvariant(), "[^A-Z0-9]", ""));
            foreach (int p in Sets.Prices)
            {
                int price = p;
                var r = new RadioButton { Content = "\u00A5" + p, Style = (Style)res["Chip"], GroupName = "turnprice", Tag = p };
                r.Checked += (s, e) => { if (filling) return; Item.Retail = price; Touch(); ShowNumbers(); };
                Get<WrapPanel>("TurnPrices").Children.Add(r);
            }

            // pictures
            cover = new Slot("Cover", "Drop your cover here, or click to choose", res);
            back = new Slot("Back", "Made from the cover", res);
            spine = new Slot("Spine", "", res);
            foreach (Slot s in new[] { cover, back, spine }) Get<StackPanel>("Slots").Children.Add(s);
            cover.Chosen = p => SetPicture(p, "cover", x => Item.Cover = x, -24); cover.Removed = () => { Item.Cover = null; Touch(); ShowPictures(); };
            back.Chosen = p => SetPicture(p, "back", x => Item.Back = x, 156); back.Removed = () => { Item.Back = null; Touch(); ShowPictures(); };
            spine.Chosen = p => SetPicture(p, "spine", x => Item.Spine = x, Item.Format.SideTurn); spine.Removed = () => { Item.Spine = null; Touch(); ShowPictures(); };

            // drawn by ComfyUI
            void MakeFor(string side)
            {
                List<PictureUse> uses = PictureUse.Sides(Item);
                Draw(uses, null, false, (f, at) => Try("", () =>
                {
                    PictureUse u = uses[at]; Pic whole = Pic.Load(f[0]), p = u.Crop(whole);
                    if (u.Narrower(whole)) { var c = new CropWindow(this, res, p.Edit); if (c.ShowDialog() == true) p = c.Art.Render(); }
                    if (u.Side == "spine") SetPicture(p, x => Item.Spine = x, Item.Format.SideTurn); else if (u.Side == "back") SetPicture(p, x => Item.Back = x, 156); else SetPicture(p, x => Item.Cover = x, -24);
                }), Math.Max(0, uses.FindIndex(u => u.Side == side)));
            }
            Get<Button>("MakePicture").Click += (s, e) => MakeFor("cover");
            cover.Make = () => MakeFor("cover"); spine.Make = () => MakeFor("spine"); back.Make = () => MakeFor("back");
            cover.Crop = () => CropPicture(new ArtSession(Item, "cover"), PicturesChanged); spine.Crop = () => CropPicture(new ArtSession(Item, "spine"), () => { PicturesChanged(); if (Item.Format.IsSet) { Side("Box"); ShowSeries(); } }); back.Crop = () => CropPicture(new ArtSession(Item, "back"), PicturesChanged);
            entries.Crop = x => CropPicture(new ArtSession(Item, "", x.Own, p => x.Art = x.Own = p, PictureUse.Entry(Item)), () => { Touch(); entries.Refresh(); ShowSeries(); });
            cover.Enlarge = () => Enlarge("cover"); back.Enlarge = () => Enlarge("back"); spine.Enlarge = () => Enlarge("spine");
            Get<Button>("EditPicture").Click += (s, e) => EditPictures("cover");
            entries.Edit = x => Edit(new ArtSession(Item, Item.Format.Id == Sets.Cards ? "Card " + x.No : "Prize " + x.No, x.Own, p => x.Art = x.Own = p, PictureUse.Entry(Item)), () => { Touch(); entries.Refresh(); ShowSeries(); });
            entries.Enlarge = x => new ZoomWindow(this, res, Item.Entries.Where(q => q.Art != null).OrderBy(q => q.No).Select(q => new ZoomWindow.Shot(q.Name.Length > 0 ? q.Name : "Number " + q.No, q.Art)).ToList(), Item.Entries.Where(q => q.Art != null).OrderBy(q => q.No).ToList().IndexOf(x)).ShowDialog();
            Get<Button>("CutPicture").Click += (s, e) => Draw(new List<PictureUse> { PictureUse.Cover(Item) }, Item.Cover, false, (f, at) => cover.Chosen(f[0]));
            Get<Button>("MakePages").Click += (s, e) => Draw(new List<PictureUse> { PictureUse.Pages(Item) }, null, true, (f, at) => { foreach (string x in f) Try("", () => { Item.Pages.Add(PictureUse.Pages(Item).Crop(Pic.Load(x))); Item.PagesChanged = true; }); Touch(); ShowPages(); });
            Get<Button>("NewPage").Click += (s, e) => Edit(Pages.Fresh(false), PagesEdited); Get<Button>("NewSpread").Click += (s, e) => Edit(Pages.Fresh(true), PagesEdited);
            Get<Button>("ReadBook").Click += (s, e) => ReadBook();
            for (int i = 0; i < Tones.All.GetLength(0); i++) { string k = Tones.All[i, 0]; var b = new Button { Style = (Style)res["Small"], Content = Tones.All[i, 1], Margin = new Thickness(0, 0, 6, 6) }; b.Click += (s, e) => ToneBook(k); Get<Panel>("PagesLook").Children.Add(b); }
            var whole = Get<CheckBox>("FullPages"); whole.Content = PageList.FullLabel; whole.ToolTip = PageList.FullTip; whole.Click += (s, e) => { Item.FullPages = whole.IsChecked == true; Touch(); };
            Get<Button>("PagesFix").Click += (s, e) => { if (Pages.Wrong >= 0) Pages.Blank(Pages.Wrong); PagesEdited(); };
            entries.Make = () => Draw(new List<PictureUse> { PictureUse.Entry(Item) }, null, true, (f, at) => AddEntries(f, PictureUse.Entry(Item)));
            entries.Cut = x => Draw(new List<PictureUse> { PictureUse.Entry(Item) }, x.Own, false, (f, at) => Try("", () => { x.Art = x.Own = Pic.Load(f[0]); Touch(); entries.Refresh(); ShowSeries(); }));

            // 3D model and size
            turn = new AutoSlider("Turn", 0, res, v => Math.Round(v) + "\u00B0"); turn.Range(-180, 180, 0);
            turn.Changed = () => { Item.Turn = turn.Value ?? 0; Touch(); preview.Show(Item); ShowSize(); preview.TurnTo(0, false); };
            Get<StackPanel>("TurnRow").Children.Add(turn);
            Get<Button>("Front").Content = Shape3D.FrontText; Txt("FrontHint").Text = Shape3D.FrontHint;
            Get<Button>("Front").Click += (s, e) =>
            {
                double now = Shape3D.Front(Item.Turn, preview.Seen); bool same = now == Item.Turn;
                if (!same) { Item.Turn = now; turn.Set(now == 0 ? (double?)null : now); Touch(); preview.Show(Item); ShowSize(); }
                NoSide(); preview.TurnTo(0, same); Say(same ? Shape3D.FrontSame : Shape3D.FrontSet, true);
            };
            entries.Front = x =>
            {
                if (preview.Side != First) { Side(First); ShowSeries(); preview.TurnTo(0); return; }
                double now = Shape3D.Front(x.Turn, preview.Seen); bool same = now == x.Turn;
                if (!same) { x.Turn = now; x.Portrait(); Touch(); entries.Refresh(); ShowSeries(); }
                preview.TurnTo(0, same); Say(same ? Shape3D.FrontSame : Shape3D.FrontSet, true);
            };
            Get<Button>("Tip").Click += (s, e) => { Item.Tilt = Shape3D.Tipped(Item.Tilt); Touch(); preview.Show(Item); ShowSize(); };
            height = new AutoSlider("Height", 77, res, v => Math.Round(v) + " cm", 100, 1);
            height.Changed = () => { Item.Height = height.Value / 100; Touch(); ShowSize(); };
            Get<StackPanel>("SizeRow").Children.Add(height);
            look = new AutoSlider("Adds to the look", 1, res, v => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), 5, .1);
            look.Changed = () => { Item.Look = look.Value == null ? null : (double?)Math.Round(look.Value.Value, 1); Touch(); };
            Get<StackPanel>("LookRow").Children.Add(look);
            Get<Button>("ShapeChoose").Click += (s, e) =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a 3D model", Filter = Shape3D.Filter };
                if (d.ShowDialog(this) == true) SetShape(d.FileName);
            };
            Get<Button>("ShapeRemove").Click += (s, e) => { Item.Shape = null; Touch(); ShowShape(); ShowPictures(); ShowSize(); };
            var shapeDrop = Get<Border>("ShapeDrop");
            shapeDrop.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; shapeDrop.Background = Ui.Pink; e.Handled = true; };
            shapeDrop.DragLeave += (s, e) => shapeDrop.Background = Ui.Panel;
            shapeDrop.Drop += (s, e) => { shapeDrop.Background = Ui.Panel; if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) SetShape(f.FirstOrDefault(Shape3D.IsModel) ?? f[0]); };

            Get<Button>("AddPages").Click += (s, e) =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose one or more pictures", Filter = PictureFilter, Multiselect = true };
                if (d.ShowDialog(this) == true) AddPages(d.FileNames);
            };
            var drop = Get<Border>("PagesDrop");
            drop.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; drop.Background = Ui.Pink; e.Handled = true; };
            drop.DragLeave += (s, e) => drop.Background = Ui.Panel;
            drop.Drop += (s, e) => { drop.Background = Ui.Panel; if (e.Data.GetData(DataFormats.FileDrop) is string[] f) AddPages(f); };

            // details
            Bind("TitleBox", v => Item.Title = v.Trim()); Bind("IdBox", v => { Item.Id = v; Error("IdError", null); }); Bind("TitleJaBox", v => Item.TitleJa = v.Trim()); Bind("CircleBox", v => Item.Circle = v.Trim()); Bind("SeriesBoxText", v => Item.Series = v.Trim());
            Bind("RetailBox", v => Item.Retail = Yen(v)); Bind("WholesaleBox", v => Item.Wholesale = Yen(v)); Bind("DayBox", v => Item.FromDay = Yen(v) > 1 ? Yen(v) : null);
            Bind("RushDaysBox", v => { Item.Events.RushDays = Yen(v); ShowEvents(); }); Bind("SaleDayBox", v => { Item.Events.SaleDay = Yen(v); ShowEvents(); }); Bind("SaleDaysBox", v => { Item.Events.SaleDays = Yen(v); ShowEvents(); }); Bind("SaleOffBox", v => { Item.Events.SaleOff = Yen(v); ShowEvents(); }); Bind("SaleEveryBox", v => { Item.Events.SaleEvery = Yen(v); ShowEvents(); });
            for (int i = 0; i < SaleEvents.Rushes.GetLength(0); i++) { string k = SaleEvents.Rushes[i, 0]; var r = new RadioButton { Content = SaleEvents.Rushes[i, 1], Style = (Style)res["Chip"], GroupName = "rush", Tag = k }; r.Checked += (s, e) => { if (filling) return; Item.Events.Rush = k; Touch(); ShowEvents(); }; Get<WrapPanel>("Rushes").Children.Add(r); }
            Get<Button>("ShrinkPictures").Click += (s, e) =>
            {
                if (!LeaveItem()) return;
                var w = new SlimWindow(this, res); w.ShowDialog();
                if (!w.Changed) return;
                RefreshList(); if (Item.Dir != null && Directory.Exists(Item.Dir)) Open(ItemMaker.Item.Load(Item.Dir, true));
            };
            Get<Button>("Stories").Click += (s, e) => OpenStories();
            Get<Button>("ShopMusic").Click += (s, e) => new MusicWindow(this, res).ShowDialog();
            foreach (string n in new[] { "RetailBox", "WholesaleBox", "DayBox" })
            {
                Box(n).PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
                DataObject.AddPastingHandler(Box(n), (s, e) =>
                {
                    string digits = Regex.Replace(e.DataObject.GetData(DataFormats.UnicodeText) as string ?? "", "[^0-9]", "");
                    if (digits.Length == 0) e.CancelCommand(); else e.DataObject = new DataObject(DataFormats.UnicodeText, digits);
                });
            }
            for (int i = 0; i < 6; i++)
            {
                int heat = i;
                var r = new RadioButton { Content = Rules.Ratings[i], Style = (Style)res["Chip"], GroupName = "rating" };
                r.Checked += (s, e) => { if (filling) return; Item.Heat = heat; Touch(); ShowNumbers(); };
                Get<WrapPanel>("Ratings").Children.Add(r);
            }
            Get<Button>("AddTag").Click += (s, e) => AddTag();
            Box("TagBox").KeyDown += (s, e) => { if (e.Key == Key.Enter) { AddTag(); e.Handled = true; } };

            // more
            hype = new AutoSlider("Popularity", 50, res); quality = new AutoSlider("Quality", 50, res);
            hype.Changed = () => { Item.Hype = hype.Value / 100; Touch(); }; quality.Changed = () => { Item.Quality = (int?)quality.Value; Touch(); };
            Get<StackPanel>("Sliders").Children.Add(hype); Get<StackPanel>("Sliders").Children.Add(quality);
            for (int i = 0; i < Rules.Customers.GetLength(0); i++)
            {
                string key = Rules.Customers[i, 0];
                var a = new AutoSlider(Rules.Customers[i, 1], 50, res);
                a.Changed = () => { if (a.Value == null) Item.Appeal.Remove(key); else Item.Appeal[key] = a.Value.Value / 100; Touch(); };
                appeal.Add(a); Get<StackPanel>("AppealRows").Children.Add(a);
            }
            Get<Button>("More").Click += (s, e) => ShowMore(Get<StackPanel>("MoreBox").Visibility != Visibility.Visible);

            // preview
            Get<Grid>("Stage").Children.Add(preview);
            foreach (string n in new[] { "Front", "Spine", "Back", "In its pack", "Prize", "Machine card", "Card", "Pack", "Box" })
            {
                var r = new RadioButton { Content = n, Style = (Style)res["Chip"], GroupName = "side", Tag = n, Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(12, 4, 12, 4) };
                r.Click += (s, e) =>
                {
                    if (Item.Format.IsSet) { preview.Side = n; ShowSeries(); preview.TurnTo(n == "Box" ? -24 : 0); return; }
                    bool pack = n == "In its pack";
                    if (preview.Packed != pack) { preview.Packed = pack; preview.Show(Item); }
                    preview.TurnTo(pack ? -24 : n == "Front" ? 0 : n == "Back" ? 180 : Item.Format.SpineOnRight ? -90 : 90);
                };
                Get<StackPanel>("Sides").Children.Add(r);
            }
            preview.Turned = NoSide;

            // items
            var list = Get<ListBox>("List");
            list.SelectionChanged += (s, e) =>
            {
                if (picking || !(list.SelectedItem is ListBoxItem li)) return;
                if (!(li.Tag is string dir)) return;
                if (dir != Item.Dir && !LeaveItem()) { SelectCurrent(); return; }
                if (dir != Item.Dir) Open(ItemMaker.Item.Load(dir, true));
            };
            Get<Button>("Save").Click += (s, e) => Save();
            Updates.Load(ItemsDir);
            var asks = Get<CheckBox>("CheckUpdates"); asks.IsChecked = Updates.On;
            asks.Click += (s, e) => Updates.On = asks.IsChecked == true;
            Get<Button>("GetUpdate").Click += (s, e) => { try { Process.Start(new ProcessStartInfo(Updates.Page) { UseShellExecute = true }); } catch (Exception) { } };
            Get<Button>("InstallUpdate").Click += (s, e) => Updates.Install();
            var news = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            news.Tick += (s, e) => { bool any = Updates.Newer != null; Get<Border>("Update").Visibility = any ? Visibility.Visible : Visibility.Collapsed; if (any) Txt("UpdateText").Text = Updates.Text; Get<Button>("InstallUpdate").Visibility = Updates.CanInstall ? Visibility.Visible : Visibility.Collapsed; };
            news.Start(); Closed += (s, e) => news.Stop();
            Get<Button>("ExportItems").Click += (s, e) => { if (LeaveItem()) new ExportWindow(this, res, ItemFolders.All().Select(d => ItemMaker.Item.Load(d, false)).ToList(), Item.Dir).ShowDialog(); };
            Get<Button>("ImportItems").Click += (s, e) =>
            {
                if (!LeaveItem()) return;
                var w = new ImportWindow(this, res); w.ShowDialog();
                if (w.Added.Count == 0) return;
                RefreshList(); Open(w.Added.Count == 1 ? ItemMaker.Item.Load(w.Added[0], true) : Item.Dir != null && Directory.Exists(Item.Dir) ? ItemMaker.Item.Load(Item.Dir, true) : new Item());
                Say((w.Added.Count == 1 ? "1 item was added." : w.Added.Count + " items were added.") + " Open Order stock on the shop PC and press Custom to see " + (w.Added.Count == 1 ? "it." : "them."), true);
            };
            Get<Button>("NewPack").Click += (s, e) => EditFolder(null, true);
            Get<Button>("Move").Click += (s, e) => { if (LeaveItem() && Item.Dir != null) new MoveWindow(this, res, Item, f => PutInto(Item.Dir, f)).ShowDialog(); };
            DragItems(list);
            Get<Button>("OpenFolder").Click += (s, e) => Process.Start("explorer.exe", "\"" + ItemsDir + "\"");
            Get<Button>("Toggle").Click += (s, e) => Try("The item could not be switched. ", () =>
            {
                Item.Switch(!Item.On);
                Fill(); RefreshList();
                Say(Item.On ? "Switched on. Open Order stock on the shop PC and press Custom to see it." : "Switched off. It stays here, but the game will not load it.", true);
            });
            Get<Button>("Copy").Click += (s, e) => Duplicate();
            Get<Button>("Delete").Click += (s, e) => DeleteItem();
            PreviewKeyDown += (s, e) =>
            {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                if (e.Key == Key.S) { Save(); e.Handled = true; }
                if (e.Key == Key.N) { New(); e.Handled = true; }
            };
            Closing += (s, e) => { if (!LeaveItem()) e.Cancel = true; };

            RefreshList();
            Open(new Item());
        }

        // ---- the item on screen

        public void Open(Item it) { Item = it; if (it.Dir != null && Folds.Reveal(it.Dir)) Fold(); Dirty = false; Fill(); Say("", true); Get<ScrollViewer>("Scroll").ScrollToTop(); SelectCurrent(); preview.TurnTo(-24, false); }

        /// A new item where the one on screen is.
        public void New() => NewIn(Item?.Dir != null && ItemFolders.Under(Item.Dir) is string u && u.Length > 0 ? u : Folds.Other);

        private void Fill()
        {
            filling = true;
            foreach (RadioButton r in Get<UniformGrid>("Types").Children.Cast<RadioButton>().Concat(Get<UniformGrid>("Decor").Children.Cast<RadioButton>()).Concat(Get<UniformGrid>("SetTypes").Children.Cast<RadioButton>())) r.IsChecked = r.Tag is Format f && f.Id == Item.Format.Id;
            Box("SeriesBoxText").Text = Item.Series ?? ""; Box("SeriesBoxText").IsEnabled = Item.Series != null;
            look.Set(Item.Look); turn.Set(Item.Turn == 0 ? (double?)null : Item.Turn);
            Box("TitleBox").Text = Item.Title; Box("TitleJaBox").Text = Item.TitleJa; Box("CircleBox").Text = Item.Circle;
            Box("RetailBox").Text = Item.Retail?.ToString() ?? ""; Box("WholesaleBox").Text = Item.Wholesale?.ToString() ?? ""; Box("DayBox").Text = Item.FromDay?.ToString() ?? ""; Box("RushDaysBox").Text = Item.Events.RushDays?.ToString() ?? ""; Box("SaleDayBox").Text = Item.Events.SaleDay?.ToString() ?? ""; Box("SaleDaysBox").Text = Item.Events.SaleDays?.ToString() ?? ""; Box("SaleOffBox").Text = Item.Events.SaleOff?.ToString() ?? ""; Box("SaleEveryBox").Text = Item.Events.SaleEvery?.ToString() ?? "";
            foreach (RadioButton r in Get<WrapPanel>("Rushes").Children) r.IsChecked = (string)r.Tag == Item.Events.Rush; Box("TagBox").Text = "";
            ((RadioButton)Get<WrapPanel>("Ratings").Children[Item.Format.Id == Sets.Cards ? Math.Max(1, Item.Heat) : Item.Heat]).IsChecked = true;
            Box("CodeBox").Text = Item.Code; Box("IdBox").Text = Item.Id; IdHint();
            hype.Set(Item.Hype * 100); quality.Set(Item.Quality);
            for (int i = 0; i < appeal.Count; i++) appeal[i].Set(Item.Appeal.TryGetValue(Rules.Customers[i, 0], out double v) ? v * 100 : (double?)null);
            filling = false;
            ShowMore(Item.Hype != null || Item.Quality != null || Item.Appeal.Count > 0);
            Get<StackPanel>("Actions").Visibility = Item.Dir != null ? Visibility.Visible : Visibility.Hidden;
            Get<Button>("Toggle").Content = Item.On ? "Switch off" : "Switch on";
            string notice = Item.Problem != null ? "Part of this item could not be read: " + Item.Problem.TrimEnd('.') + ". Fill in what is missing and save to repair it."
                : !Item.On ? "This item is switched off, so the game does not load it."
                : Item.HasSkin ? "This item has its own skin.png, so in the shop the game uses that instead of the cover, back and spine here." : null;
            Get<Border>("Notice").Visibility = notice != null ? Visibility.Visible : Visibility.Collapsed;
            Txt("NoticeText").Text = notice ?? "";
            Box("CodeBox").Tag = "Automatic: " + Sets.CodeFor(Item.Title);
            Error("TitleError", null); Error("IdError", null); Error("CoverError", null); Error("ShapeError", null);
            Entry was = entries.Current;
            entries.Open();
            if (was != null && Item.Entries.Contains(was)) entries.Select(was);
            ShowTags(); ShowFormat();
        }

        private void Touch()
        {
            Dirty = true;
            if (Item.Format.IsSet) { later.Stop(); later.Start(); }
            if (Txt("Status").Text.Length > 0) Say("", true);
            Heading();
        }

        private void Heading()
        {
            Txt("Heading").Text = Item.Name;
            Title = (Dirty ? "\u2022 " : "") + Item.Name + " - Custom Item Maker";
            Txt("SumTitle").Text = Item.Title.Length > 0 ? Item.Title : "Untitled";
            Txt("SumCircle").Text = Item.Circle;
            Txt("SumCircle").Visibility = Item.Circle.Length > 0 && Item.Format.Decor == null && Item.Format.Id != Sets.Cards ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowFormat()
        {
            Format f = Item.Format;
            string[,] models = f.Id == "goods" ? Rules.GoodsModels : f.Id == "figure_loose" ? Rules.FigureModels : f.Id == Sets.Gacha ? Kinds : null;
            Get<StackPanel>("ModelRow").Visibility = models != null ? Visibility.Visible : Visibility.Collapsed;
            if (models != null)
            {
                bool was = filling; filling = true;
                Txt("ModelLabel").Text = f.Id == Sets.Gacha ? "What is in the capsules?" : f.Id == "goods" ? "What kind of goods?" : "Which model?";
                var box = Get<ComboBox>("Model");
                box.Items.Clear();
                for (int i = 0; i < models.GetLength(0); i++) box.Items.Add(new ComboBoxItem { Content = models[i, 1], Tag = models[i, 0] });
                var pick = box.Items.Cast<ComboBoxItem>().FirstOrDefault(c => (string)c.Tag == (Item.Format.Id == Sets.Gacha ? Item.Kind : Item.Format.Id == "figure_loose" && Item.OwnShape ? Rules.Own : Item.Model));
                if (pick == null) box.Items.Add(pick = new ComboBoxItem { Content = Item.Model, Tag = Item.Model });   // set by hand in item.json
                box.SelectedItem = pick;
                filling = was;
                ShowModelHint();
            }
            bool deco = f.Decor != null; ShowEvents();
            foreach (string n in new[] { "CircleCol", "TagsBox", "WholesaleCol" }) Get<StackPanel>(n).Visibility = deco || f.IsSet && (n != "CircleCol" || f.Id == Sets.Cards) ? Visibility.Collapsed : Visibility.Visible;
            Get<Button>("More").Visibility = deco || f.IsSet ? Visibility.Collapsed : Visibility.Visible;
            if (deco || f.IsSet) Get<StackPanel>("MoreBox").Visibility = Visibility.Collapsed; else ShowMore(Item.Hype != null || Item.Quality != null || Item.Appeal.Count > 0);
            foreach (string n in new[] { "RatingTitle", "Ratings" }) Get<FrameworkElement>(n).Visibility = f.IsSurface ? Visibility.Collapsed : Visibility.Visible;
            Get<StackPanel>("LookBox").Visibility = deco && !f.IsSurface ? Visibility.Visible : Visibility.Collapsed;
            if (deco) look.Range(0, 5, f.Decor.Appeal);
            Get<StackPanel>("SeriesBox").Visibility = !f.IsSet && (!deco || f.Id == "cutout") ? Visibility.Visible : Visibility.Collapsed;
            Txt("SeriesHint").Text = f.Id == "cutout" ? "Products with exactly the same series sell a little better near this cutout." : "Needed only if a cutout should help sell it: give both the same series.";
            Txt("RetailLabel").Text = f.Id == Sets.Cards ? "One pack, in yen" : deco ? "Price in yen" : "List price in yen";
            // the game counts every card pack as at least mild
            var rate = Get<WrapPanel>("Ratings").Children;
            rate[0].Visibility = f.Id == Sets.Cards ? Visibility.Collapsed : Visibility.Visible;
            { bool was = filling; filling = true; ((RadioButton)rate[f.Id == Sets.Cards ? Math.Max(1, Item.Heat) : Item.Heat]).IsChecked = true; filling = was; }
            Get<StackPanel>("SetBox").Visibility = f.IsSet ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("CodeCol").Visibility = f.Id == Sets.Cards ? Visibility.Visible : Visibility.Collapsed;
            Get<WrapPanel>("TurnPrices").Visibility = f.Id == Sets.Gacha ? Visibility.Visible : Visibility.Collapsed;
            Get<Grid>("PriceBoxes").Visibility = f.Id == Sets.Gacha ? Visibility.Collapsed : Visibility.Visible;
            { bool was = filling; filling = true; foreach (RadioButton r in Get<WrapPanel>("TurnPrices").Children) r.IsChecked = (int)r.Tag == (Item.Retail ?? 300); filling = was; }
            System.Windows.Automation.AutomationProperties.SetName(Box("RetailBox"), Txt("RetailLabel").Text);
            height.Range(5, Item.MaxHeight * 100, Item.UsualHeight * 100);
            height.Set(Item.Height * 100);
            back.Visibility = f.Back ? Visibility.Visible : Visibility.Collapsed;
            spine.Visibility = f.Spine ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("PagesBox").Visibility = f.Pages != null ? Visibility.Visible : Visibility.Collapsed;
            foreach (RadioButton r in Get<StackPanel>("Sides").Children) r.Visibility = SideOfSet((string)r.Tag) != (f.IsSet ? f.Id : null) || (string)r.Tag == "Spine" && !f.HasSpine || (string)r.Tag == "In its pack" && !f.Silhouette || (string)r.Tag == "Back" && deco && f.Decor.Mount != "floor" && f.Decor.Mount != "ceiling" ? Visibility.Collapsed : Visibility.Visible;
            NoSide();
            preview.Packed = false; preview.Side = First;
            ShowShape(); ShowPages(); ShowPictures(); ShowNumbers();
        }

        private static readonly string[,] Kinds = KindNames();
        private static string[,] KindNames() { var k = new string[5, 2]; for (int i = 0; i < 5; i++) { k[i, 0] = Sets.Kinds[i, 0]; k[i, 1] = Sets.Kinds[i, 1]; } return k; }
        private static string SideOfSet(string side) => side == "Prize" || side == "Machine card" ? Sets.Gacha : side == "Card" || side == "Pack" || side == "Box" ? Sets.Cards : null;
        private string First => Item.Format.Id == Sets.Cards ? "Card" : "Prize";
        private void Side(string name) { preview.Side = name; foreach (RadioButton r in Get<StackPanel>("Sides").Children) r.IsChecked = Item.Format.IsSet && (string)r.Tag == name; }
        private void ShowSeries() { preview.Entry = entries.Current; preview.Show(Item); }
        public void AddEntries(IEnumerable<string> files, PictureUse use = null) => entries.Add(files, use);
        internal EntryEditor Entries => entries;

        /// Release rush and sale of this item.
        private void ShowEvents()
        {
            Get<FrameworkElement>("EventsBox").Visibility = SaleEvents.For(Item.Format) ? Visibility.Visible : Visibility.Collapsed;
            Get<FrameworkElement>("RushLong").Visibility = Item.Events.Rush.Length > 0 ? Visibility.Visible : Visibility.Collapsed; Get<FrameworkElement>("SaleMore").Visibility = Item.Events.SaleDay != null ? Visibility.Visible : Visibility.Collapsed;
            Txt("EventsHint").Text = Item.Events.Any ? Item.Events.Words : "Days on which more customers want it. A sale also makes it cheaper for you to order. Your own shelf prices stay as you set them.";
        }
        private void ShowModelHint()
        {
            string t = Item.Format.Id == Sets.Gacha ? (Sets.Big(Item.Kind) ? "They come in large 65 mm capsules, 50 to a machine." : "They come in 50 mm capsules, 80 to a machine.") : Item.Format.Id == "figure_loose"
                ? Item.OwnShape ? "Your model stands on the shelf. You can also order it and sell it like any other figure." : (Item.Model == "" ? "A flat card figure with your picture on it." : "The shop shows the game's own 3D figure. Your cover is used on the order site and in menus.")
                : Item.Model == "" ? "A pack on a hook, with your picture on the front."
                : Item.Format.CardShape > 0 ? "It hangs in a clear bag with a printed card on top." : "Your picture is printed on the game's own model. The preview shows it as a plain pack.";
            Txt("ModelHint").Text = t;
        }

        private PictureWork drawing;
        private void OpenStories() { drawing = drawing ?? new PictureWork(ComfySettings.Load(ItemsDir), ItemsDir); var w = new StoryWindow(this, res, drawing); w.ShowDialog(); if (w.Opens != null && LeaveItem()) Try("The item could not be opened. ", () => { Item it = w.Opens(); Open(it); if (it.Dir == null) { Touch(); Say(w.Tells, true); } }); }
        private void Draw(List<PictureUse> uses, Pic cut, bool many, Action<string[], int> use, int first = 0, Window over = null)
        {
            drawing = drawing ?? new PictureWork(ComfySettings.Load(ItemsDir), ItemsDir);
            var w = new PictureWindow(over ?? this, res, drawing, uses, cut, many, first);
            if (w.ShowDialog() == true) use(w.Chosen, w.At);
        }

        // ---- the picture editor, and pictures seen large

        private void PicturesChanged() { Touch(); ShowPictures(); if (Item.Format.IsSet) Side(Item.Format.Id == Sets.Cards ? "Pack" : "Machine card"); else NoSide(); }
        public void EditPictures(string side) => Edit(new ArtSession(Item, side), PicturesChanged);
        /// Which part of a picture shows. What was put on it stays where it is.
        private void CropPicture(ArtSession s, Action after)
        {
            if (!s.CanCrop) return;
            var c = new CropWindow(this, res, s.Art); if (c.ShowDialog() != true) return;
            Try("The picture could not be finished. ", () => { s.Side.Art = c.Art; s.Side.Touched = true; s.Finish(); after(); });
        }
        private void Edit(ArtSession s, Action after)
        {
            var w = new EditorWindow(this, res, s); w.Make = (use, many, then) => Draw(new List<PictureUse> { use }, null, many, (f, at) => then(f), 0, w);
            if (w.ShowDialog() != true) return;
            Pic was = Item.Cover;
            Try("The picture could not be finished. ", () =>
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try
                {
                    s.Finish();
                    if (Item.Format.Silhouette && Item.Cover != null) try { var c = Item.Cover.Charm; } catch (Exception ex) { Item.Cover = was; throw new Exception(ex.Message + "."); }
                }
                finally { Mouse.OverrideCursor = null; }
                after();
            });
        }
        private void Enlarge(string side)
        {
            var all = new List<ZoomWindow.Shot>(); int at = 0;
            foreach (var x in new[] { ("cover", cover.Label, Item.Cover), ("spine", spine.Label, Item.Spine), ("back", back.Label, Item.Back) }) if (x.Item3 != null) { if (x.Item1 == side) at = all.Count; all.Add(new ZoomWindow.Shot(x.Item2, x.Item3)); }
            new ZoomWindow(this, res, all, at).ShowDialog();
        }

        private void ShowPictures()
        {
            Format f = Item.Format;
            cover.CanCrop = Item.Cover != null && new ArtSession(Item, "cover").CanCrop; back.CanCrop = Item.Back?.Edit == null || Item.Back.Edit.Base != null; spine.CanCrop = (Item.Spine ?? Item.Usual) != null && (Item.Spine?.Edit == null || Item.Spine.Edit.Base != null);
            Get<Button>("CutPicture").Visibility = Item.Cover != null && PictureUse.Cover(Item).Cut ? Visibility.Visible : Visibility.Collapsed;
            if (f.IsSet)
            {
                bool cards = f.Id == Sets.Cards;
                Txt("PicturesTitle").Text = cards ? "Pack and box" : "Machine card";
                cover.Rename(cards ? "Pack picture" : "Banner picture", cards ? "Taken from your rarest card. Drop another picture here to use that" : "Made from your prizes. Drop a wide picture here to use that");
                if (cards)
                {
                    cover.Show(Item.Cover, 236 * 832 / 1324.0, 236); spine.Rename("Box", "Made from the pack picture");
                    double wide = Item.Spine != null && Item.Spine.Image.PixelWidth >= Item.Spine.Image.PixelHeight * 1.2 ? 1580 / 960.0 : f.SideShape; spine.Show(Item.Spine, (165 * wide), 165, Item.Usual);
                }
                else cover.Show(Item.Cover, 400, 400 * 352 / 1024.0);
                Txt("CoverHint").Text = cards ? "The pack picture is printed on the booster pack, with your title over it. Best size: 832 x 1324. The box shows its upper part. Press Crop under Box to choose another part, or give it a picture of its own: 790 x 960 beside the title, or 1580 x 960 for all of the front." : "The card behind the machine's window. It also shows your title, the prizes and the price. Best size: 1024 x 352.";
                Error("CoverError", null);
                if (cards)
                {
                    // the back of the cards: a picture kept as back.png in the item's folder
                    back.Visibility = Visibility.Visible; back.Rename("Card back", Item.Back == null ? "Shown on the back of every card. Drop a picture here, or click to choose" : "Click to choose another picture");
                    back.Show(Item.Back, 119, 166);
                    if (Item.Back == null) Txt("CoverHint").Text += " Your cards wear the game's own back until you add a card back. Best size: 756 x 1056.";
                }
                else back.Visibility = Visibility.Collapsed;
                foreach (RadioButton r in Get<StackPanel>("Sides").Children) if ((string)r.Tag == "Back") r.Visibility = cards && Item.Back != null ? Visibility.Visible : Visibility.Collapsed;
                Side(preview.Side == "Back" && Item.Back == null ? First : preview.Side ?? First);
                ShowSeries(); ShowSize();
                return;
            }
            double h = 236, w = h * f.W / f.H, bh = 150;
            bool deco = f.Decor != null, shape = Item.UsesShape, key = f.Silhouette;
            if (key && Item.Cover != null)
                try { var c = Item.Cover.Charm; }
                catch (Exception ex) { Item.Cover = null; Error("CoverError", "That picture cannot be used: " + ex.Message + "."); }
            Txt("PicturesTitle").Text = deco || key ? "Picture" : "Pictures";
            cover.Rename(deco || key ? "Picture" : "Cover", shape ? "Made from your model. Drop a picture here to use that instead" : key ? "Drop a PNG with a transparent background here, or click to choose" : deco ? "Drop your picture here, or click to choose" : "Drop your cover here, or click to choose");
            if (deco || key)
            {
                // Decorations take the shape of their picture.
                double shown = Item.Cover != null ? (double)Item.Cover.Image.PixelWidth / Item.Cover.Image.PixelHeight : shape || key ? 1 : .707;
                h = Math.Min(236, 380 / shown); w = h * shown;
                cover.Show(Item.Cover, w, h);
                if (Item.PictureReady) Error("CoverError", null);
                bool solid = Item.Cover != null && Item.Cover.Outline.X.Length == 4;
                Txt("CoverHint").Text = key ? (f.Id == "acrylic_stand" ? StandHint() : KeyHint()) : shape ? "This is what the store shows. PNG or JPG."
                    : f.Id == "cutout" ? (solid ? "This picture has no see-through background, so the cutout is a plain rectangle. For a cut shape, use a PNG with a transparent background." : "Use a PNG with a transparent background. It is cut out around the edge, with a thin white border.")
                    : f.Id == "floor_sticker" ? "Any shape. A PNG with a transparent background is cut out around its edge."
                    : f.IsSurface ? Facts.SurfaceHint(Item) : "Any shape, nothing is cut off. PNG or JPG, about 1000 x 1414 for a normal poster.";
                preview.Show(Item);
                ShowSize();
                return;
            }
            cover.Show(Item.Cover, w, h);
            spine.Visibility = f.Spine ? Visibility.Visible : Visibility.Collapsed;
            spine.Rename(f.SideName, f.CardShape > 0 ? "Made from the title" : f.Boxed ? "Made from the cover" : ""); back.Rename(f.BackName, f.BackShape > 0 ? "Like the front" : "Made from the cover");
            double cw = 190; if (f.BackShape > 0) { h *= cw / w; w = cw; cover.Show(Item.Cover, w, h); }
            if (f.BackShape > 0) back.Show(Item.Back, cw, cw / f.BackShape); else back.Show(Item.Back, bh * f.W / f.H, bh);
            if (f.Boxed) { cover.Show(Item.Cover, (h * PictureUse.Cover(Item).Aspect), h); spine.Show(Item.Spine, (bh * f.SideShape), bh, Item.Cover); } else if (f.CardShape > 0) spine.Show(Item.Spine, cw, cw / f.CardShape); else spine.Show(Item.Spine, Item.Spine != null ? bh * f.D / f.H : Math.Max(26, bh * f.D / f.H), bh);
            if (shape && Item.PictureReady) Error("CoverError", null);
            string hint = shape ? "The cover is what the order site and menus show." : "Best size: " + f.CoverHint + " or the same shape. PNG or JPG. You can drop files straight onto the boxes.";
            if (Item.Cover != null)
            {
                double a = (double)Item.Cover.Image.PixelWidth / Item.Cover.Image.PixelHeight / (f.W / f.H);
                if (f.Id == "dakimakura") hint = "The full pillow, " + f.CoverHint + ", is used on display stands. " + (Item.Spine == null ? "The box shows its upper part. Press Crop under Box to choose another part, or give it a picture of its own." : "The box has a picture of its own.");
                else if (a > 1.12) hint = "Your cover is wider than a " + f.Word + ", so its sides are cut off as shown. Best size: " + f.CoverHint + ".";
                else if (a < .88) hint = "Your cover is taller than a " + f.Word + ", so its top and bottom are cut off as shown. Best size: " + f.CoverHint + ".";
                Error("CoverError", null);
            }
            if (f.CardShape > 0) hint += " The cover is printed on the product itself. The card at the top of the bag has its own picture."; else if (f.HasSpine && Item.Spine == null) hint += " An empty spine is filled from the cover.";
            Txt("CoverHint").Text = hint;
            preview.Show(Item);
            ShowSize();
        }

        private string KeyHint()
        {
            if (Item.Cover == null) return "The charm is cut out around your picture, in clear acrylic with a thin white border. Your title goes on the card of its pack.";
            Charm c = Item.Cover.Charm;
            string size = " The charm is " + Math.Round(c.Width * 100, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " x " + Math.Round(c.Height * 100, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " cm.";
            return (c.Solid ? "This picture has no see-through background, so the charm is a plain rectangle. For a cut shape, use a PNG with a transparent background."
                : c.Dropped ? "Some parts were too far from the rest to hold on to, so they were left out. Move them closer in your picture to keep them."
                : "Cut out around your picture, in clear acrylic with a thin white border.") + size;
        }

        private string StandHint()
        {
            if (Item.Cover == null) return "The stand is cut out around your picture, in clear acrylic on a base. Your title goes on the header card of its pack.";
            Charm c = Item.Cover.StandCharm; string N(double v) => Math.Round(v * 100, 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            double h = .0864, w = h * c.Width / Math.Max(.001, c.Height);
            return (c.Solid ? "This picture has no see-through background, so the stand is a plain rectangle. For a cut shape, use a PNG with a transparent background."
                : c.Dropped ? "Some parts were too far from the rest to hold on to, so they were left out. Move them closer in your picture to keep them."
                : "Cut out around your picture, in clear acrylic on a base, with a thin white border.") + " The stand is " + N(w) + " x " + N(h) + " cm.";
        }

        private void ShowShape()
        {
            Get<StackPanel>("ShapeBox").Visibility = Item.UsesShape ? Visibility.Visible : Visibility.Collapsed;
            Shape3D s = Item.Shape;
            Txt("ShapeName").Text = s == null ? "Drop your 3D model here" : s.Name;
            int n = s == null ? 0 : s.File.Triangles;
            Txt("ShapeInfo").Text = s == null ? "GLB works best. VRM, glTF, OBJ and STL work too."
                : n.ToString("N0") + " triangles." + (n > 150000 ? " That is a lot for one object. If the game slows down, use a simpler version." : "") + (s.File.Note != null ? " " + s.File.Note : "");
            Get<Button>("ShapeChoose").Content = s == null ? "Choose a file" : "Replace";
            Get<Button>("ShapeRemove").Visibility = Txt("ShapeInfo").Visibility = Visibility.Visible;
            if (s == null) Get<Button>("ShapeRemove").Visibility = Visibility.Collapsed; else Error("ShapeError", null);
            Get<DockPanel>("FrontRow").Visibility = Get<DockPanel>("ShapeTurn").Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
        }

        public void SetShape(string path)
        {
            Try("", () =>
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try { Item.Shape = Shape3D.Load(path); }
                finally { Mouse.OverrideCursor = null; }
                Item.Turn = Item.Tilt = 0; turn.Set(null);
                Touch(); ShowShape(); ShowPictures(); ShowNumbers(); NoSide(); preview.TurnTo(-24);
            });
        }

        private static string Cm(double m) => Math.Max(1, Math.Round(m * 100)) + " cm";

        private void ShowSize()
        {
            bool on = Item.Format.Decor != null || Item.UsesShape;
            Get<StackPanel>("SizeBox").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (!on) return;
            double[] s = Item.Size();
            double wanted = Math.Min(Item.MaxHeight, Item.Height ?? Item.UsualHeight);
            Txt("SizeHint").Text = s == null ? "" : Item.Format.IsSurface ? Facts.Repeats(Item, s) : (Item.Format.Id == "floor_sticker" ? Cm(s[1]) + " long and " + Cm(s[0]) + " wide" : Cm(s[1]) + " tall and " + Cm(s[0]) + " wide") + (Item.UsesShape ? ", " + Cm(s[2]) + " deep" : "") + "."
                + (s[1] < wanted - .005 ? " It is so wide that it was made smaller to fit." : Item.Format.Id == "cutout" ? " An adult is about 170 cm." : "");
            Txt("SizeHint").Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
            ShowNumbers();
        }

        private void SetPicture(string path, string side, Action<Pic> set, double angle) => Try("", () => { Pic p = PictureUse.Fit(Item, side, Pic.Load(path)); SetPicture(p, set, angle); if (PictureUse.Told(new[] { p }) is string t) Say(t, true); });
        private void SetPicture(Pic p, Action<Pic> set, double angle)
        {
            if (Item.Format.IsSet) { set(p); Side(Item.Format.Boxed && p == Item.Spine ? "Box" : Item.Format.Id == Sets.Cards ? (Item.Back == p ? "Back" : "Pack") : "Machine card"); Touch(); ShowPictures(); preview.TurnTo(0); return; }
            if (Item.Format.Silhouette)
                try { var c = p.Charm; }
                catch (Exception ex) { throw new Exception("That picture cannot be used: " + ex.Message + "."); }
            set(p); Touch(); ShowPictures(); NoSide(); preview.TurnTo(angle);
        }
        public void SetCover(string p) => cover.Chosen(p);
        public void SetBack(string p) => back.Chosen(p);
        public void SetSpine(string p) => spine.Chosen(p);

        public void AddPages(IEnumerable<string> files)
        {
            var failed = new List<string>();
            foreach (string f in ItemMaker.Item.Sorted(files.SelectMany(x => Directory.Exists(x) ? Directory.GetFiles(x) : new[] { x }).Where(Pic.IsPicture)))
            {
                try { Item.Pages.Add(PictureUse.Pages(Item).Fit(Pic.Load(f))); Item.PagesChanged = true; }
                catch (Exception) { failed.Add(System.IO.Path.GetFileName(f)); }
            }
            Touch(); ShowPages();
            string told = PictureUse.Told(Item.Pages);
            if (failed.Count > 0) Say("These could not be read and were left out: " + string.Join(", ", failed), false); else if (told != null) Say(told, true);
        }

        private PageList Pages => new PageList(Item);
        private void ShowPages()
        {
            PageList list = Pages;
            var wrap = Get<WrapPanel>("Pages");
            wrap.Children.Clear();
            string kind = Item.Format.Pages ?? "Pages";
            Txt("PagesTitle").Text = kind + (Item.Pages.Count > 0 ? " (" + Item.Pages.Count + ")" : "");
            Txt("PagesEmpty").Text = kind == "Pages" ? "Optional. Drop the pages here in one go, and they are put in order by file name." : "Optional. Drop screenshots here, and they are put in order by file name.";
            Txt("PagesEmpty").Visibility = Item.Pages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Get<CheckBox>("FullPages").IsChecked = Item.FullPages; Get<CheckBox>("FullPages").Visibility = list.Book ? Visibility.Visible : Visibility.Collapsed;
            Get<FrameworkElement>("PagesTools").Visibility = list.Book ? Visibility.Visible : Visibility.Collapsed;
            Get<FrameworkElement>("PagesLook").Visibility = list.Book && Item.Pages.Count > 0 ? Visibility.Visible : Visibility.Collapsed; Get<Button>("ReadBook").Visibility = Item.Pages.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Txt("PagesApartText").Text = list.Book ? list.Warning : ""; Get<FrameworkElement>("PagesApart").Visibility = Txt("PagesApartText").Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < Item.Pages.Count; i += list.Long(i))
            {
                int n = i; bool two = list.Two(n); string which = two ? "pages " + (n + 1) + " and " + (n + 2) : "page " + (n + 1);
                Pic p = Item.Pages[i];
                var sp = new StackPanel { Margin = new Thickness(0, 0, 9, 10), Width = two ? 164 : 116 };
                FrameworkElement pic = new Image { Source = p.Image, Stretch = Stretch.Uniform };
                if (two) { var pair = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; foreach (Pic h in new[] { Item.Pages[n + 1], p }) pair.Children.Add(new Image { Source = h.Image, Height = 112, Stretch = Stretch.Uniform }); pic = pair; }
                RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
                var see = new Button { Height = 112, Content = pic, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Brushes.Transparent, ToolTip = "See it large" };
                AutomationProperties.SetName(see, "See " + which + " large");
                see.Click += (s, e) => { var all = list.Views(); new ZoomWindow(this, res, all.Select(v => new ZoomWindow.Shot(v.Name, v.Pic)).ToList(), all.FindIndex(v => v.At == n)).ShowDialog(); };
                sp.Children.Add(see);
                if (list.Book) sp.Children.Add(new TextBlock { Text = two ? (n + 1) + " and " + (n + 2) : (n + 1).ToString(), FontSize = 12, Foreground = Ui.Soft, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
                row.Children.Add(PageButton("M5,0 L0,5 L5,10", "Move " + which + " earlier", n > 0, () => Move(n, -1)));
                row.Children.Add(PageButton("M0,10 L1,7 L8,0 L10,2 L3,9 Z", (list.Book ? "Panels, bubbles and text on " : "Put text on ") + which, true, () => Edit(Pages.Open(n), PagesEdited)));
                row.Children.Add(PageButton("M0,0 L8,8 M8,0 L0,8", "Remove " + which, true, () => { Pages.Remove(n); PagesEdited(); }));
                row.Children.Add(PageButton("M0,0 L5,5 L0,10", "Move " + which + " later", n + list.Long(n) < Item.Pages.Count, () => Move(n, 1)));
                sp.Children.Add(row);
                wrap.Children.Add(sp);
            }
        }
        private Button PageButton(string icon, string name, bool on, Action act)
        {
            var b = new Button { Style = (Style)res["Tiny"], Content = Ui.Icon(icon, Ui.Brush("#2A1830"), 1.8), IsEnabled = on, ToolTip = name, Margin = new Thickness(1, 0, 1, 0) };
            AutomationProperties.SetName(b, name);
            b.Click += (s, e) => act();
            return b;
        }
        public void Move(int n, int by) { Pages.Move(n, by); PagesEdited(); }
        /// All of the book as the game shows it, with what was not saved yet.
        private void ReadBook() => new ZoomWindow(this, res, Reader.Views(Item).Select(v => new ZoomWindow.Shot(v.Name, v.Pic)).ToList(), 0, null, true).ShowDialog();
        /// Gives the pictures on all pages one look.
        internal async void ToneBook(string look)
        {
            if (toning) return; toning = true; IsEnabled = false; int all = Item.Pages.Count;
            try
            {
                foreach (int n in Pages.Tone(look)) { Say("Page " + Math.Min(all, n) + " of " + all, true); await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background); }
                Say(look.Length == 0 ? "All pages are in colour again." : "All pages are in black and white. The colours are kept, so you can go back at any time.", true);
            }
            catch (Exception e) { Say("The pages could not be changed. " + e.Message, false); }
            finally { toning = false; IsEnabled = true; PagesEdited(); }
        }
        private bool toning;
        private void PagesEdited() { Item.PagesChanged = true; Touch(); ShowPages(); }

        private void ShowTags()
        {
            var wrap = Get<WrapPanel>("Tags");
            wrap.Children.Clear();
            foreach (string t in Rules.Tags.Concat(Item.Tags.Where(x => !Rules.Tags.Contains(x))).ToList())
            {
                string tag = t;
                var b = new ToggleButton { Content = tag == "scifi" ? "sci-fi" : tag.Replace('_', ' '), IsChecked = Item.Tags.Contains(tag), Style = (Style)res["TagChip"] };
                b.Click += (s, e) => { if (b.IsChecked == true) Item.Tags.Add(tag); else Item.Tags.Remove(tag); Touch(); };
                wrap.Children.Add(b);
            }
        }
        private void AddTag()
        {
            foreach (string t in Box("TagBox").Text.Split(','))
            {
                string tag = Regex.Replace(t.Trim().ToLowerInvariant(), "\\s+", "-");
                if (tag == "sci-fi") tag = "scifi";
                if (tag == "slice-of-life") tag = "slice_of_life";
                if (tag.Length > 0 && !Item.Tags.Contains(tag)) { Item.Tags.Add(tag); Touch(); }
            }
            Box("TagBox").Text = "";
            ShowTags();
        }

        private static int? Yen(string v) => int.TryParse(v, out int n) && n > 0 ? n : (int?)null;

        private void ShowNumbers()
        {
            int autoRetail = Item.Format.Retail(Item.Heat), retail = Item.Retail ?? autoRetail, autoCost = Rules.Wholesale(retail, Item.Heat), cost = Item.Wholesale ?? autoCost, gain = retail - cost;
            Box("RetailBox").Tag = "Automatic: " + autoRetail.ToString("N0"); Box("WholesaleBox").Tag = "Automatic: " + autoCost.ToString("N0");
            Txt("PriceHint").Text = gain > 0 ? "You earn about \u00A5" + gain.ToString("N0") + " on every copy sold at list price. Prices drift a little with demand."
                : "At this price you lose money on every copy. Raise the list price or lower what you pay.";
            Txt("PriceHint").Foreground = gain > 0 ? Ui.Soft : Ui.Bad;
            Format f = Item.Format;
            if (f.Decor != null)
            {
                Txt("PriceHint").Text = f.IsSurface ? "You pay this once. Then it is yours for every room, and you can change back at any time." : "What one costs in the store. You get half of it back if you sell it.";
                Txt("PriceHint").Foreground = Ui.Soft;
            }
            if (f.Id == Sets.Gacha) Txt("PriceHint").Text = "What one turn of the machine costs. You pay half of that for each capsule, " + (Sets.Big(Item.Kind) ? 30 : 50) + " in a carton.";
            if (f.Id == Sets.Cards) Txt("PriceHint").Text = "You pay about half of this for a pack. A box of 20 costs customers a little less than 20 packs.";
            if (f.IsSet) Txt("PriceHint").Foreground = Ui.Soft;
            var g = Get<Grid>("Facts");
            g.Children.Clear(); g.RowDefinitions.Clear();
            string[,] rows = Facts.Of(Item);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var a = new TextBlock { Text = rows[i, 0], Foreground = Ui.Soft, FontSize = 13, Margin = new Thickness(0, 0, 0, 7) };
                var b = new TextBlock { Text = rows[i, 1], FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7) };
                Grid.SetRow(a, i); Grid.SetRow(b, i); Grid.SetColumn(b, 1);
                g.Children.Add(a); g.Children.Add(b);
            }
            Heading();
        }

        private void ShowMore(bool on)
        {
            Get<StackPanel>("MoreBox").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("More").Content = on ? "Hide more options" : "More options: popularity, quality, customers";
        }

        // ---- saving and the list

        public bool Save()
        {
            Error("TitleError", Item.Title.Length == 0 ? "Give your item a title." : null);
            string idWrong = Item.IdProblem();
            Error("IdError", idWrong);
            if (idWrong != null) { Say("Not saved yet. " + idWrong, false); Box("IdBox").Focus(); return false; }
            bool deco = Item.Format.Decor != null, noShape = Item.UsesShape && Item.Shape == null, noPicture = !Item.UsesShape && Item.Cover == null, noTitle = Item.Title.Length == 0;
            if (Item.Format.IsSet) return SaveSet(noTitle);
            bool plain = deco || Item.Format.Silhouette;
            string picture = plain ? "a picture" : "a cover";
            Error("ShapeError", noShape ? "Add a 3D model file." : null);
            Error("CoverError", noPicture ? (plain ? "Add a picture. There is nothing to show without one." : "Add a cover picture. The game cannot show the item without one.") : null);
            if (noShape || noPicture || noTitle)
            {
                Say("Not saved yet. It still needs " + string.Join(" and ", new[] { noShape ? "a 3D model" : null, noPicture ? picture : null, noTitle ? "a title" : null }.Where(x => x != null)) + ".", false);
                if (noShape) Get<StackPanel>("ShapeBox").BringIntoView(); else if (noPicture) cover.BringIntoView(); else Box("TitleBox").Focus();
                return false;
            }
            return Try("The item could not be saved. ", () =>
            {
                Item.Save(ItemsDir);
                Dirty = false;
                Fill(); RefreshList();
                Say(Item.On ? "Saved. Open Order stock on the shop PC and press Custom to see it." : "Saved. It is switched off, so the game will not load it yet.", true);
            });
        }

        private bool SaveSet(bool noTitle)
        {
            bool cards = Item.Format.Id == Sets.Cards;
            string one = cards ? "card" : "prize";
            int bare = Item.Entries.Count(e => e.Art == null && !(e.Shape != null && Item.Kind == "minifig"));
            string wrong = cards && Item.Entries.Count < Sets.MinCards ? "Add at least 5 cards. A pack holds 5 different ones." : Item.Entries.Count == 0 ? "Add at least one prize." : bare > 0 ? (bare == 1 ? "One " + one + " has no picture yet." : bare + " " + one + "s have no picture yet.") : null;
            Error("CoverError", null); Error("ShapeError", null);
            entries.Error(wrong);
            if (wrong != null || noTitle)
            {
                Say("Not saved yet. " + (wrong ?? "It still needs a title."), false);
                if (wrong != null) Get<StackPanel>("SetBox").BringIntoView(); else Box("TitleBox").Focus();
                return false;
            }
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                return Try("The item could not be saved. ", () =>
                {
                    Item.Save(ItemsDir);
                    Dirty = false;
                    Fill(); RefreshList();
                    Say(Item.On ? "Saved. Open Order stock on the shop PC and press Custom to see it." : "Saved. It is switched off, so the game will not load it yet.", true);
                });
            }
            finally { Mouse.OverrideCursor = null; }
        }

        private void Duplicate()
        {
            if (!LeaveItem()) return;
            Try("The item could not be duplicated. ", () =>
            {
                Item copy = ItemMaker.Item.Copy(Item.Dir);
                Open(copy);
                Touch();
                Say("This is a copy. It gets a folder when you save it.", true);
            });
        }

        private void DeleteItem()
        {
            if (Ask("Delete \u201C" + Item.Name + "\u201D?", Item.Format.Id == Sets.Cards ? "The set goes to the Recycle Bin. Its cards leave your binder and decks, and its packs and boxes your shop, the next time you load the save." : Item.Format.Id == Sets.Gacha ? "The series goes to the Recycle Bin. Machines loaded with it are empty the next time you load the save." : Item.Format.IsSurface ? "The item goes to the Recycle Bin. Rooms that wear it get their old look back the next time you load the save." : Item.Format.Decor != null ? "The item goes to the Recycle Bin. Any you have in your shop disappear the next time you load the save." : "The item goes to the Recycle Bin. Copies on your shop's shelves disappear the next time you load the save, and unopened boxes of it can no longer be used.", new[] { "Delete item" }) != 0) return;
            Try("The item could not be deleted. ", () =>
            {
                string name = Item.Name;
                ItemMaker.Item.Recycle(Item.Dir, true);
                RefreshList(); Open(new Item());
                Say(name + " was moved to the Recycle Bin.", true);
            });
        }

        /// True when the item on screen may be replaced: nothing to save, saved now, or given up.
        private bool LeaveItem()
        {
            if (!Dirty) return true;
            int a = Ask("Save your changes?", "\u201C" + Item.Name + "\u201D has changes that are not saved yet.", new[] { "Save", "Don't save" });
            if (a == 0) return Save();
            if (a == 1) { Dirty = false; return true; }
            return false;
        }

        private int drawn;
        public void RefreshList()
        {
            picking = true; int draw = ++drawn;
            var list = Get<ListBox>("List");
            list.Items.Clear(); heads.Clear(); var faults = new Dictionary<string, int>();
            List<Item> all = ItemFolders.All().Select(d => ItemMaker.Item.Load(d, false)).ToList();
            foreach (var part in Folds.Of(all))
            {
            string under = part.Key; int head = list.Items.Count;
            foreach (Item it in part.Value)
            {
                string dir = it.Dir; bool twin = it.On && all.Any(o => o != it && o.On && o.Id == it.Id);
                var row = new DockPanel { Opacity = it.On ? 1 : .6 };
                var thumb = new Border { Width = 34, Height = 46, CornerRadius = new CornerRadius(3), Background = Ui.Panel, Margin = new Thickness(0, 0, 10, 0) };
                bool there = Thumb(thumb, ItemMaker.Item.Find(dir, "cover") ?? ItemMaker.Item.Find(dir, "pack") ?? ItemMaker.Item.Find(dir, "header"), () => { if (draw == drawn) RefreshList(); });
                bool broken = twin || it.Problem != null || it.Format.IsSet && it.Entries.Count == 0 || !there && !it.Format.IsSet && !(it.Format.Id == "prop" && Shape3D.Find(dir) != null);
                if (broken) faults[under] = (faults.TryGetValue(under, out int f0) ? f0 : 0) + 1;
                row.Children.Add(thumb);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = it.Name, FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock { Text = twin ? "Same ID as another item" : broken ? "Needs fixing" : it.Format.Name + (it.On ? "" : ", off"), TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12, Foreground = broken ? Ui.Bad : Ui.Soft });
                row.Children.Add(text);
                var li = new ListBoxItem { Content = row, Tag = dir, DataContext = under, Margin = new Thickness(Folds.Depth(under) * 10, 0, 0, 0), ToolTip = under.Length > 0 ? it.Name + "\n" + under : it.Name };
                AutomationProperties.SetName(li, it.Name);
                list.Items.Add(li);
            }
            if (under.Length == 0) continue;
            string folder = under; int count = all.Count(i => Folds.In(i, folder));
            var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L5,5 L10,0"), Stroke = Ui.Berry, StrokeThickness = 2, Width = 12, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 10, 0), RenderTransformOrigin = new Point(.5, .5) };
            var words = new StackPanel(); words.Children.Add(new TextBlock { Text = Folds.Name(folder), FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }); words.Children.Add(new TextBlock { Text = "", FontSize = 12, Foreground = Ui.Soft });
            var line = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch }; line.Children.Add(arrow); line.Children.Add(words);
            var fold = new Button { Style = (Style)res["Link"], Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(6, 7, 6, 7), Foreground = Ui.Brush("#2A1830"), ToolTip = folder }; AutomationProperties.SetName(fold, Folds.Name(folder));
            fold.Click += (s, e) => { Folds.Turn(folder); Fold(); };
            var pen = new Button { Style = (Style)res["Tiny"], Content = Ui.Icon("M1,12 L1.7,9 L9.3,1.4 L11.6,3.7 L4,11.3 Z", Ui.Brush("#2A1830"), 1.6), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, ToolTip = "Rename, fill or remove this folder", Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(pen, "Change " + Folds.Name(folder)); pen.Click += (s, e) => EditFolder(folder);
            var plus = new Button { Style = (Style)res["Tiny"], Content = Ui.Icon("M6,1 V11 M1,6 H11", Ui.Brush("#2A1830"), 1.6), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, ToolTip = "New item in " + Folds.Name(folder), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(plus, "New item in " + Folds.Name(folder)); plus.Click += (s, e) => NewIn(folder);
            var bar = new DockPanel { Tag = folder, Background = Brushes.Transparent }; DockPanel.SetDock(pen, Dock.Right); DockPanel.SetDock(plus, Dock.Right); bool main = folder == Folds.Other || Folds.Depth(folder) == 1; if (folder != Folds.Other) bar.Children.Add(pen); if (!main) bar.Children.Add(plus);
            if (main) { var add = new Button { Style = (Style)res["Link"], Content = "+  New item", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 6, 8, 6) }; AutomationProperties.SetName(add, "New item in " + Folds.Name(folder)); add.Click += (s, e) => NewIn(folder); list.Items.Insert(head, new ListBoxItem { Content = add, Focusable = false, DataContext = folder, Margin = new Thickness(10, 0, 0, 0), Padding = new Thickness(0) }); } bar.Children.Add(fold);
            list.Items.Insert(head, new ListBoxItem { Content = bar, Focusable = false, DataContext = Folds.Outer(folder), Margin = new Thickness((Folds.Depth(folder) - 1) * 10, 4, 0, 0), Padding = new Thickness(0) });
            heads[folder] = (arrow, (TextBlock)words.Children[1], count);
            }
            foreach (var h in heads) h.Value.Item2.Text = Folds.About(h.Key, h.Value.Item3, faults.Where(f => (f.Key + "/").StartsWith(h.Key + "/", StringComparison.OrdinalIgnoreCase)).Sum(f => f.Value));
            Fold();
            Get<TextBlock>("ListEmpty").Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            picking = false;
            SelectCurrent();
        }

        /// An item that is just being made stays on screen, and goes into the new pack.
        private void EditFolder(string folder, bool pack = false, string start = "")
        {
            if (!(folder == null && Item.Dir == null) && !LeaveItem()) return;
            var w = new FolderWindow(this, res, ItemFolders.All().Select(d => ItemMaker.Item.Load(d, false)).ToList(), folder, pack, Arrange, start); string made = null; w.Made = f => made = f; w.ShowDialog();
            if (made != null && Item.Dir == null) { Item.Into = Folders.Full(made); Goes(); }
            if (w.Inner != null) EditFolder(null, false, w.Inner + "/");
        }
        private void Goes() => Say("The new item goes into \u201C" + Folds.Name(ItemFolders.Under(Path.Combine(Item.Into, "x")) is string u && u.Length > 0 ? u : Folds.Other) + "\u201D when you save it.", true);
        internal void NewIn(string folder) { if (LeaveItem()) { Open(new Item { Into = Folders.Full(folder) }); Box("TitleBox").Focus(); Get<ScrollViewer>("Scroll").ScrollToTop(); Goes(); } }

        /// Moves items and folders around. The open item goes along. Gives back what went wrong.
        private string Arrange(Func<string> act)
        {
            string wrong = null, done = null, was = Item.Dir; Folders.Begin(); Folds.Still = true;
            try { done = act(); } catch (Exception e) { wrong = e.Message; }
            if (was == null && Item.Into != null) Item.Into = Folders.Now(Item.Into);
            try { RefreshList(); if (was != null) Open(ItemMaker.Item.Load(Folders.Now(was), true)); else if (!Dirty) SelectCurrent(); } finally { Folds.Still = false; }
            Say(wrong ?? done, wrong == null); return wrong;
        }

        /// An item can be dragged onto a folder, or onto an item in one.
        private void DragItems(ListBox list)
        {
            const string kind = "CustomItems.Item"; Point from = default; string held = null; int went = 0;
            ListBoxItem At(object o) { var d = o as DependencyObject; while (d != null && !(d is ListBoxItem)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d as ListBoxItem; }
            void Mark(string folder) { foreach (ListBoxItem i in list.Items) if (i.Content is DockPanel p && p.Tag is string f) p.Background = f == folder ? Brushes.White : Brushes.Transparent; }
            string Target(DragEventArgs e) => !e.Data.GetDataPresent(kind) ? null : At(e.OriginalSource) is ListBoxItem i ? ((i.Content as DockPanel)?.Tag as string ?? i.DataContext as string ?? "") : "";
            list.PreviewMouseLeftButtonDown += (s, e) => { held = At(e.OriginalSource)?.Tag as string; from = e.GetPosition(list); };
            list.PreviewMouseMove += (s, e) =>
            {
                if (held == null || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { held = null; return; }
                Vector v = e.GetPosition(list) - from; if (Math.Abs(v.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(v.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                string dir = held; held = null; DragDrop.DoDragDrop(list, new DataObject(kind, dir), DragDropEffects.Move); Mark(null);
            };
            list.DragOver += (s, e) => { string f = Target(e); if (f == null) return; Mark(f); e.Effects = DragDropEffects.Move; e.Handled = true;
                // a long list goes on by itself at its top and bottom
                double y = e.GetPosition(list).Y; if (Environment.TickCount - went < 90 || y > 30 && y < list.ActualHeight - 30) return; went = Environment.TickCount;
                DependencyObject v = list; while (v != null && !(v is ScrollViewer)) v = VisualTreeHelper.GetChildrenCount(v) > 0 ? VisualTreeHelper.GetChild(v, 0) : null; if (v is ScrollViewer sv) { if (y <= 30) sv.LineUp(); else sv.LineDown(); } };
            list.DragLeave += (s, e) => Mark(null);
            list.Drop += (s, e) => { string f = Target(e); Mark(null); if (f == null) return; e.Handled = true; string dir = (string)e.Data.GetData(kind); Dispatcher.BeginInvoke((Action)(() => PutInto(dir, f))); };
        }
        internal void PutInto(string dir, string folder)
        {
            if (folder == Folds.Other) folder = "";
            bool open = dir == Item.Dir;   // saving it first can give its folder another name
            if (ItemFolders.Under(dir).Equals(folder, StringComparison.OrdinalIgnoreCase) || !LeaveItem()) return;
            if (open) dir = Item.Dir; Arrange(() => { Folders.Put(dir, folder); return folder.Length == 0 ? "The item is under Other now." : "The item is in \u201C" + Folds.Name(folder) + "\u201D now."; });
        }

        private readonly Dictionary<string, (System.Windows.Shapes.Path, TextBlock, int)> heads = new Dictionary<string, (System.Windows.Shapes.Path, TextBlock, int)>();
        /// Shows and hides the items by which folders are open.
        private void Fold()
        {
            foreach (ListBoxItem i in Get<ListBox>("List").Items) i.Visibility = Folds.Hidden(i.DataContext as string ?? "") ? Visibility.Collapsed : Visibility.Visible;
            foreach (var h in heads) h.Value.Item1.RenderTransform = new RotateTransform(Folds.Closed(h.Key) ? -90 : 0);
        }

        /// Shows a small picture, now or as soon as it is read. False when it is known that there is none; when that only turns out later, `none` is called.
        internal static bool Thumb(Border at, string path, Action none = null)
        {
            void Show(BitmapSource i) { if (i != null) at.Background = Ui.Crop(i, 34 / 46.0); else none?.Invoke(); }
            if (!Thumbs.Get(path, out BitmapSource img, a => at.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, a), Show)) return true;
            if (img != null) Show(img);
            return img != null;
        }

        private void SelectCurrent()
        {
            picking = true;
            var list = Get<ListBox>("List");
            list.SelectedItem = list.Items.Cast<ListBoxItem>().FirstOrDefault(i => Item.Dir != null && (string)i.Tag == Item.Dir);
            picking = false;
        }

        // ---- small things

        private void IdHint() => Box("IdBox").Tag = Item.Dir != null ? Item.Id : Item.Title.Length > 0 ? "Automatic: " + ItemFolders.FreeId(Item.Title) : "Automatic, from the title";
        private void Bind(string box, Action<string> set) => Box(box).TextChanged += (s, e) =>
        {
            if (filling) return;
            set(Box(box).Text); Touch();
            if (box == "TitleBox" && Item.Title.Length > 0) Error("TitleError", null);
            if (box.StartsWith("Title") && preview.Packed) preview.Show(Item);
            if (box == "TitleBox") IdHint();
            if (box == "TitleBox") Box("CodeBox").Tag = "Automatic: " + Sets.CodeFor(Item.Title);
            if (box == "RetailBox" || box == "WholesaleBox" || box == "DayBox") ShowNumbers();
        };
        private void NoSide() { foreach (RadioButton r in Get<StackPanel>("Sides").Children) r.IsChecked = false; }
        private void Error(string name, string text) { Txt(name).Text = text ?? ""; Txt(name).Visibility = text != null ? Visibility.Visible : Visibility.Collapsed; }
        private void Say(string text, bool good) { Txt("Status").Text = text; Txt("Status").Foreground = (Brush)res[good ? "Good" : "Bad"]; Txt("Status").Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
        private bool Try(string what, Action act)
        {
            try { act(); return true; }
            catch (UnauthorizedAccessException) { Say(what + "Windows did not allow writing to the items folder.", false); }
            catch (Exception ex) { Say(what + ex.Message, false); }
            return false;
        }
    }

    internal class Question : Window
    {
        private int answer = -1;
        public static int Show(Window owner, ResourceDictionary res, string title, string text, string[] buttons)
        {
            var q = new Question { Owner = owner, Title = "Custom Item Maker", SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Background = Ui.Brush("#FCF3F5"),
                FontFamily = new FontFamily("Segoe UI, Yu Gothic UI"), FontSize = 14, Foreground = Ui.Brush("#2A1830"), UseLayoutRounding = true };
            q.Resources.MergedDictionaries.Add(res);
            var sp = new StackPanel { Margin = new Thickness(24, 20, 24, 20), Width = 400 };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 20) });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            row.Children.Add(cancel);
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                int n = i;
                var b = new Button { Content = buttons[i], Margin = new Thickness(8, 0, 0, 0), IsDefault = i == 0 };
                if (i == 0) b.Style = (Style)res["Primary"];
                b.Click += (s, e) => { q.answer = n; q.Close(); };
                row.Children.Add(b);
            }
            sp.Children.Add(row);
            q.Content = sp;
            q.ShowDialog();
            return q.answer;
        }
    }
}
