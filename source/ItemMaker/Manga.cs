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
    /// What manga pages are made of: panels, bubbles, action lines and sound effects.
    internal static class Manga
    {
        public static readonly string[,] Bubbles = { { "speech", "Speech bubble" }, { "thought", "Thought bubble" }, { "shout", "Shout" }, { "whisper", "Whisper" }, { "caption", "Caption box" } };
        public static readonly string[,] Lines = { { "focus", "Focus lines" }, { "speed", "Speed lines" } };
        public static bool Bubble(string kind) => Name(Bubbles, kind) != null;
        public static bool Line(string kind) => Name(Lines, kind) != null;
        public static string Name(string[,] all, string kind) { for (int i = 0; i < all.GetLength(0); i++) if (all[i, 0] == kind) return all[i, 1]; return null; }

        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Way(IEnumerable<double[]> p) => " M" + string.Join(" L", p.Select(q => N(q[0]) + " " + N(q[1]))) + " Z";

        // ---- outlines, in hundredths of the picture's height around the middle

        /// The corners of a panel, or of the box of anything else.
        internal static double[][] Corners(Layer l)
        {
            double[] c = l.Cuts ?? new[] { -.5, -.5, .5, -.5, .5, .5, -.5, .5 };
            return Enumerable.Range(0, c.Length / 2).Select(i => new[] { c[i * 2] * l.W, c[i * 2 + 1] * l.H }).ToArray();
        }
        internal static string Outline(Layer l) => "F1" + Way(Corners(l).Select(p => new[] { p[0] * 100, p[1] * 100 }));

        internal static string Figure(Layer l)
        {
            double w = l.W * 50, h = l.H * 50, tx = l.TX * 100, ty = l.TY * 100, far = Math.Sqrt(tx * tx + ty * ty); string s;
            switch (l.Kind)
            {
                case "caption": s = "F1" + Way(new[] { new[] { -w, -h }, new[] { w, -h }, new[] { w, h }, new[] { -w, h } }); break;
                case "thought":
                {
                    s = Layer.Oval(w * .84, h * .82); int n = Math.Max(8, Math.Min(18, (int)Math.Round((w + h) / Math.Max(1, Math.Min(w, h)) * 5))); double[] a = Around(w, h, n);
                    // every bump a little different, but always the same
                    for (int i = 0; i < n; i++) { double r = Math.Min(w, h) * (.3 + .07 * Math.Sin(i * 2.4)); s += Dot(Math.Cos(a[i]) * (w - r), Math.Sin(a[i]) * (h - r), r); }
                    if (l.Tail && far > 1)
                    {
                        double edge = Edge(w, h, tx, ty), size = Math.Min(w, h) * .17;
                        for (int i = 0; i < 3; i++) { double at = edge + (1 - edge) * (.2 + .4 * i); if (edge < 1) s += Dot(tx * at, ty * at, size * (1 - .28 * i)); }
                    }
                    return s;
                }
                case "shout":
                {
                    const int n = 22; double[] a = Around(w, h, n * 2); var p = new List<double[]>();
                    for (int i = 0; i < n * 2; i++) { double k = i % 2 == 1 ? .74 : 1 - .13 * Math.Abs(Math.Sin(i * 1.7)); p.Add(new[] { Math.Cos(a[i]) * w * k, Math.Sin(a[i]) * h * k }); }
                    s = "F1" + Way(p); break;
                }
                default: s = Layer.Oval(w, h); break;
            }
            if (l.Tail && far > 1)
            {
                // from inside the bubble to the point it speaks from, bent a little
                double b = Math.Min(Math.Min(w, h) * .3, far * .35), nx = ty / far * b, ny = -tx / far * b, ox = tx * .12, oy = ty * .12, bx = tx * .6 + nx * .5, by = ty * .6 + ny * .5;
                s += " M" + N(ox + nx) + " " + N(oy + ny) + " Q" + N(bx + nx * .35) + " " + N(by + ny * .35) + " " + N(tx) + " " + N(ty) + " Q" + N(bx - nx * .75) + " " + N(by - ny * .75) + " " + N(ox - nx) + " " + N(oy - ny) + " Z";
            }
            return s;
        }
        /// Angles that lie evenly on an oval.
        private static double[] Around(double w, double h, int n)
        {
            const int fine = 720; var length = new double[fine + 1];
            for (int i = 1; i <= fine; i++) { double a = Math.PI * 2 * (i - .5) / fine, x = Math.Sin(a) * w, y = Math.Cos(a) * h; length[i] = length[i - 1] + Math.Sqrt(x * x + y * y); }
            var o = new double[n]; for (int i = 0, k = 0; i < n; i++) { while (length[k] < length[fine] * i / n) k++; o[i] = Math.PI * 2 * k / fine; }
            return o;
        }
        private static string Dot(double x, double y, double r)
        {
            // eight bends are round enough for a bump; all turn the same way, so that they become one shape
            string s = ""; const int n = 16; for (int i = 0; i <= n; i += 2) { double a = Math.PI * 2 * i / n, m = a - Math.PI * 2 / n, k = r / Math.Cos(Math.PI * 2 / n); s += i == 0 ? " M" + N(x + r) + " " + N(y) : " Q" + N(x + Math.Cos(m) * k) + " " + N(y + Math.Sin(m) * k) + " " + N(x + Math.Cos(a) * r) + " " + N(y + Math.Sin(a) * r); }
            return s + " Z";
        }
        private static double Edge(double w, double h, double x, double y) => 1 / Math.Sqrt(x * x / (w * w) + y * y / (h * h));

        /// Thin wedges: towards the middle, or side by side.
        internal static string Rays(Layer l)
        {
            double w = l.W * 50, h = l.H * 50; uint seed = 11; double Next() { seed = seed * 1103515245 + 12345; return (seed >> 16 & 1023) / 1023.0; }
            var s = new System.Text.StringBuilder("F1"); int n = (int)Math.Round((l.Kind == "focus" ? 150 : 60) * Math.Max(.1, l.Size * 10));
            for (int i = 0; i < n; i++)
            {
                if (l.Kind == "focus")
                {
                    double a = Math.PI * 2 * (i + Next() * .8) / n, open = Math.Max(.05, l.Middle) * (.85 + .45 * Next()), t = Math.PI / n * (.25 + .6 * Next()); const double all = 1.5;
                    s.Append(Way(new[] { new[] { Math.Cos(a) * w * open, Math.Sin(a) * h * open }, new[] { Math.Cos(a - t) * w * all, Math.Sin(a - t) * h * all }, new[] { Math.Cos(a + t) * w * all, Math.Sin(a + t) * h * all } }));
                }
                else
                {
                    double y = -h + 2 * h * (i + Next()) / n, t = h / n * (.15 + .75 * Next()), from = Next() < .5 ? -w : w, to = from * (1 - 2 * (.35 + .65 * Next()));
                    s.Append(Way(new[] { new[] { from, y - t }, new[] { to, y }, new[] { from, y + t } }));
                }
            }
            return s.ToString();
        }

        // ---- the words in a bubble

        private static readonly Dictionary<string, (Lettering, double)> set = new Dictionary<string, (Lettering, double)>();
        /// Breaks the words into lines that fit. The letters get smaller only when they have to.
        internal static Lettering Words(Layer l, out double size)
        {
            string key = l.Kind + "|" + l.Font + "|" + l.Columns + "|" + N(l.W) + "|" + N(l.H) + "|" + N(l.Size) + "|" + l.Text;
            if (!set.TryGetValue(key, out var v)) { if (set.Count > 200) set.Clear(); set[key] = v = Break(l); }
            size = v.Item2; return v.Item1;
        }
        private static (Lettering, double) Break(Layer l)
        {
            double k = l.Kind == "shout" ? .62 : l.Kind == "caption" ? .92 : .76, w = l.W * k, h = l.H * (l.Kind == "caption" ? .86 : k * .9);
            Lettering Of(string t) => Lettering.Of(t, l.Font, l.Columns, 0, 0);
            // whatever must stay together: words, and single signs in Japanese
            string[][] rows = l.Text.Split('\n').Select(r => Regex.Matches(r, @"[^\s\u2E80-\uFFFF]+\s*|[\u2E80-\uFFFF][、。，．！？!?」』）ーっゃゅょッャュョァィゥェォ…]*\s*").Cast<Match>().Select(m => m.Value).ToArray()).ToArray();
            double Long(string t) { Lettering o = Of(t.TrimEnd()); return (l.Columns ? o.Height : o.Width) + (t.EndsWith(" ") ? .3 : 0); }
            var longs = new Dictionary<string, double>(); foreach (string t in rows.SelectMany(r => r)) if (!longs.ContainsKey(t)) longs[t] = Long(t) + (Lettering.Asian(t[0]) ? .06 : 0);
            Lettering last = null;
            for (double size = l.Size; ; size *= .94)
            {
                double room = (l.Columns ? h : w) / size; var lines = new List<string>(); bool over = false;
                foreach (string[] r in rows) { string line = ""; double used = 0; foreach (string t in r) { if (longs[t] > room) over = true; if (used > 0 && used + longs[t] > room) { lines.Add(line.TrimEnd()); line = ""; used = 0; } line += t; used += longs[t]; } lines.Add(line.TrimEnd()); }
                last = Of(string.Join("\n", lines)); if (!over && last.Width * size <= w * 1.02 && last.Height * size <= h * 1.02 || size < .006) return (last, size);
            }
        }

        /// Letters that get larger or smaller along the line.
        internal static string Grown(string path, double by, bool down, double half) => by == 0 || half <= 0 ? path : Regex.Replace(path, @"(-?[0-9.]+) (-?[0-9.]+) ", m =>
        {
            double x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), y = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), k = 1 + by * Math.Max(-1, Math.Min(1, (down ? y : x) / half));
            return down ? N(x * k) + " " + N(y) + " " : N(x) + " " + N(y * k) + " ";
        });

        // ---- sound effects

        public class Sound { public string Ja, En, Fill = "#FFFFFF", Line = "#1A1018"; public double Angle, Grow, Edge = .12; public bool Down; }
        public static readonly Sound[] Sounds =
        {
            new Sound { Ja = "ゴゴゴゴ", En = "RUMBLE", Fill = "#1A1018", Line = "#FFFFFF", Down = true }, new Sound { Ja = "バーン！", En = "BANG!", Fill = "#FFD92E", Angle = -8, Grow = .3 }, new Sound { Ja = "ドン！", En = "BOOM!", Fill = "#E02B2B", Line = "#FFFFFF", Angle = -5, Grow = .2 },
            new Sound { Ja = "ガシャーン", En = "CRASH!", Angle = 7, Grow = -.25 }, new Sound { Ja = "ビュッ", En = "WHOOSH", Fill = "#27B5E8", Line = "#FFFFFF", Angle = -10, Grow = -.4 }, new Sound { Ja = "バシッ", En = "SMACK!", Fill = "#FF7A1A", Angle = -12, Grow = .15 },
            new Sound { Ja = "タタタタ", En = "TAP TAP TAP", Angle = -4, Grow = .3 }, new Sound { Ja = "コンコン", En = "KNOCK KNOCK", Angle = 5 }, new Sound { Ja = "カチッ", En = "CLICK", Angle = -6 },
            new Sound { Ja = "ドキドキ", En = "BA-DUMP", Fill = "#FF5C9A", Line = "#FFFFFF", Down = true }, new Sound { Ja = "キラキラ", En = "SPARKLE", Fill = "#FFD92E", Line = "#FFFFFF", Angle = 6 }, new Sound { Ja = "ザワザワ", En = "MURMUR", Fill = "#1A1018", Line = "#FFFFFF", Down = true },
            new Sound { Ja = "シーン…", En = "SILENCE...", Fill = "#8A8590", Line = "#FFFFFF", Down = true }, new Sound { Ja = "ニヤリ", En = "GRIN", Fill = "#1A1018", Line = "#FFFFFF", Angle = -5 },
        };
        public static bool Japanese;                   // which words the list puts on the page

        // ---- page layouts

        private struct Cut { public int At; public bool Down; public double Where, Slant; }
        private static Cut A(int at, double where, double slant = 0) => new Cut { At = at, Where = where, Slant = slant };
        private static Cut D(int at, double where, double slant = 0) => new Cut { At = at, Where = where, Slant = slant, Down = true };
        private static readonly (string, Cut[])[] One =
        {
            ("1 panel", new Cut[0]), ("2 panels", new[] { A(0, .5) }), ("3 panels", new[] { A(0, .34), A(1, .5) }), ("Big one and two", new[] { A(0, .64), D(1, .5) }), ("4 panels", new[] { A(0, .5), D(0, .5), D(2, .5) }),
            ("5 panels", new[] { A(0, .34), A(1, .5), D(0, .42), D(3, .58) }), ("6 panels", new[] { A(0, .34), A(1, .5), D(0, .58), D(2, .42), D(4, .58) }), ("Slanted action", new[] { A(0, .38, -8), A(1, .52, 7), D(1, .5, 14) }), ("Slanted five", new[] { A(0, .3, 6), A(1, .55, -7), D(0, .45, -12), D(3, .55, 14) }),
            ("4-panel strip", new[] { A(0, .25), A(1, 1 / 3.0), A(2, .5) }),
        };
        private static readonly (string, Cut[])[] Two =
        {
            ("One picture", null), ("Wide on top", new[] { A(0, .6), D(1, .5), D(1, .5), D(3, .5) }), ("Wide below", new[] { A(0, .4), D(0, .5), D(0, .5), D(2, .5) }), ("Wide in the middle", new[] { A(0, .27), A(1, .63), D(0, .5), D(3, .5) }),
            ("Slanted action", new[] { A(0, .56, -6), D(1, .5), D(1, .5, 14), D(3, .5, -14) }), ("Both pages", new[] { D(0, .5), A(0, .5), D(1, .5), A(3, .36), D(3, .5) }),
        };
        public const double Gap = .014, Margin = .03;
        public static string[] Names(bool wide) => (wide ? Two : One).Select(x => x.Item1).ToArray();

        /// The empty panels of a layout in the order they are read, from right to left.
        internal static List<Layer> Panels(int layout, bool wide, double aspect)
        {
            var (_, cuts) = (wide ? Two : One)[layout];
            if (cuts == null) return new List<Layer> { new Layer { Kind = "panel", W = aspect, H = 1, Line = "", LineWidth = 0 } };
            var all = new List<Layer> { new Layer { Kind = "panel", W = aspect - Margin * 2, H = 1 - Margin * 2, Line = "#1A1018", LineWidth = .025 } };
            foreach (Cut c in cuts)
            {
                // where the two pages meet there is as much room as at the edges of a page
                bool middle = wide && c.Down && c.Where == .5 && all[c.At].W > aspect / 2;
                List<Layer> two = Split(all[c.At], c.Down, c.Where, c.Slant, middle ? Margin * 2 : Gap, aspect); if (two == null) continue;
                all.RemoveAt(c.At); all.InsertRange(c.At, two);
            }
            return all;
        }

        /// Cuts a panel in two along a line, the first one to be read first. The picture stays where it is, so it goes on from one panel to the other. Null when a part would be too small.
        internal static List<Layer> Split(Layer l, bool down, double where, double slant, double gap, double aspect)
        {
            double a = (down ? 90 : 0) + slant, dx = Math.Cos(a * Math.PI / 180), dy = Math.Sin(a * Math.PI / 180), nx = -dy, ny = dx, qx = down ? (where - .5) * l.W : 0, qy = down ? 0 : (where - .5) * l.H, turn = l.Angle * Math.PI / 180;
            double[][] all = Corners(l); var o = new List<Layer>();
            foreach (int side in new[] { -1, 1 })
            {
                var p = new List<double[]>(); double Off(double[] c) => side * ((c[0] - qx) * nx + (c[1] - qy) * ny) - gap / 2;
                for (int i = 0; i < all.Length; i++)
                {
                    double[] c = all[i], d = all[(i + 1) % all.Length]; double u = Off(c), v = Off(d);
                    if (u >= 0) p.Add(c); if (u >= 0 != v >= 0) { double t = u / (u - v); p.Add(new[] { c[0] + (d[0] - c[0]) * t, c[1] + (d[1] - c[1]) * t }); }
                }
                if (p.Count < 3) return null;
                double x0 = p.Min(c => c[0]), x1 = p.Max(c => c[0]), y0 = p.Min(c => c[1]), y1 = p.Max(c => c[1]), w = x1 - x0, h = y1 - y0, mx = (x0 + x1) / 2, my = (y0 + y1) / 2; if (w < .03 || h < .03) return null;
                Layer n = l.Copy(); n.W = w; n.H = h; n.Cuts = p.SelectMany(c => new[] { (c[0] - mx) / w, (c[1] - my) / h }).ToArray();
                n.X = l.X + (mx * Math.Cos(turn) - my * Math.Sin(turn)) / aspect; n.Y = l.Y + mx * Math.Sin(turn) + my * Math.Cos(turn);
                if (l.Image != null)
                {
                    Rect r = Inside(l); double iw = l.Image.Image.PixelWidth, ih = l.Image.Image.PixelHeight;
                    n.Zoom = r.Width / iw / Math.Max(w / iw, h / ih); n.PX = r.Width - w > 1e-6 ? (x0 - r.X) / (r.Width - w) : .5; n.PY = r.Height - h > 1e-6 ? (y0 - r.Y) / (r.Height - h) : .5;
                }
                o.Add(n);
            }
            // a line from top to bottom has its normal to the left, so the first part is the right one, as manga is read
            return o;
        }

        /// Where the whole picture of a panel lies around the panel's middle, in parts of the page's height.
        internal static Rect Inside(Layer l)
        {
            double iw = l.Image.Image.PixelWidth, ih = l.Image.Image.PixelHeight, k = Math.Max(l.W / iw, l.H / ih) * Math.Max(1, l.Zoom), w = iw * k, h = ih * k;
            return new Rect(-l.W / 2 + (l.W - w) * l.PX, -l.H / 2 + (l.H - h) * l.PY, w, h);
        }
        internal static bool Within(Layer l, double x, double y)
        {
            double[][] p = Corners(l); bool on = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i][1] > y != p[j][1] > y && x < (p[j][0] - p[i][0]) * (y - p[i][1]) / (p[j][1] - p[i][1]) + p[i][0]) on = !on;
            return on;
        }

        private static readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>();
        /// A small drawing of a layout.
        public static BitmapSource Icon(int layout, bool wide, double aspect) => Icon(layout + "|" + wide, () => Panels(layout, wide, aspect), aspect);
        public static BitmapSource Icon(OwnLayout o, double aspect) => Icon(o.File, () => o.Panels(aspect), aspect);
        private static BitmapSource Icon(string name, Func<List<Layer>> panels, double aspect)
        {
            string key = name + "|" + N(aspect); if (icons.TryGetValue(key, out BitmapSource b)) return b;
            const int h = 132; int w = (int)Math.Round(h * aspect); var art = new Artwork { Aspect = aspect, Layers = panels() };
            foreach (Layer l in art.Layers) { l.Color = "#F6DDE4"; l.Line = "#75536A"; l.LineWidth = .16; if (l.W >= aspect) { l.W -= .04; l.H -= .04; } }
            var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) art.Draw(d, w, h, p => p.Image);
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return icons[key] = Pic.Of(r).Image;
        }

        internal static void Forget(string name) { foreach (string k in icons.Keys.Where(k => k.StartsWith(name + "|")).ToList()) icons.Remove(k); }

        // ---- pictures across two pages

        /// The left (1) or right (2) half of a finished picture.
        internal static Pic Half(Pic whole, Artwork art, int half, string pair)
        {
            BitmapSource b = whole.Full(); int w = b.PixelWidth / 2, h = b.PixelHeight; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen()) d.DrawImage(b, new Rect(half == 1 ? 0 : w - b.PixelWidth, 0, b.PixelWidth, h));
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze();
            Pic p = Pic.Of(r); p.Edit = art.Copy(); p.Edit.Half = half; p.Edit.Pair = pair; return p;
        }
        /// Two halves next to each other, to look at.
        public static Pic Join(Pic left, Pic right)
        {
            BitmapSource a = left.Full(), b = right.Full(); int h = a.PixelHeight, w = b.PixelWidth * h / b.PixelHeight; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen()) { d.DrawImage(a, new Rect(0, 0, a.PixelWidth, h)); d.DrawImage(b, new Rect(a.PixelWidth, 0, w, h)); }
            var r = new RenderTargetBitmap(a.PixelWidth + w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return Pic.Of(r);
        }
    }

    /// The pages of an item in order. Two halves of one picture stay together: the right one comes first, because the game's books are read from right to left.
    /// How somebody divided a page, kept to use again. One small file each, so that people can give them to others.
    public class OwnLayout
    {
        public static string Folder => Path.Combine(Path.GetDirectoryName(ItemFolders.Root), "Manga", "Layouts");
        public string File; public bool Wide; private double aspect; private List<Layer> panels;

        public static List<OwnLayout> All(bool wide)
        {
            var all = new List<OwnLayout>(); if (!Directory.Exists(Folder)) return all;
            foreach (string f in Directory.GetFiles(Folder, "*.json").OrderBy(f => f.Length).ThenBy(f => f, StringComparer.OrdinalIgnoreCase)) try { OwnLayout o = Read(f); if (o != null && o.Wide == wide) all.Add(o); } catch (Exception) { }
            return all;
        }
        private static OwnLayout Read(string f)
        {
            object j = Json.Read(System.IO.File.ReadAllText(f)); if (!Json.Number(Json.At(j, "aspect"))) return null;
            var o = new OwnLayout { File = f, Wide = Json.At(j, "two_pages") is bool b && b, aspect = Convert.ToDouble(Json.At(j, "aspect")), panels = Json.List(Json.At(j, "panels")).Select(Layer.FromJson).Where(l => l != null && l.IsPanel && l.W > 0 && l.H > 0).ToList() };
            return o.aspect > 0 && o.panels.Count > 0 ? o : null;
        }
        /// For a page of this shape. Another shape makes the panels wider or narrower.
        public List<Layer> Panels(double to) => panels.Select(p => { Layer l = p.Copy(); l.W *= to / aspect; return l; }).ToList();

        public static void Keep(IEnumerable<Layer> from, bool wide, double aspect)
        {
            List<Layer> l = from.Select(p => { Layer c = p.Copy(); c.Image = null; c.Zoom = 1; c.PX = c.PY = .5; return c; }).ToList(); if (l.Count == 0) throw new Exception("There are no panels on this page yet.");
            string Shape(IEnumerable<Layer> x) => Json.Write(new Dictionary<string, object> { { "p", x.Select(p => (object)p.ToJson()).ToList() } });
            if (All(wide).Any(o => Math.Abs(o.aspect - aspect) < 1e-6 && Shape(o.panels) == Shape(l))) throw new Exception("You have already saved this layout.");
            Directory.CreateDirectory(Folder); int n = 1; while (System.IO.File.Exists(Path.Combine(Folder, "layout-" + n + ".json"))) n++;
            System.IO.File.WriteAllText(Path.Combine(Folder, "layout-" + n + ".json"), Json.Write(new Dictionary<string, object> { { "aspect", aspect }, { "two_pages", wide }, { "panels", l.Select(p => (object)p.ToJson()).ToList() } }), new System.Text.UTF8Encoding(false));
        }
        public void Drop() { System.IO.File.Delete(File); Manga.Forget(File); }
    }

    /// A sound effect of somebody's own: its words with their font, colours, slant and size.
    public class OwnSound
    {
        public static string Folder => Path.Combine(Path.GetDirectoryName(ItemFolders.Root), "Manga", "Sounds");
        public string File; public Layer Words;

        public static List<OwnSound> All()
        {
            var all = new List<OwnSound>(); if (!Directory.Exists(Folder)) return all;
            foreach (string f in Directory.GetFiles(Folder, "*.json")) try { Layer l = Layer.FromJson(Json.Read(System.IO.File.ReadAllText(f))); if (l != null && l.IsText && l.Text.Trim().Length > 0) all.Add(new OwnSound { File = f, Words = l }); } catch (Exception) { }
            return all.OrderBy(o => o.Words.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        /// The one with these words, null when there is none.
        public static OwnSound Of(Layer l) => All().FirstOrDefault(o => string.Equals(o.Words.Text.Trim(), l.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        public static void Keep(Layer l)
        {
            if (l.Text.Trim().Length == 0) throw new Exception("Write the sound first.");
            string f = Of(l)?.File;
            if (f == null)
            {
                string stem = new string(l.Text.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-'); if (stem.Length == 0) stem = "sound"; if (stem.Length > 40) stem = stem.Substring(0, 40);
                f = stem; for (int i = 2; System.IO.File.Exists(Path.Combine(Folder, f + ".json")); i++) f = stem + "-" + i; f = Path.Combine(Folder, f + ".json");
            }
            Directory.CreateDirectory(Folder); System.IO.File.WriteAllText(f, Json.Write(l.ToJson()), new System.Text.UTF8Encoding(false));
        }
        public void Drop() => System.IO.File.Delete(File);
    }

    public class PageList
    {
        public const string FullLabel = "Full pages, without margins and page numbers", FullTip = "For magazines and art books. Each picture covers its whole page. If it has another shape than the page, a little is cut off at the edges.";
        private readonly Item it; private List<Pic> P => it.Pages;
        public PageList(Item it) { this.it = it; }
        public double Aspect => PictureUse.Pages(it).Aspect;
        /// The game opens items of these kinds like a book.
        public bool Book => it.Format.Pages == "Pages";

        /// True when this page and the next one are the two halves of a picture.
        public bool Two(int n) => n >= 0 && n + 1 < P.Count && P[n].Edit is Artwork a && P[n + 1].Edit is Artwork b && a.Half == 2 && b.Half == 1 && a.Pair == b.Pair && a.Pair.Length > 0;
        public string Warning { get { int n = Wrong; return n < 0 ? "" : "In the book, pages " + (n + 1) + " and " + (n + 2) + " are not side by side, so the picture across them is torn apart. Pages 2 and 3 face each other, then 4 and 5."; } }
        private int First(int n) => Two(n - 1) ? n - 1 : n;
        public int Long(int n) => Two(n) ? 2 : 1;
        /// Pages 2 and 3 lie next to each other in the game, then 4 and 5. Page 1 lies next to the title page.
        public bool Apart(int n) => Two(n) && n % 2 == 0;
        public int Wrong => Enumerable.Range(0, P.Count).Where(Apart).DefaultIfEmpty(-1).First();

        public void Move(int n, int by)
        {
            n = First(n); int size = Long(n); List<Pic> mine = P.GetRange(n, size);
            int to = by < 0 ? (n > 0 ? First(n - 1) : n) : (n + size < P.Count ? n + Long(n + size) : n);
            P.RemoveRange(n, size); P.InsertRange(to, mine); it.PagesChanged = true;
        }
        public void Remove(int n) { n = First(n); P.RemoveRange(n, Long(n)); it.PagesChanged = true; }
        public void Blank(int before) { P.Insert(before, new Artwork { Aspect = Aspect }.Render()); it.PagesChanged = true; }

        /// What is looked at large: single pages, and pairs as one picture. Each with the number of its page.
        public List<(int At, string Name, Func<Pic> Pic)> Views()
        {
            var l = new List<(int, string, Func<Pic>)>();
            for (int i = 0; i < P.Count; i += Long(i)) { int n = i; Pic a = P[n], b = Two(n) ? P[n + 1] : null; l.Add((n, b != null ? "Pages " + (n + 1) + " and " + (n + 2) : "Page " + (n + 1), () => b != null ? Manga.Join(b, a) : a)); }
            return l;
        }

        /// The editor for a page that is there. Two halves are opened as the one picture they are.
        public ArtSession Open(int n)
        {
            n = First(n); Pic p = P[n];
            if (Two(n)) return new ArtSession(it, p.Edit, "Pages " + (n + 1) + " and " + (n + 2), true, a => Put(n, 2, a));
            if (p.Edit != null && p.Edit.Half != 0) p = new Pic { Bytes = p.Bytes, Ext = p.Ext, Image = p.Image, Mosaic = p.Mosaic, MosaicExt = p.MosaicExt };   // a half without its other half is a picture like any other
            return new ArtSession(it, "Page " + (n + 1), p, q => { P[n] = q; it.PagesChanged = true; }) { Page = true };
        }
        /// Gives the pictures on all pages one look, a page at a time.
        public IEnumerable<int> Tone(string look)
        {
            for (int n = 0; n < P.Count; n += Long(n)) { ArtSession s = Open(n); if (s.Pictures && s.Tone != look) { s.Tone = look; s.Finish(); } yield return n + Long(n); }
        }
        /// The editor for a new page at the end.
        public ArtSession Fresh(bool wide) => new ArtSession(it, new Artwork { Aspect = Aspect * (wide ? 2 : 1), Layers = Manga.Panels(wide ? 0 : 4, wide, Aspect * (wide ? 2 : 1)) }, wide ? "Two pages" : "New page", wide, a => { if (wide) Put(P.Count, 0, a); else { P.Add(a.Render()); it.PagesChanged = true; } }) { New = true };
        private void Put(int at, int instead, Artwork a)
        {
            a = a.Copy(); a.Half = 0; a.Pair = ""; Pic whole = a.Render(); string pair = Guid.NewGuid().ToString("N").Substring(0, 12);
            Pic right = Manga.Half(whole, a, 2, pair), left = Manga.Half(whole, a, 1, pair); P.RemoveRange(at, instead); P.InsertRange(at, new[] { right, left }); it.PagesChanged = true;
        }
    }
}
