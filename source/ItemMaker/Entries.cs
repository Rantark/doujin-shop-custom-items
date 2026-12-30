using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace ItemMaker
{
    /// The prizes of a capsule toy series or the cards of a set: a wall of small pictures, and under it the one that is chosen.
    internal class EntryEditor : StackPanel
    {
        public Action Changed;                 // something in the item is different
        public Action Selected;                // another prize or card is chosen
        public Action<string, bool> Say;
        public Action Make;                    // draw new ones
        public Action<Entry> Edit, Enlarge, Crop;    // text on one, and one seen large
        public Action<Entry> Front;            // what the preview shows is the front of its 3D model
        public Action<Entry> Cut;              // take the background out of one
        public Entry Current { get; private set; }

        private readonly ResourceDictionary res;
        private readonly Func<Item> item;
        private readonly TextBlock title, empty, hint, error;
        private readonly WrapPanel tiles = new WrapPanel();
        private readonly StackPanel form = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        private readonly CheckBox finished, packsOnly;
        private readonly Button add;
        private bool Cards => item().Format.Id == Sets.Cards;

        public EntryEditor(ResourceDictionary res, Func<Item> item)
        {
            this.res = res; this.item = item;
            var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 30, 0, 10) };
            title = new TextBlock { Style = (Style)res["H2"], Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            add = new Button { Style = (Style)res["Small"], Content = "Add pictures" };
            add.Click += (s, e) =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = Cards ? "Choose one or more pictures, each becomes a card" : "Choose one or more pictures, each becomes a prize", Filter = MainWindow.PictureFilter, Multiselect = true };
                if (d.ShowDialog() == true) Add(d.FileNames);
            };
            var make = new Button { Style = (Style)res["Small"], Content = "Make pictures", Margin = new Thickness(0, 0, 6, 0), ToolTip = "Describe them, and ComfyUI on your computer draws them" };
            make.Click += (s, e) => Make();
            DockPanel.SetDock(add, Dock.Right); DockPanel.SetDock(make, Dock.Right);
            head.Children.Add(add); head.Children.Add(make); head.Children.Add(title);
            Children.Add(head);
            empty = new TextBlock { Style = (Style)res["Hint"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 8, 8) };
            var inside = new Grid(); inside.Children.Add(tiles); inside.Children.Add(empty);
            var drop = new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 12, 4, 4), MinHeight = 76, AllowDrop = true, Child = inside };
            drop.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; drop.Background = Ui.Pink; e.Handled = true; };
            drop.DragLeave += (s, e) => drop.Background = Ui.Panel;
            drop.Drop += (s, e) => { drop.Background = Ui.Panel; if (e.Data.GetData(DataFormats.FileDrop) is string[] f) Add(f); };
            Children.Add(drop);
            Children.Add(error = new TextBlock { Style = (Style)res["Error"], Visibility = Visibility.Collapsed });
            Children.Add(hint = new TextBlock { Style = (Style)res["Hint"], Margin = new Thickness(0, 10, 0, 0) });
            finished = new CheckBox { Margin = new Thickness(0, 12, 0, 0), Content = "My pictures are finished cards, so don't add a frame" };
            finished.Click += (s, e) => { item().Finished = finished.IsChecked == true; Changed(); Refresh(); };
            Children.Add(finished);
            packsOnly = new CheckBox { Margin = new Thickness(0, 10, 0, 0), Content = "Sell single packs only, without the booster box" };
            packsOnly.Click += (s, e) => { item().NoBox = packsOnly.IsChecked == true; Changed(); Refresh(); };
            Children.Add(packsOnly);
            Children.Add(form);
        }

        public void Error(string text) { error.Text = text ?? ""; error.Visibility = text != null ? Visibility.Visible : Visibility.Collapsed; }

        public void Open() { Current = item().Entries.OrderBy(e => e.No).FirstOrDefault(); Error(null); Refresh(); }

        public void Select(Entry e) { Current = e; Refresh(); Selected(); }

        public void Add(IEnumerable<string> files, PictureUse use = null)
        {
            var failed = new List<string>();
            Entry first = null;
            foreach (string f in Item.Sorted(files.SelectMany(x => Directory.Exists(x) ? Directory.GetFiles(x) : new[] { x })))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(f);
                try
                {
                    bool shape = !Cards && item().Kind == "minifig" && Shape3D.IsModel(f);
                    if (!shape && !Pic.IsPicture(f)) continue;
                    Entry n = item().Add(shape ? null : use != null ? use.Crop(Pic.Load(f)) : Pic.Load(f), Nice(name));
                    if (shape)
                        try { SetShape(n, f); } catch { item().Entries.Remove(n); throw; }
                    first = first ?? n;
                }
                catch (Exception ex) { failed.Add(ex.Message); }
            }
            if (first != null) { Current = first; Error(null); Changed(); Refresh(); Selected(); }
            if (failed.Count > 0) Say("Left out: " + string.Join(" ", failed), false);
            else if (first == null) Say("There were no pictures in that.", false);
        }

        /// A first name from the file name; numbers and camera names are no names.
        private static string Nice(string file)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(file.Replace('_', ' ').Replace('-', ' '), "\\s+", " ").Trim();
            if (s.Count(char.IsLetter) < 2 || s.Length > 40 || System.Text.RegularExpressions.Regex.IsMatch(s, "^(prizes|badges|cards full|cards art|img|image|dsc|screenshot|untitled|page|p)?\\s*[0-9 ()]+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return "";
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        private void SetShape(Entry e, string file)
        {
            e.Shape = Shape3D.Load(file); e.Turn = e.Tilt = 0;
            e.Portrait();
        }

        public void Refresh()
        {
            Item it = item();
            bool cards = Cards;
            string one = cards ? "card" : "prize", many = cards ? "Cards" : "Prizes";
            if (Current != null && !it.Entries.Contains(Current)) Current = it.Entries.FirstOrDefault();
            title.Text = many + (it.Entries.Count > 0 ? " (" + it.Entries.Count + ")" : "");
            empty.Text = cards ? "Drop your pictures here in one go. Each one becomes a card." : it.Kind == "minifig" ? "Drop pictures or 3D models here in one go. Each one becomes a prize." : "Drop your pictures here in one go. Each one becomes a prize.";
            empty.Visibility = it.Entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            finished.Visibility = cards ? Visibility.Visible : Visibility.Collapsed;
            finished.IsChecked = it.Finished;
            packsOnly.Visibility = cards ? Visibility.Visible : Visibility.Collapsed;
            packsOnly.IsChecked = it.NoBox;
            hint.Text = cards ? (it.Finished ? "Best size: 756 x 1056. PNG or JPG." : "Any picture works, the middle of it is shown. The frame, name and numbers are drawn for you.") + " A pack holds 5 cards, so a set needs at least 5."
                : it.Kind == "badge" ? "The middle of each picture is printed on a round badge. The game's own series have 6 prizes."
                : it.Kind == "minifig" ? "A prize with a 3D model becomes a small figure, one with only a picture an acrylic stand. The game's own series have 6 prizes."
                : "Use PNGs with a transparent background, each is cut out around its edge. The game's own series have 6 prizes.";

            tiles.Children.Clear();
            foreach (Entry x in it.Entries.OrderBy(q => q.No))
            {
                Entry e = x;
                bool on = e == Current;
                var pic = new Border { Height = cards ? 104 : 82, Width = 74, CornerRadius = new CornerRadius(4) };
                if (e.Art != null) pic.Background = cards || it.Kind == "badge" ? Ui.Crop(e.Art.Image, cards ? 74 / 104.0 : 1) : new ImageBrush(e.Art.Image) { Stretch = Stretch.Uniform };
                if (it.Kind == "badge" && !cards) { pic.Height = 74; pic.CornerRadius = new CornerRadius(37); pic.Margin = new Thickness(0, 4, 0, 4); }
                var sp = new StackPanel();
                sp.Children.Add(pic);
                sp.Children.Add(new TextBlock { Text = Label(e), FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                string under = cards ? Sets.RarityNames[e.Power] : e.Secret ? "Secret" : "";
                sp.Children.Add(new TextBlock { Text = under, FontSize = 12, Foreground = Ui.Soft, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                var b = new RadioButton { Style = (Style)res["Tile"], Content = sp, IsChecked = on, GroupName = "entries", Width = 88 };
                AutomationProperties.SetName(b, Label(e) + (under.Length > 0 ? ", " + under : ""));
                b.Checked += (s, a) => { if (Current != e) Select(e); };
                tiles.Children.Add(b);
            }
            Form();
        }

        private string Label(Entry e) => e.Name.Length > 0 ? e.Name : e.NameJa.Length > 0 ? e.NameJa : (Cards ? "Card " : "Prize ") + e.No;

        private void Form()
        {
            form.Children.Clear();
            Entry e = Current;
            form.Visibility = e != null ? Visibility.Visible : Visibility.Collapsed;
            if (e == null) return;
            bool cards = Cards, figure = !cards && item().Kind == "minifig";
            string one = cards ? "card" : "prize";

            var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 10) };
            var acts = new StackPanel { Orientation = Orientation.Horizontal };
            Button Act(string text, string name, Action act, bool link = false)
            {
                var b = new Button { Style = (Style)res[link ? "Link" : "Small"], Content = text, Margin = new Thickness(6, 0, 0, 0) };
                AutomationProperties.SetName(b, name);
                b.Click += (s, a) => act();
                acts.Children.Add(b);
                return b;
            }
            Act("Remove", "Remove this " + one, () =>
            {
                List<Entry> all = item().Entries.OrderBy(q => q.No).ToList();
                int at = all.IndexOf(e);
                item().Entries.Remove(e);
                Current = all.Count > 1 ? all[at + 1 < all.Count ? at + 1 : at - 1] : null;
                Changed(); Refresh(); Selected();
            }, true);
            if (figure)
            {
                if (e.Shape != null) Act("Remove model", "Remove the 3D model of this prize", () => { e.Shape = null; e.Art = e.Own; Changed(); Refresh(); Selected(); }, true);
                Act(e.Shape == null ? "Add 3D model" : "Replace model", "Choose a 3D model for this prize", () => Choose("Choose a 3D model", Shape3D.Filter, f => SetShape(e, f)));
            }
            if (e.Art != null) Act("Enlarge", "See this picture large", () => Enlarge(e), true);
            if (e.Own != null && !PictureUse.Entry(item()).Cut) Act("Crop", "Choose which part of this picture shows", () => Crop(e));
            if (e.Own != null) Act("Add text", "Put text on this picture", () => Edit(e));
            if (e.Own != null && PictureUse.Entry(item()).Cut) Act("Remove background", "Remove the background of this picture", () => Cut(e));
            Act(e.Own == null ? "Add picture" : "Replace picture", "Choose another picture for this " + one, () => Choose("Choose a picture", MainWindow.PictureFilter, f => e.Art = e.Own = Pic.Load(f)));
            DockPanel.SetDock(acts, Dock.Right);
            head.Children.Add(acts);
            head.Children.Add(new TextBlock { Text = (cards ? "Card " : "Prize ") + e.No, FontWeight = FontWeights.SemiBold, FontSize = 16, VerticalAlignment = VerticalAlignment.Center });
            form.Children.Add(head);

            Pair("Name", "Automatic: " + (cards ? "Card " : "#") + e.No, e.Name, v => e.Name = v, "Japanese name", "Optional", e.NameJa, v => e.NameJa = v);
            if (!cards)
            {
                var secret = new CheckBox { Content = "Secret prize, four times as rare and shown as a question mark", IsChecked = e.Secret, Margin = new Thickness(0, 14, 0, 0) };
                secret.Click += (s, a) => { e.Secret = secret.IsChecked == true; Changed(); Refresh(); Selected(); };
                form.Children.Add(secret);
                if (figure && e.Shape != null)
                {
                    var side = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
                    var front = new Button { Style = (Style)res["Small"], Content = Shape3D.FrontText, VerticalAlignment = VerticalAlignment.Center }; front.Click += (s, a) => Front(e);
                    var tip = new Button { Style = (Style)res["Small"], Content = "Tip it over", ToolTip = "For models that lie on their back or stand on their head", Margin = new Thickness(6, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                    tip.Click += (s, a) => { e.Tilt = Shape3D.Tipped(e.Tilt); e.Portrait(); Changed(); Refresh(); Selected(); };
                    side.Children.Add(front); side.Children.Add(tip); side.Children.Add(new TextBlock { Text = Shape3D.FrontHint, Style = (Style)res["Hint"], VerticalAlignment = VerticalAlignment.Center });
                    form.Children.Add(side);
                }
                return;
            }
            form.Children.Add(new TextBlock { Text = "Rarity", Style = (Style)res["Label"], Margin = new Thickness(0, 14, 0, 7) });
            Chips(Sets.RarityNames, e.Power, i => { e.Rarity = Sets.Rarities[i]; Changed(); Refresh(); Selected(); }, "rarity");
            form.Children.Add(new TextBlock { Text = "Element", Style = (Style)res["Label"], Margin = new Thickness(0, 6, 0, 7) });
            Chips(Enumerable.Range(0, 5).Select(i => Sets.Elements[i, 1]).ToArray(), Sets.ElementAt(e.ElementOrUsual), i => { e.Element = Sets.Elements[i, 0]; Changed(); Selected(); }, "element");

            var stats = new Grid { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            Number(stats, "Cost", e.Cost, Sets.Cost[e.Power], 0, 6, v => e.Cost = v);
            Number(stats, "Attack", e.Attack, Sets.Strength[e.Power], 0, 99, v => e.Attack = v);
            Number(stats, "Health", e.Health, Sets.Strength[e.Power], 1, 99, v => e.Health = v);
            form.Children.Add(stats);
            form.Children.Add(new TextBlock { Style = (Style)res["Hint"], Margin = new Thickness(0, 6, 0, 0), Text = "Used in duels. A turn starts with little to spend, so strong cards should cost more. Cost goes from 0 to 6." });
            Pair("Text on the card", "Optional", e.Flavor, v => e.Flavor = v, "Japanese text", "Optional", e.FlavorJa, v => e.FlavorJa = v, 160);
        }

        private void Choose(string title, string filter, Action<string> set)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter };
            if (d.ShowDialog() != true) return;
            try { set(d.FileName); Changed(); Refresh(); Selected(); }
            catch (Exception ex) { Say(ex.Message, false); }
        }

        private void Pair(string a, string hintA, string textA, Action<string> setA, string b, string hintB, string textB, Action<string> setB, int max = 60)
        {
            var g = new Grid { Margin = new Thickness(0, form.Children.Count > 1 ? 14 : 0, 0, 0) };
            foreach (var w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(14), new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            int col = 0;
            foreach (var f in new[] { (a, hintA, textA, setA), (b, hintB, textB, setB) })
            {
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = f.Item1, Style = (Style)res["Label"] });
                var box = new TextBox { Text = f.Item3, Tag = f.Item2, MaxLength = max };
                AutomationProperties.SetName(box, f.Item1);
                box.TextChanged += (s, e) => { f.Item4(box.Text.Trim()); Changed(); Relabel(); };
                sp.Children.Add(box);
                Grid.SetColumn(sp, col); col += 2;
                g.Children.Add(sp);
            }
            form.Children.Add(g);
        }

        /// Only the name under the chosen picture: building the wall anew would take the cursor out of the text box.
        private void Relabel()
        {
            int at = item().Entries.OrderBy(q => q.No).ToList().IndexOf(Current);
            if (at >= 0 && at < tiles.Children.Count && ((RadioButton)tiles.Children[at]).Content is StackPanel sp) ((TextBlock)sp.Children[1]).Text = Label(Current);
        }

        private void Chips(string[] names, int on, Action<int> pick, string group)
        {
            var w = new WrapPanel();
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var r = new RadioButton { Content = names[i], Style = (Style)res["Chip"], GroupName = group, IsChecked = i == on };
                r.Checked += (s, e) => pick(n);
                w.Children.Add(r);
            }
            form.Children.Add(w);
        }

        private void Number(Grid g, string name, int? value, int usual, int lo, int hi, Action<int?> set)
        {
            int col = g.ColumnDefinitions.Count;
            if (col > 0) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); col++; }
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = name, Style = (Style)res["Label"] });
            var box = new TextBox { Text = value?.ToString() ?? "", Tag = "Automatic: " + usual, MaxLength = 2 };
            AutomationProperties.SetName(box, name);
            box.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
            box.TextChanged += (s, e) => { set(int.TryParse(box.Text, out int v) ? (int?)Math.Max(lo, Math.Min(hi, v)) : null); Changed(); };
            box.LostKeyboardFocus += (s, e) => { if (int.TryParse(box.Text, out int v)) { int ok = Math.Max(lo, Math.Min(hi, v)); if (ok != v) box.Text = ok.ToString(); } else if (box.Text.Length > 0) box.Text = ""; };
            sp.Children.Add(box);
            Grid.SetColumn(sp, col);
            g.Children.Add(sp);
        }
    }
}
