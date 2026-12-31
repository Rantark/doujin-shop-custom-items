using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ItemMaker
{
    /// One prize of a capsule toy series, or one card of a card set.
    public class Entry
    {
        public int No;                 // its identity in saved games: given once, never changed or used again
        public string Name = "", NameJa = "", Rarity = "C", Element = "", Flavor = "", FlavorJa = "";
        public bool Secret;
        public int? Cost, Attack, Health;
        public Pic Art;
        public Shape3D Shape;          // mini figures only
        public double Turn, Tilt;      // and which side of it is the front

        /// The picture of a prize that has only a 3D model.
        internal void Portrait() { if (Own == null && Shape != null) Art = Preview.Portrait(Preview.Figure(this)); }
        public Dictionary<string, object> Json = new Dictionary<string, object>();
        internal Pic Own;              // the picture itself, null when Art was made from the 3D model
        public int Power => Math.Max(0, Array.IndexOf(Sets.Rarities, Rarity));
        public string ElementOrUsual => Element.Length > 0 ? Element : Sets.Elements[(No - 1) % 5, 0];
    }

    /// What the game does with capsule toys and cards.
    public static class Sets
    {
        public const string Gacha = "gacha", Cards = "card_set";
        public static readonly string[,] Kinds = { { "keychain", "Acrylic keychains", "アクリルキーホルダー" }, { "strap", "Rubber straps", "ラバーストラップ" }, { "acst", "Acrylic stands", "アクリルスタンド" }, { "badge", "Can badges", "缶バッジ" }, { "minifig", "Mini figures", "ミニフィギュア" } };
        public static readonly int[] Prices = { 200, 300, 400, 500 };
        public static readonly string[] Rarities = { "C", "UC", "R", "SR", "UR", "SEC" }, RarityNames = { "Common", "Uncommon", "Rare", "Super rare", "Ultra rare", "Secret rare" };
        public static readonly string[] Frames = { "#9AA3B5", "#5FB89A", "#4D7FE0", "#A464E8", "#E8B53A", "#F06AA8" };
        public static readonly string[,] Elements = { { "moon", "Moon", "月", "#B8C8F0" }, { "ember", "Ember", "焔", "#FF9A4D" }, { "tide", "Tide", "潮", "#4DD0D8" }, { "thorn", "Thorn", "棘", "#7BD67B" }, { "shade", "Shade", "闇", "#B48CFF" } };
        public static readonly int[] Cost = { 2, 3, 3, 4, 5, 6 }, Strength = { 2, 3, 5, 7, 9, 12 };
        public const int PackPrice = 660, MinCards = 5, MaxCards = 999;

        public static int KindAt(string kind) => Math.Max(0, Enumerable.Range(0, 5).FirstOrDefault(i => Kinds[i, 0] == kind));
        public static string KindOf(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "strap": case "rubber": case "rubber_strap": return "strap";
                case "acst": case "stand": case "acrylic_stand": return "acst";
                case "badge": case "can_badge": return "badge";
                case "minifig": case "figure": case "mini_figure": return "minifig";
            }
            return "keychain";
        }
        public static int ElementAt(string id) => Math.Max(0, Enumerable.Range(0, 5).FirstOrDefault(i => Elements[i, 0] == id));
        public static bool Big(string kind) => kind == "acst" || kind == "minifig";   // 65 mm capsules

        /// A short code printed on the cards, from the first letters of the title.
        public static string CodeFor(string title)
        {
            string letters = Regex.Replace(title.ToUpperInvariant(), "[^A-Z0-9 ]", "");
            string[] words = letters.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string c = words.Length > 1 ? string.Concat(words.Take(3).Select(w => w[0])) : letters.Length > 0 ? letters.Substring(0, Math.Min(2, letters.Length)) : "CS";
            return c + "01";
        }
    }

    /// Draws the finished prints: the card on a capsule machine, the fronts of cards, packs and boxes.
    public static class Prints
    {
        private static readonly FontFamily Family = new FontFamily("Segoe UI, Yu Gothic UI, Meiryo");
        private static readonly Typeface Heavy = new Typeface(Family, FontStyles.Normal, FontWeights.Black, FontStretches.Normal), Bold = new Typeface(Family, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), Plain = new Typeface(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        private static readonly Brush Ink = Ui.Brush("#1B1B2A"), Cream = Ui.Brush("#F7F2E6"), Gold = Ui.Brush("#E9C46A"), White = Brushes.White;

        private static BitmapSource Render(int w, int h, double sx, double sy, Action<DrawingContext> draw)
        {
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen()) { d.PushTransform(new ScaleTransform(sx, sy)); draw(d); d.Pop(); }
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            r.Render(v); r.Freeze();
            return r;
        }

        private static FormattedText Text(string s, Typeface f, double size, Brush b) =>
            new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, size, b, 1) { Trimming = TextTrimming.CharacterEllipsis };

        /// One line, made smaller until it fits. align: 0 left, .5 middle, 1 right of x. y is the middle of the line.
        private static double Line(DrawingContext d, string s, Typeface f, double size, double x, double y, double width, Brush b, double align = 0, Brush edge = null, double least = .45)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            FormattedText t = Text(s, f, size, b);
            if (t.WidthIncludingTrailingWhitespace > width)
            {
                t = Text(s, f, Math.Max(size * least, size * width / t.WidthIncludingTrailingWhitespace), b);
                t.MaxTextWidth = width; t.MaxLineCount = 1;
            }
            double w = Math.Min(width, t.WidthIncludingTrailingWhitespace);
            var at = new Point(x - w * align, y - t.Height / 2);
            if (edge != null) d.DrawGeometry(null, new Pen(edge, size * .2) { LineJoin = PenLineJoin.Round }, t.BuildGeometry(at));
            d.DrawText(t, at);
            return w;
        }

        private static void Picture(DrawingContext d, BitmapSource img, Rect r, double round = 0, double y = .5)
        {
            d.DrawRoundedRectangle(Ui.Crop(img, r.Width / r.Height, y), null, r, round, round);
        }

        /// All of the picture inside the rectangle.
        private static void Whole(DrawingContext d, BitmapSource img, Rect r)
        {
            double k = Math.Min(r.Width / img.PixelWidth, r.Height / img.PixelHeight), w = img.PixelWidth * k, h = img.PixelHeight * k;
            d.DrawImage(img, new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h));
        }

        private static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        private static Color Hex(string s) => (Color)ColorConverter.ConvertFromString(s);
        private static LinearGradientBrush Fade(byte a0, byte a1, double angle) => new LinearGradientBrush(Color.FromArgb(a0, 12, 12, 26), Color.FromArgb(a1, 12, 12, 26), angle);

        private static Color Tone(Item it)
        {
            Pic p = it.Cover ?? it.Entries.Select(e => e.Art).FirstOrDefault(a => a != null);
            return p != null ? p.Tint : Hex("#C93469");
        }

        // ---- capsule toys

        /// The card behind the machine's window. The game shows it 4 wide to 3 high from a square picture.
        public static BitmapSource Machine(Item it)
        {
            Color main = Tone(it), dark = Mix(main, Colors.Black, .45);
            string kindJa = Sets.Kinds[Sets.KindAt(it.Kind), 2], kind = Sets.Kinds[Sets.KindAt(it.Kind), 1];
            return Render(1024, 1024, 1, 1024 / 768.0, d =>
            {
                d.DrawRectangle(Cream, null, new Rect(0, 0, 1024, 768));
                d.DrawRectangle(new SolidColorBrush(main), null, new Rect(0, 0, 1024, 116));
                var edge = new SolidColorBrush(dark);
                bool two = it.TitleJa.Length > 0 && it.Title.Length > 0;
                Line(d, two ? it.TitleJa : it.Title.Length > 0 ? it.Title : it.TitleJa, Heavy, 54, 30, two ? 42 : 58, 960, White, 0, edge);
                if (two) Line(d, it.Title.ToUpperInvariant(), Heavy, 25, 32, 92, 960, White, 0, edge);

                var banner = new Rect(0, 122, 1024, 352);
                d.DrawRectangle(edge, null, new Rect(0, 116, 1024, 364));
                if (it.Cover != null) Picture(d, it.Cover.Image, banner);
                else
                {
                    d.DrawRectangle(new RadialGradientBrush(Mix(main, Colors.White, .75), Mix(main, Colors.White, .15)), null, banner);
                    Entry[] some = it.Entries.Where(e => e.Art != null && !e.Secret).Take(5).ToArray();
                    double each = Math.Min(230, 940.0 / Math.Max(1, some.Length)), left = 512 - each * some.Length / 2;
                    for (int i = 0; i < some.Length; i++) Whole(d, some[i].Art.Image, new Rect(left + each * i + 6, 136, each - 12, 324));
                }
                int secret = it.Entries.Count(e => e.Secret);
                string count = "全" + it.Entries.Count + "種" + (secret > 0 ? "(シークレット" + secret + "種含む)" : "");
                double tw = Text(count, Bold, 23, White).Width + 34;
                d.DrawRoundedRectangle(Ink, null, new Rect(1012 - tw, 428, tw, 40), 8, 8);
                Line(d, count, Bold, 23, 1012 - tw / 2, 448, tw, White, .5);

                // Prizes: the secret ones stay a question mark, as on the game's cards.
                Entry[] shown = it.Entries.OrderBy(e => e.Secret).Take(8).ToArray();
                double room = 758, w = Math.Min(118, (room + 8) / Math.Max(1, shown.Length) - 8), x = 20;
                foreach (Entry e in shown)
                {
                    var box = new Rect(x, 494, w, 240);
                    d.DrawRoundedRectangle(e.Secret ? Ink : White, e.Secret ? null : new Pen(edge, 2.5), box, 9, 9);
                    if (e.Secret) Line(d, "?", Heavy, 84, x + w / 2, 590, w, Gold, .5);
                    else if (e.Art != null)
                        if (it.Kind == "badge") { double s = w - 14; d.DrawEllipse(Ui.Crop(e.Art.Image, 1), null, new Point(x + w / 2, 598), s / 2, s / 2); }
                        else Whole(d, e.Art.Image, new Rect(x + 7, 502, w - 14, 192));
                    Line(d, e.Secret ? "シークレット" : e.NameJa.Length > 0 ? e.NameJa : e.Name, Bold, 18, x + w / 2, 714, w - 8, e.Secret ? Gold : Ink, .5, null, .6);
                    x += w + 8;
                }
                Line(d, kindJa + " / " + kind.ToLower() + (it.Circle.Length > 0 ? "　" + it.Circle : ""), Plain, 15, 22, 752, 750, new SolidColorBrush(Color.FromRgb(110, 106, 110)));

                var at = new Point(903, 612);
                d.DrawEllipse(new SolidColorBrush(Mix(main, Colors.White, .72)), new Pen(White, 7), at, 96, 96);
                Line(d, "1回", Heavy, 34, at.X, 562, 160, White, .5, Ink);
                Line(d, (it.Retail ?? 300).ToString(), Heavy, 72, at.X, 615, 170, White, .5, Ink);
                Line(d, "円", Heavy, 32, at.X, 672, 160, White, .5, Ink);
            });
        }

        // ---- cards

        public const int CardW = 756, CardH = 1056;

        public static BitmapSource Card(Item it, Entry e)
        {
            if (it.Finished) return Render(CardW, CardH, 1, 1, d => { d.DrawRectangle(White, null, new Rect(0, 0, CardW, CardH)); if (e.Art != null) Picture(d, e.Art.Image, new Rect(0, 0, CardW, CardH)); });
            Color frame = Hex(Sets.Frames[e.Power]);
            Brush line = new SolidColorBrush(Mix(frame, Colors.White, .3)), panel = new SolidColorBrush(Mix(frame, Color.FromRgb(22, 22, 36), .84));
            int el = Sets.ElementAt(e.ElementOrUsual);
            string ja = e.NameJa, en = e.Name.Length > 0 ? e.Name : ja.Length > 0 ? ja : "Card " + e.No;
            return Render(CardW, CardH, 1, 1, d =>
            {
                d.DrawRectangle(new LinearGradientBrush(Mix(frame, Color.FromRgb(20, 20, 40), .35), Mix(frame, Color.FromRgb(20, 20, 40), .6), 60), null, new Rect(0, 0, CardW, CardH));
                d.DrawRoundedRectangle(panel, new Pen(line, 4), new Rect(28, 27, 700, 1000), 16, 16);
                d.DrawRoundedRectangle(new SolidColorBrush(Mix(frame, Color.FromRgb(30, 30, 48), .72)), new Pen(line, 3), new Rect(42, 38, 672, 93), 14, 14);
                // cost
                d.DrawGeometry(Ui.Brush("#3F73D8"), new Pen(line, 3), Geometry.Parse("M53,72 L68,55 H116 L131,72 L92,125 Z"));
                Line(d, (e.Cost ?? Sets.Cost[e.Power]).ToString(), Heavy, 50, 92, 84, 60, White, .5, Ink);
                // name
                bool two = ja.Length > 0 && ja != en;
                if (two) Line(d, ja, Bold, 25, 149, 60, 460, new SolidColorBrush(Mix(frame, Colors.White, .7)));
                Line(d, en, Heavy, two ? 42 : 48, 148, two ? 98 : 84, 460, Cream);
                // element
                d.DrawEllipse(new SolidColorBrush(Hex(Sets.Elements[el, 3])), new Pen(line, 3), new Point(663, 84), 35, 35);
                Line(d, Sets.Elements[el, 2], Heavy, 38, 663, 84, 60, Ink, .5);
                // picture
                var art = new Rect(47, 143, 662, 646);
                d.DrawRectangle(line, null, art);
                art.Inflate(-5, -5);
                if (e.Art != null) Picture(d, e.Art.Image, art); else d.DrawRectangle(Ink, null, art);
                // text
                d.DrawRoundedRectangle(Ui.Brush("#F4E6D2"), new Pen(line, 3), new Rect(52, 813, 652, 196), 12, 12);
                Brush soft = Ui.Brush("#565A70");
                Line(d, it.CodeOrUsual + " · " + e.No.ToString("000") + "/" + it.Entries.Select(x => x.No).DefaultIfEmpty(1).Max().ToString("000"), Bold, 23, 76, 837, 420, soft);
                double rw = Line(d, e.Rarity, Heavy, 28, 680, 837, 90, soft, 1);
                d.DrawEllipse(new SolidColorBrush(frame), null, new Point(680 - rw - 20, 838), 9, 9);
                double y = 856;
                foreach (string s in new[] { e.Flavor, e.FlavorJa }.Where(s => s.Length > 0))
                {
                    int lines = e.FlavorJa.Length > 0 && e.Flavor.Length > 0 ? 2 : 3;
                    FormattedText t = Text(s, Plain, 22, Ink);
                    t.MaxTextWidth = 604; t.MaxLineCount = lines; t.LineHeight = 27;
                    d.DrawText(t, new Point(76, y));
                    y += t.Height;
                }
                // attack and health
                d.DrawEllipse(Ui.Brush("#EC9A2D"), new Pen(line, 4), new Point(88, 990), 42, 42);
                Line(d, (e.Attack ?? Sets.Strength[e.Power]).ToString(), Heavy, 48, 88, 990, 74, White, .5, Ink);
                d.DrawGeometry(Ui.Brush("#8860DC"), new Pen(line, 4), Geometry.Parse("M633,950 Q669,944 705,950 V990 Q704,1022 669,1036 Q634,1022 633,990 Z"));
                Line(d, (e.Health ?? Sets.Strength[e.Power]).ToString(), Heavy, 48, 669, 988, 66, White, .5, Ink);
                double a = Line(d, "ATTACK", Heavy, 22, 142, 988, 120, Ink); Line(d, "攻撃", Bold, 20, 150 + a, 988, 70, soft);
                double b = Line(d, "HEALTH", Heavy, 22, 614, 988, 120, Ink, 1); Line(d, "体力", Bold, 20, 606 - b, 988, 70, soft, 1);
            });
        }

        private static BitmapSource Star(Item it) => (it.Cover ?? it.Entries.Where(e => e.Art != null).OrderByDescending(e => e.Power).Select(e => e.Art).FirstOrDefault())?.Image;
        /// The game's booster shows a little less than the whole print: its top and bottom are the seals.
        internal const double PackShape = 810 / 1140.0;

        private static void Pill(DrawingContext d, string s, double x, double y, double size, Color c, double align)
        {
            double w = Text(s, Bold, size, White).Width + size * 1.3, h = size * 1.75;
            d.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect(x - w * align, y - h / 2, w, h), size * .35, size * .35);
            Line(d, s, Bold, size, x - w * align + w / 2, y, w, White, .5);
        }

        public static BitmapSource Pack(Item it)
        {
            Color main = Tone(it);
            BitmapSource art = Star(it);
            return Render(832, 1324, 1, 1, d =>
            {
                d.DrawRectangle(new SolidColorBrush(Mix(main, Colors.Black, .6)), null, new Rect(0, 0, 832, 1324));
                if (art != null) Picture(d, art, new Rect(0, 0, 832, 1324));
                d.DrawRectangle(Fade(190, 0, 90), null, new Rect(0, 0, 832, 320));
                d.DrawRectangle(Fade(0, 235, 90), null, new Rect(0, 760, 832, 564.5));
                Line(d, "YOIBANA TCG", Heavy, 52, 416, 150, 700, Gold, .5, Ink);
                bool two = it.TitleJa.Length > 0 && it.Title.Length > 0;
                string title = it.Title.Length > 0 ? it.Title.ToUpperInvariant() : it.TitleJa;
                if (two) Line(d, it.TitleJa, Heavy, 74, 416, 986, 750, White, .5, Ink);
                Line(d, title, Heavy, two ? 52 : 80, 416, two ? 1074 : 1040, 750, Gold, .5, Ink);
                Pill(d, "BOOSTER PACK   1パック5枚入り", 416, 1166, 32, main, .5);
            });
        }

        public static BitmapSource Box(Item it)
        {
            Color main = Tone(it);
            // without a picture of its own the upper part of the other one: its middle would leave the head out
            BitmapSource art = it.Spine?.Image ?? Star(it); double y = it.Spine != null ? .5 : 0;
            return Render(1580, 960, 1, 1, d =>
            {
                d.DrawRectangle(new SolidColorBrush(Mix(main, Colors.Black, .6)), null, new Rect(0, 0, 1580, 960));
                if (art != null)
                {
                    // An upright picture keeps its shape on the right, over a large faint copy of itself.
                    Picture(d, art, new Rect(0, 0, 1580, 960), 0, y);
                    if (art.PixelWidth < art.PixelHeight * 1.2)
                    {
                        d.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 12, 12, 26)), null, new Rect(0, 0, 1580, 960));
                        Picture(d, art, new Rect(790, 0, 790, 960), 0, y);
                    }
                }
                d.DrawRectangle(Fade(235, 0, 0), null, new Rect(0, 0, 1180, 960));
                Line(d, "YOIBANA", Heavy, 118, 84, 190, 700, Gold, 0, Ink);
                Line(d, "TRADING CARD GAME", Heavy, 46, 88, 300, 700, White, 0, Ink);
                bool two = it.TitleJa.Length > 0 && it.Title.Length > 0;
                if (two) Line(d, it.TitleJa, Heavy, 84, 86, 470, 760, White, 0, Ink);
                Line(d, it.Title.Length > 0 ? it.Title : it.TitleJa, Heavy, two ? 62 : 90, 88, two ? 580 : 520, 760, White, 0, Ink);
                Pill(d, "BOOSTER BOX   20パック入り", 88, 740, 42, main, 0);
            });
        }

        public static byte[] Jpg(BitmapSource b)
        {
            var enc = new JpegBitmapEncoder { QualityLevel = 93 };
            enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0)));
            var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }
    }
}
