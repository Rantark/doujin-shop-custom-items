using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ItemMaker
{
    /// The whole book as the game shows it: the cover, then two pages at a time, from right to left.
    public static class Reader
    {
        private const double High = 1500;
        private static readonly Color Sheet = Color.FromRgb(244, 241, 233), Ink = Color.FromRgb(33, 31, 33);

        /// Everything there is to look at, in reading order.
        public static List<(string Name, Func<Pic> Pic)> Views(Item it)
        {
            var l = new List<(string, Func<Pic>)>(); int n = it.Pages.Count;
            if (it.Cover != null) l.Add(("Cover", () => it.Cover));
            for (int first = 0; first <= n; first += 2)
            {
                // the page with the lower number is on the right
                int right = first, left = first + 1; if (first > 0 && right > n) break;
                string name = first == 0 ? n > 0 ? "Title page and page 1" : "Title page" : left <= n ? "Pages " + right + " and " + left + " of " + n : "Page " + right + " of " + n;
                l.Add((name, () => Spread(it, left, right)));
            }
            if (it.Back != null) l.Add(("Back", () => it.Back));
            return l;
        }
        /// The view that a page is on.
        public static int With(Item it, int page) => (it.Cover != null ? 1 : 0) + (page + 1) / 2;

        /// Two pages that face each other. Page 0 is the title page; numbers after the last page are the inside of the cover.
        private static Pic Spread(Item it, int left, int right)
        {
            double aspect = Math.Max(.4, Math.Min(1.2, it.Format.W / it.Format.H)), h = High, w = Math.Round(h * aspect);
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen())
            {
                Page(d, it, left, true, w, h); d.PushTransform(new TranslateTransform(w, 0)); Page(d, it, right, false, w, h); d.Pop();
                // the fold
                for (int i = 0; i < 14; i++) d.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(7), 40, 25, 35)), null, new Rect(w - w * .045 * (i + 1) / 14, 0, w * .09 * (i + 1) / 14, h));
                d.DrawRectangle(new SolidColorBrush(Color.FromArgb(70, 40, 25, 35)), null, new Rect(w - 1, 0, 2, h));
            }
            var r = new RenderTargetBitmap((int)w * 2, (int)h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return Pic.Of(r);
        }
        private static void Page(DrawingContext d, Item it, int n, bool left, double w, double h)
        {
            d.DrawRectangle(new SolidColorBrush(Sheet), null, new Rect(0, 0, w, h));
            if (n > it.Pages.Count) return;
            if (n == 0)
            {
                // the title page: the cover in grey, the title and the circle
                if (it.Cover != null)
                {
                    BitmapSource b = Tones.See(it.Cover, "grey", 1, p => p.Full()); it.Cover.Toned = null; var box = new Rect(w * .17, h * (1 - .36 - .52), w * .66, h * .52); double k = Math.Max(box.Width / b.PixelWidth, box.Height / b.PixelHeight), bw = b.PixelWidth * k, bh = b.PixelHeight * k;
                    d.PushClip(Geometry.Parse(FormattableString.Invariant($"M{box.X:0.##},{box.Y:0.##} L{box.X + box.Width:0.##},{box.Y:0.##} L{box.X + box.Width:0.##},{box.Y + box.Height:0.##} L{box.X:0.##},{box.Y + box.Height:0.##} Z"))); d.DrawImage(b, new Rect(box.X + (box.Width - bw) / 2, box.Y + (box.Height - bh) / 2, bw, bh)); d.Pop();
                }
                Write(d, it.Title, .034, .5, .27, w, h); Write(d, it.Circle, .019, .5, .205, w, h); return;
            }
            Pic page = it.Pages[n - 1]; BitmapSource full = page.Full(); double shape = (double)full.PixelWidth / full.PixelHeight, aw = w * .88, ah = h * .9;
            if (aw / shape < ah) ah = aw / shape; else aw = ah * shape;
            double x = (left ? .045 * w : w - .045 * w - w * .88) + (w * .88 - aw) / 2;
            // the halves of a picture across two pages have no margin at the fold
            int half = page.Edit is Artwork a && it.Format.Pages == "Pages" ? a.Half : 0; if (half == 1 && left && new PageList(it).Two(n - 2)) x = w - aw; else if (half == 2 && !left && new PageList(it).Two(n - 1)) x = 0;
            if (it.FullPages && it.Format.Pages == "Pages")
            {
                // over the whole page, and what does not fit goes over the edges, but never over the fold
                double k = Math.Max(w / full.PixelWidth, h / full.PixelHeight), fw = full.PixelWidth * k, fh = full.PixelHeight * k; bool joined = half == 1 && left && new PageList(it).Two(n - 2) || half == 2 && !left && new PageList(it).Two(n - 1);
                d.PushClip(Geometry.Parse(FormattableString.Invariant($"M0,0 L{w:0.##},0 L{w:0.##},{h:0.##} L0,{h:0.##} Z"))); d.DrawImage(full, new Rect(joined ? left ? w - fw : 0 : (w - fw) / 2, (h - fh) / 2, fw, fh)); d.Pop(); return;
            }
            d.DrawImage(full, new Rect(x, h * .035 + (h * .9 - ah) / 2, aw, ah));
            Write(d, n.ToString(), .016, left ? .075 : .925, .03, w, h);
        }
        private static void Write(DrawingContext d, string text, double size, double x, double y, double w, double h)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var l = new Layer { Text = text.Trim(), Font = FontFile.Plain, Size = size, X = x, Y = 1 - y, Color = "#211F21", Line = "", LineWidth = 0 }; l.Extent(out double wide, out double _); double most = .8 * w / h; if (wide > most) l.Size *= most / wide;
            l.Draw(d, w, h, null);
        }
    }
}
