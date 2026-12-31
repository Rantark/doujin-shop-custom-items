extern alias GDI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using D = GDI::System.Drawing;
using D2 = GDI::System.Drawing.Drawing2D;
using DI = GDI::System.Drawing.Imaging;

// The files ItemMaker/Model.cs, Sets.cs and Shapes.cs belong to the desktop program and are compiled into the mod as they are,
// so that both write exactly the same items. They are written for Windows' own drawing classes, which the game does not have.
// Here are the few of those they use, under the same names, drawing with the System.Drawing that comes with the game.

namespace System.Windows
{
    internal struct Point { public double X, Y; public Point(double x, double y) { X = x; Y = y; } }

    internal struct Rect
    {
        public double X, Y, Width, Height;
        public Rect(double x, double y, double w, double h) { X = x; Y = y; Width = w; Height = h; }
        public void Inflate(double x, double y) { X -= x; Y -= y; Width += x * 2; Height += y * 2; }
        internal D.RectangleF F => new D.RectangleF((float)X, (float)Y, (float)Width, (float)Height);
    }

    internal enum FlowDirection { LeftToRight }
    internal enum TextTrimming { None, CharacterEllipsis }
    internal enum FontWeight { Normal, SemiBold, Bold, Black }
    internal static class FontWeights { public const FontWeight Normal = FontWeight.Normal, SemiBold = FontWeight.SemiBold, Bold = FontWeight.Bold, Black = FontWeight.Black; }
    internal static class FontStyles { public const int Normal = 0; }
    internal static class FontStretches { public const int Normal = 0; }
}

namespace System.Windows.Media
{
    public struct Color
    {
        public byte A, R, G, B;
        public static Color FromRgb(byte r, byte g, byte b) => new Color { A = 255, R = r, G = g, B = b };
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new Color { A = a, R = r, G = g, B = b };
        internal D.Color F => D.Color.FromArgb(A, R, G, B);
    }
    internal static class Colors { public static readonly Color Black = Color.FromRgb(0, 0, 0), White = Color.FromRgb(255, 255, 255); }
    internal static class ColorConverter
    {
        public static object ConvertFromString(string s) { int v = int.Parse(s.Substring(1), NumberStyles.HexNumber); return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    }

    internal enum Stretch { Fill, Uniform }
    internal enum TileMode { None, Tile }
    internal enum BrushMappingMode { Absolute, Relative }
    internal enum BitmapScalingMode { HighQuality }
    internal enum PenLineJoin { Round }
    internal enum PenLineCap { Flat }
    internal class DashStyle { public readonly double[] Dashes; public DashStyle(IEnumerable<double> d, double offset) { Dashes = d.ToArray(); } }
    internal static class RenderOptions { public static void SetBitmapScalingMode(object o, BitmapScalingMode m) { } }

    internal abstract class Brush { public void Freeze() { } }
    internal class SolidColorBrush : Brush { public Color Color; public SolidColorBrush(Color c) { Color = c; } }
    internal class LinearGradientBrush : Brush { public Color A, B; public double Angle; public LinearGradientBrush(Color a, Color b, double angle) { A = a; B = b; Angle = angle; } }
    internal class RadialGradientBrush : Brush { public Color A, B; public RadialGradientBrush(Color a, Color b) { A = a; B = b; } }
    internal class ImageBrush : Brush
    {
        public BitmapSource Image;
        public Rect Viewbox = new Rect(0, 0, 1, 1), Viewport;   // Viewport: always all of the shape
        public Stretch Stretch; public TileMode TileMode; public BrushMappingMode ViewportUnits;
        public ImageBrush(BitmapSource image) { Image = image; }
    }
    internal static class Brushes { public static readonly Brush White = new SolidColorBrush(Colors.White), Black = new SolidColorBrush(Colors.Black); }
    internal class Pen { public Brush Brush; public double Thickness; public PenLineJoin LineJoin; public DashStyle DashStyle; public PenLineCap DashCap; public Pen(Brush b, double t) { Brush = b; Thickness = t; } }

    internal abstract class Transform { internal abstract D2.Matrix M { get; } }
    internal class ScaleTransform : Transform { public double X, Y; public ScaleTransform(double x, double y) { X = x; Y = y; } internal override D2.Matrix M => new D2.Matrix((float)X, 0, 0, (float)Y, 0, 0); }
    internal class RotateTransform : Transform { public double A; public RotateTransform(double a) { A = a; } internal override D2.Matrix M { get { var m = new D2.Matrix(); m.Rotate((float)A); return m; } } }
    internal class TranslateTransform : Transform { public double X, Y; public TranslateTransform(double x, double y) { X = x; Y = y; } internal override D2.Matrix M => new D2.Matrix(1, 0, 0, 1, (float)X, (float)Y); }
    internal class TransformGroup : Transform
    {
        public List<Transform> Children { get; } = new List<Transform>();
        internal override D2.Matrix M { get { var m = new D2.Matrix(); foreach (Transform t in Children) m.Multiply(t.M, D2.MatrixOrder.Append); return m; } }
    }

    /// An outline from the short path language: M L H V Q C A Z, absolute.
    internal class Geometry
    {
        internal readonly D2.GraphicsPath Path = new D2.GraphicsPath(D2.FillMode.Alternate);

        public static Geometry Parse(string data)
        {
            var g = new Geometry();
            string[] t = Regex.Matches(data, "[A-Za-z]|-?[0-9]*\\.?[0-9]+").Cast<Match>().Select(m => m.Value).ToArray();
            int i = 0; char c = 'M'; float x = 0, y = 0, sx = 0, sy = 0;
            float N() => float.Parse(t[i++], CultureInfo.InvariantCulture);
            while (i < t.Length)
            {
                if (char.IsLetter(t[i][0])) c = t[i++][0];
                else if (c == 'M') c = 'L';
                float x0 = x, y0 = y;
                switch (c)
                {
                    case 'F': g.Path.FillMode = N() == 1 ? D2.FillMode.Winding : D2.FillMode.Alternate; break;
                    case 'M': g.Path.StartFigure(); sx = x = N(); sy = y = N(); break;
                    case 'L': x = N(); y = N(); g.Path.AddLine(x0, y0, x, y); break;
                    case 'H': x = N(); g.Path.AddLine(x0, y0, x, y); break;
                    case 'V': y = N(); g.Path.AddLine(x0, y0, x, y); break;
                    case 'Q': { float a = N(), b = N(); x = N(); y = N(); g.Path.AddBezier(x0, y0, x0 + (a - x0) * 2 / 3, y0 + (b - y0) * 2 / 3, x + (a - x) * 2 / 3, y + (b - y) * 2 / 3, x, y); break; }
                    case 'C': { float a = N(), b = N(), d = N(), e = N(); x = N(); y = N(); g.Path.AddBezier(x0, y0, a, b, d, e, x, y); break; }
                    case 'A': { double rx = N(), ry = N(); N(); bool large = N() != 0, sweep = N() != 0; x = N(); y = N(); Arc(g.Path, x0, y0, rx, ry, large, sweep, x, y); break; }
                    case 'Z': g.Path.CloseFigure(); x = sx; y = sy; break;
                    default: throw new FormatException("path command " + c);
                }
            }
            return g;
        }

        private static void Arc(D2.GraphicsPath p, double x0, double y0, double rx, double ry, bool large, bool sweep, double x1, double y1)
        {
            double dx = (x0 - x1) / 2 / rx, dy = (y0 - y1) / 2 / ry, q = dx * dx + dy * dy;
            if (q > 1) { double k = Math.Sqrt(q); rx *= k; ry *= k; dx /= k; dy /= k; q = 1; }
            double f = Math.Sqrt(Math.Max(0, 1 / q - 1)) * (large == sweep ? -1 : 1), cx = f * dy, cy = -f * dx;
            double a = Math.Atan2(dy - cy, dx - cx), b = Math.Atan2(-dy - cy, -dx - cx) - a;
            if (sweep && b < 0) b += Math.PI * 2; if (!sweep && b > 0) b -= Math.PI * 2;
            p.AddArc((float)((x0 + x1) / 2 + (cx - 1) * rx), (float)((y0 + y1) / 2 + (cy - 1) * ry), (float)rx * 2, (float)ry * 2, (float)(a * 180 / Math.PI), (float)(b * 180 / Math.PI));
        }
    }

    internal class FontFamily { internal readonly string[] Names; public FontFamily(string names) { Names = names.Split(',').Select(n => n.Trim()).ToArray(); } }

    internal class Typeface
    {
        internal class Face { public D.FontFamily Family; public D.FontStyle Style; public float Up => (float)Family.GetCellAscent(Style) / Family.GetEmHeight(Style); }
        internal readonly Face Latin, Asian;
        private static readonly Dictionary<string, D.FontFamily> found = new Dictionary<string, D.FontFamily>();

        public Typeface(FontFamily f, int style, FontWeight w, int stretch)
        {
            Latin = Pick(w, w == FontWeight.Black ? "Segoe UI Black" : w == FontWeight.SemiBold ? "Segoe UI Semibold" : null, f.Names.Concat(new[] { "Arial" }));
            Asian = Pick(w, null, new[] { "Yu Gothic UI", "Meiryo", "MS Gothic" }.Concat(f.Names));
        }

        private static Face Pick(FontWeight w, string exact, IEnumerable<string> names)
        {
            D.FontFamily own = exact != null ? Family(exact) : null;
            if (own != null) return Styled(own, w == FontWeight.Black);
            return Styled(names.Select(Family).FirstOrDefault(x => x != null) ?? D.FontFamily.GenericSansSerif, w != FontWeight.Normal);
        }
        private static Face Styled(D.FontFamily f, bool bold)
        {
            foreach (D.FontStyle s in bold ? new[] { D.FontStyle.Bold, D.FontStyle.Regular } : new[] { D.FontStyle.Regular, D.FontStyle.Bold })
                if (f.IsStyleAvailable(s)) return new Face { Family = f, Style = s };
            return new Face { Family = D.FontFamily.GenericSansSerif, Style = D.FontStyle.Regular };
        }
        private static D.FontFamily Family(string name)
        {
            if (!found.TryGetValue(name, out D.FontFamily f)) try { found[name] = f = new D.FontFamily(name); } catch (ArgumentException) { found[name] = f = null; }
            return f;
        }
        internal Face For(char c) => c >= 0x2E80 && c != 0xFFFD ? Asian : Latin;
    }

    internal class FormattedText
    {
        private readonly string text; private readonly Typeface face; private readonly double size;
        internal readonly Brush Brush;
        public TextTrimming Trimming; public double MaxTextWidth = double.MaxValue, LineHeight; public int MaxLineCount = int.MaxValue;
        private static readonly D.StringFormat Tight = new D.StringFormat(D.StringFormat.GenericTypographic) { FormatFlags = D.StringFormat.GenericTypographic.FormatFlags | D.StringFormatFlags.MeasureTrailingSpaces | D.StringFormatFlags.NoWrap };
        private static readonly D.Graphics ruler = D.Graphics.FromImage(new D.Bitmap(8, 8));

        public FormattedText(string s, CultureInfo c, FlowDirection f, Typeface face, double size, Brush b, double dpi) { text = s; this.face = face; this.size = size; Brush = b; }

        private static IEnumerable<(string, Typeface.Face)> Runs(string s, Typeface face)
        {
            for (int i = 0; i < s.Length;)
            {
                Typeface.Face f = face.For(s[i]); int j = i + 1;
                while (j < s.Length && (face.For(s[j]) == f || char.IsLowSurrogate(s[j]))) j++;
                yield return (s.Substring(i, j - i), f); i = j;
            }
        }
        private double Measure(string s)
        {
            double w = 0;
            // measured large, so that small sizes are not rounded to whole pixels
            foreach (var (run, f) in Runs(s, face)) using (var font = new D.Font(f.Family, 100f, f.Style, D.GraphicsUnit.Pixel)) w += ruler.MeasureString(run, font, new D.PointF(0, 0), Tight).Width * size / 100;
            return w;
        }

        private List<string> lines;
        private List<string> Lines()
        {
            if (lines != null) return lines;
            lines = new List<string>();
            string rest = text.Replace("\r", "");
            while (rest.Length > 0 && lines.Count < MaxLineCount)
            {
                bool last = lines.Count == MaxLineCount - 1;
                int hard = rest.IndexOf('\n'); string s = hard >= 0 ? rest.Substring(0, hard) : rest;
                if (MaxTextWidth == double.MaxValue || Measure(s) <= MaxTextWidth) { lines.Add(s); rest = hard >= 0 ? rest.Substring(hard + 1) : ""; continue; }
                int lo = 1, hi = s.Length;   // the longest start that fits
                double room = MaxTextWidth - (last ? Measure("…") : 0);
                while (lo < hi) { int m = (lo + hi + 1) / 2; if (Measure(s.Substring(0, m)) <= room) lo = m; else hi = m - 1; }
                if (last) { lines.Add(s.Substring(0, lo).TrimEnd() + "…"); break; }
                int cut = lo;
                while (cut > 0 && s[cut] != ' ' && s[cut] < 0x2E80 && s[cut - 1] < 0x2E80 && s[cut - 1] != ' ') cut--;
                if (cut == 0) cut = lo;
                lines.Add(s.Substring(0, cut).TrimEnd()); rest = rest.Substring(cut).TrimStart(' ');
            }
            return lines;
        }
        private double Step => LineHeight > 0 ? LineHeight : size * 1.33;
        public double Width => Lines().Select(l => Measure(l.TrimEnd())).DefaultIfEmpty(0).Max();
        public double WidthIncludingTrailingWhitespace => Lines().Select(Measure).DefaultIfEmpty(0).Max();
        public double Height => Math.Max(1, Lines().Count) * Step;

        public Geometry BuildGeometry(Point at)
        {
            var g = new Geometry(); g.Path.FillMode = D2.FillMode.Winding;
            double y = at.Y + (Step - size * 1.33) / 2 + size * 1.079;
            foreach (string l in Lines())
            {
                double x = at.X;
                foreach (var (run, f) in Runs(l, face)) { g.Path.AddString(run, f.Family, (int)f.Style, (float)size, new D.PointF((float)x, (float)(y - f.Up * size)), Tight); x += Measure(run); }
                y += Step;
            }
            return g;
        }
    }

    internal class DrawingVisual
    {
        internal readonly List<Action<D.Graphics>> Steps = new List<Action<D.Graphics>>();
        public DrawingContext RenderOpen() => new DrawingContext(Steps);
    }

    internal class DrawingContext : IDisposable
    {
        private readonly List<Action<D.Graphics>> steps;
        private readonly Stack<D2.GraphicsState> states = new Stack<D2.GraphicsState>();
        internal DrawingContext(List<Action<D.Graphics>> s) { steps = s; }
        public void Dispose() { }

        public void PushTransform(Transform t) => steps.Add(g => { states.Push(g.Save()); g.MultiplyTransform(t.M); });
        public void PushClip(Geometry o) => steps.Add(g => { states.Push(g.Save()); g.SetClip(o.Path, D2.CombineMode.Intersect); });
        public void Pop() => steps.Add(g => g.Restore(states.Pop()));
        public void DrawImage(BitmapSource img, Rect r) => steps.Add(g => Draw(g, img, new Rect(0, 0, 1, 1), r));
        public void DrawText(FormattedText t, Point at) => DrawGeometry(t.Brush, null, t.BuildGeometry(at));
        public void DrawGeometry(Brush b, Pen p, Geometry o) => steps.Add(g => Shape(g, b, p, o.Path, null));
        public void DrawEllipse(Brush b, Pen p, Point c, double rx, double ry)
        {
            var r = new Rect(c.X - rx, c.Y - ry, rx * 2, ry * 2);
            steps.Add(g => { using (var o = new D2.GraphicsPath()) { o.AddEllipse(r.F); Shape(g, b, p, o, r); } });
        }
        public void DrawRectangle(Brush b, Pen p, Rect r) => DrawRoundedRectangle(b, p, r, 0, 0);
        public void DrawRoundedRectangle(Brush b, Pen p, Rect r, double rx, double ry) => steps.Add(g =>
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            if (rx <= 0 && p == null && b is ImageBrush i) { Draw(g, i.Image, i.Viewbox, r); return; }
            using (var o = new D2.GraphicsPath())
            {
                if (rx <= 0) o.AddRectangle(r.F);
                else
                {
                    float w = (float)Math.Min(rx * 2, r.Width), h = (float)Math.Min(ry * 2, r.Height), x = (float)r.X, y = (float)r.Y, e = x + (float)r.Width - w, d = y + (float)r.Height - h;
                    o.AddArc(x, y, w, h, 180, 90); o.AddArc(e, y, w, h, 270, 90); o.AddArc(e, d, w, h, 0, 90); o.AddArc(x, d, w, h, 90, 90); o.CloseFigure();
                }
                Shape(g, b, p, o, r);
            }
        });

        private static void Draw(D.Graphics g, BitmapSource img, Rect part, Rect to)
        {
            using (var edge = new DI.ImageAttributes())
            {
                edge.SetWrapMode(D2.WrapMode.TileFlipXY);   // else the edges fade into nothing
                D.RectangleF f = to.F;
                g.DrawImage(img.Bitmap, new[] { new D.PointF(f.Left, f.Top), new D.PointF(f.Right, f.Top), new D.PointF(f.Left, f.Bottom) },
                    new D.RectangleF((float)(part.X * img.PixelWidth), (float)(part.Y * img.PixelHeight), (float)(part.Width * img.PixelWidth), (float)(part.Height * img.PixelHeight)), D.GraphicsUnit.Pixel, edge);
            }
        }

        private static void Shape(D.Graphics g, Brush b, Pen p, D2.GraphicsPath o, Rect? around)
        {
            Rect r = around ?? default;
            if (around == null && (b is LinearGradientBrush || b is RadialGradientBrush || b is ImageBrush)) { D.RectangleF f = o.GetBounds(); r = new Rect(f.X, f.Y, f.Width, f.Height); }
            switch (b)
            {
                case SolidColorBrush s: using (var x = new D.SolidBrush(s.Color.F)) g.FillPath(x, o); break;
                case LinearGradientBrush l:
                {
                    double a = l.Angle * Math.PI / 180; float cx = (float)Math.Round(Math.Cos(a), 5), cy = (float)Math.Round(Math.Sin(a), 5), far = Math.Abs(cx) + Math.Abs(cy) + .1f, all = far + .1f;
                    using (var x = new D2.LinearGradientBrush(new D.PointF(-.1f * cx, -.1f * cy), new D.PointF(far * cx, far * cy), l.A.F, l.B.F))
                    {
                        // before the start and after the end the colours stay as they are
                        x.InterpolationColors = new D2.ColorBlend { Colors = new[] { l.A.F, l.A.F, l.B.F, l.B.F }, Positions = new[] { 0, .1f / all, 1.1f / all, 1 } };
                        x.Transform = new D2.Matrix((float)r.Width, 0, 0, (float)r.Height, (float)r.X, (float)r.Y);
                        g.FillPath(x, o);
                    }
                    break;
                }
                case RadialGradientBrush c:
                    using (var x = new D.SolidBrush(c.B.F)) g.FillPath(x, o);
                    using (var disc = new D2.GraphicsPath())
                    {
                        disc.AddEllipse(r.F);
                        using (var x = new D2.PathGradientBrush(disc) { CenterColor = c.A.F, SurroundColors = new[] { c.B.F } }) g.FillPath(x, disc);
                    }
                    break;
                case ImageBrush i:
                {
                    // Drawn at its final size first: brushes are scaled badly.
                    float[] m = g.Transform.Elements; float kx = Math.Abs(m[0]), ky = Math.Abs(m[3]);
                    int w = Math.Max(1, (int)Math.Ceiling(r.Width * kx)), h = Math.Max(1, (int)Math.Ceiling(r.Height * ky));
                    using (var fit = new D.Bitmap(w, h, DI.PixelFormat.Format32bppArgb))
                    {
                        using (D.Graphics q = D.Graphics.FromImage(fit)) { RenderTargetBitmap.Best(q); Draw(q, i.Image, i.Viewbox, new Rect(0, 0, w, h)); }
                        using (var x = new D.TextureBrush(fit, D2.WrapMode.TileFlipXY)) { x.Transform = new D2.Matrix((float)r.Width / w, 0, 0, (float)r.Height / h, (float)r.X, (float)r.Y); g.FillPath(x, o); }
                    }
                    break;
                }
            }
            if (p != null) using (var x = new D.Pen(((SolidColorBrush)p.Brush).Color.F, (float)p.Thickness) { LineJoin = D2.LineJoin.Round, StartCap = D2.LineCap.Round, EndCap = D2.LineCap.Round }) { if (p.DashStyle != null) { x.DashPattern = p.DashStyle.Dashes.Select(d => (float)d).ToArray(); x.StartCap = x.EndCap = D2.LineCap.Flat; } g.DrawPath(x, o); }
        }
    }

    internal enum PixelFormat { Any }
    internal static class PixelFormats { public const PixelFormat Bgra32 = PixelFormat.Any, Pbgra32 = PixelFormat.Any, Bgr24 = PixelFormat.Any, Bgr32 = PixelFormat.Any; }
}

namespace System.Windows.Media.Imaging
{
    public class BitmapSource
    {
        internal PixelFormat Format => PixelFormat.Any;
        internal D.Bitmap Bitmap;
        public int PixelWidth => Bitmap.Width;
        public int PixelHeight => Bitmap.Height;
        public void Freeze() { }

        // The pixels are not in the game's own memory, so its garbage collector has to be reminded of them.
        private static long held;
        internal void Hold(D.Bitmap b)
        {
            Bitmap = b;
            size = (long)b.Width * b.Height * 4;
            if (System.Threading.Interlocked.Add(ref held, size) > 500_000_000) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        }
        private long size;
        internal static BitmapSource Create(int w, int h, double dpiX, double dpiY, PixelFormat f, object palette, byte[] px, int stride)
        {
            var b = new D.Bitmap(w, h, DI.PixelFormat.Format32bppArgb); DI.BitmapData d = b.LockBits(new D.Rectangle(0, 0, w, h), DI.ImageLockMode.WriteOnly, DI.PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < h; y++) Marshal.Copy(px, y * stride, d.Scan0 + y * d.Stride, w * 4); } finally { b.UnlockBits(d); }
            var s = new BitmapSource(); s.Hold(b); return s;
        }
        /// Gives the pixels back at once, for pictures that are made many times a second.
        internal void Free() { if (size == 0) return; System.Threading.Interlocked.Add(ref held, -size); size = 0; Bitmap.Dispose(); GC.SuppressFinalize(this); }
        ~BitmapSource() { System.Threading.Interlocked.Add(ref held, -size); if (size > 0) Bitmap.Dispose(); }

        /// Rows from the top, 4 bytes each: blue, green, red, alpha.
        public void CopyPixels(byte[] to, int stride, int at)
        {
            DI.BitmapData d = Bitmap.LockBits(new D.Rectangle(0, 0, PixelWidth, PixelHeight), DI.ImageLockMode.ReadOnly, DI.PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < PixelHeight; y++) Marshal.Copy(d.Scan0 + y * d.Stride, to, at + y * stride, PixelWidth * 4); }
            finally { Bitmap.UnlockBits(d); }
        }

        internal static D.Bitmap Scaled(D.Image from, int w, int h)
        {
            var b = new D.Bitmap(w, h, DI.PixelFormat.Format32bppArgb);
            using (D.Graphics g = D.Graphics.FromImage(b))
            using (var edge = new DI.ImageAttributes())
            {
                RenderTargetBitmap.Best(g);
                g.CompositingMode = D2.CompositingMode.SourceCopy;
                edge.SetWrapMode(D2.WrapMode.TileFlipXY);
                g.DrawImage(from, new D.Rectangle(0, 0, w, h), 0, 0, from.Width, from.Height, D.GraphicsUnit.Pixel, edge);
            }
            return b;
        }

        private UnityEngine.Texture2D texture;
        /// For the game's own pages.
        internal UnityEngine.Texture2D Texture
        {
            get
            {
                if (texture != null) return texture;
                Textures.Add(texture = Copy());
                return texture;
            }
        }
        /// Another one, for whoever wants to give it back.
        internal UnityEngine.Texture2D Copy()
        {
                var px = new byte[PixelWidth * PixelHeight * 4]; var flip = new byte[px.Length]; int row = PixelWidth * 4;
                CopyPixels(px, row, 0);
                for (int y = 0; y < PixelHeight; y++) Buffer.BlockCopy(px, y * row, flip, (PixelHeight - 1 - y) * row, row);
                var made = new UnityEngine.Texture2D(PixelWidth, PixelHeight, UnityEngine.TextureFormat.BGRA32, true) { hideFlags = UnityEngine.HideFlags.HideAndDontSave, wrapMode = UnityEngine.TextureWrapMode.Clamp, filterMode = UnityEngine.FilterMode.Trilinear };
                made.SetPixelData(flip, 0);
                made.Apply(true, true);
                return made;
        }
        /// Everything made since the editor was opened; given back when another item is.
        internal static readonly List<UnityEngine.Texture2D> Textures = new List<UnityEngine.Texture2D>();
    }

    internal class RenderTargetBitmap : BitmapSource
    {
        public RenderTargetBitmap(int w, int h, double dx, double dy, PixelFormat f) => Hold(new D.Bitmap(w, h, DI.PixelFormat.Format32bppArgb));
        public void Render(DrawingVisual v) { using (D.Graphics g = D.Graphics.FromImage(Bitmap)) { Best(g); foreach (var step in v.Steps) step(g); } }
        internal static void Best(D.Graphics g)
        {
            g.SmoothingMode = D2.SmoothingMode.AntiAlias; g.InterpolationMode = D2.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = D2.PixelOffsetMode.HighQuality; g.CompositingQuality = D2.CompositingQuality.HighQuality;
        }
    }

    internal class TransformedBitmap : BitmapSource
    {
        public TransformedBitmap(BitmapSource from, ScaleTransform s) => Hold(Scaled(from.Bitmap, Math.Max(1, (int)Math.Round(from.PixelWidth * s.X)), Math.Max(1, (int)Math.Round(from.PixelHeight * s.Y))));
    }
    /// All pictures here have the same format.
    internal class FormatConvertedBitmap : BitmapSource { private readonly BitmapSource from; public FormatConvertedBitmap(BitmapSource b, PixelFormat f, object palette, double alpha) { from = b; Bitmap = b.Bitmap; } }

    internal class BitmapFrame : BitmapSource
    {
        internal BitmapSource From;
        public static BitmapFrame Create(BitmapSource b) => new BitmapFrame { From = b, Bitmap = b.Bitmap };
    }
    internal enum BitmapCreateOptions { IgnoreColorProfile }
    internal enum BitmapCacheOption { OnLoad }
    internal class BitmapDecoder
    {
        public List<BitmapFrame> Frames = new List<BitmapFrame>();
        public static BitmapDecoder Create(Stream s, BitmapCreateOptions o, BitmapCacheOption c)
        {
            var d = new BitmapDecoder(); var f = new BitmapFrame();
            using (D.Image i = D.Image.FromStream(s)) f.Hold(BitmapSource.Scaled(i, i.Width, i.Height));
            d.Frames.Add(f);
            return d;
        }
    }
    internal class BitmapImage : BitmapSource
    {
        public BitmapCacheOption CacheOption; public BitmapCreateOptions CreateOptions; public int DecodePixelWidth, DecodePixelHeight; public Stream StreamSource;
        public void BeginInit() { }
        public void EndInit()
        {
            using (D.Image i = D.Image.FromStream(StreamSource))
            {
                double k = DecodePixelHeight > 0 ? (double)DecodePixelHeight / i.Height : DecodePixelWidth > 0 ? (double)DecodePixelWidth / i.Width : 1;
                Hold(Scaled(i, Math.Max(1, (int)Math.Round(i.Width * k)), Math.Max(1, (int)Math.Round(i.Height * k))));
            }
            StreamSource = null;
        }
    }

    internal class PngBitmapEncoder { public List<BitmapFrame> Frames = new List<BitmapFrame>(); public void Save(Stream s) => Frames[0].Bitmap.Save(s, DI.ImageFormat.Png); }
    internal class JpegBitmapEncoder
    {
        public int QualityLevel; public List<BitmapFrame> Frames = new List<BitmapFrame>();
        public void Save(Stream s)
        {
            var e = new DI.EncoderParameters(1); e.Param[0] = new DI.EncoderParameter(DI.Encoder.Quality, (long)QualityLevel);
            Frames[0].Bitmap.Save(s, DI.ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), e);
        }
    }
}

namespace System.Windows.Media.Media3D
{
    internal struct Point3D { public double X, Y, Z; public Point3D(double x, double y, double z) { X = x; Y = y; Z = z; } }
    internal struct Vector3D { public double X, Y, Z; public Vector3D(double x, double y, double z) { X = x; Y = y; Z = z; } }
    internal class Point3DCollection : List<Point3D> { public Point3DCollection(int n = 0) : base(n) { } }
    internal class Vector3DCollection : List<Vector3D> { public Vector3DCollection(int n = 0) : base(n) { } }
    internal class MeshGeometry3D
    {
        public Point3DCollection Positions = new Point3DCollection(); public Vector3DCollection Normals = new Vector3DCollection();
        public PointCollection TextureCoordinates = new PointCollection(); public Int32Collection TriangleIndices = new Int32Collection();
        public void Freeze() { }
    }
    internal abstract class Material { }
    internal class DiffuseMaterial : Material { public Brush Brush; public Color Color = Colors.White; public DiffuseMaterial(Brush b) { Brush = b; } }
    internal class SpecularMaterial : Material { public Brush Brush; public double Power; public SpecularMaterial(Brush b, double p) { Brush = b; Power = p; } }
    internal class MaterialGroup : Material { public List<Material> Children = new List<Material>(); }
    internal class GeometryModel3D { public MeshGeometry3D Geometry; public Material Material, BackMaterial; public GeometryModel3D(MeshGeometry3D g, Material m) { Geometry = g; Material = m; } }
    internal class Model3DGroup { public List<GeometryModel3D> Children = new List<GeometryModel3D>(); }
}
namespace System.Windows.Media
{
    internal class PointCollection : List<Point> { public PointCollection(int n = 0) : base(n) { } }
    internal class Int32Collection : List<int> { public Int32Collection() { } public Int32Collection(IEnumerable<int> i) : base(i) { } }
}

namespace System.Web.Script.Serialization
{
    internal class JavaScriptSerializer
    {
        public int MaxJsonLength, RecursionLimit;
        public object DeserializeObject(string json) => Plain(Hshop.MiniJson.Parse(json) ?? throw new Exception("item.json is not valid JSON"));
        private static object Plain(object o)
        {
            if (o is Dictionary<string, object> d) return d.ToDictionary(k => k.Key, k => Plain(k.Value));
            if (o is List<object> l) return l.Select(Plain).ToArray();
            return o;
        }
    }
}

namespace Microsoft.VisualBasic.FileIO
{
    internal enum UIOption { OnlyErrorDialogs }
    internal enum RecycleOption { SendToRecycleBin }

    internal static class FileSystem
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Op { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr names; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperationW(ref Op op);

        public static void DeleteDirectory(string path, UIOption u, RecycleOption r) => ToBin(path);
        public static void DeleteFile(string path, UIOption u, RecycleOption r) => ToBin(path);
        private static void ToBin(string path)
        {
            var op = new Op { func = 3, from = Path.GetFullPath(path) + "\0", flags = 0x40 | 0x10 | 0x4 | 0x400 };   // to the bin, without questions or windows
            int e = SHFileOperationW(ref op);
            if (e != 0 || op.aborted) throw new IOException(Path.GetFileName(path) + " could not be moved to the Recycle Bin.");
        }
    }
}

namespace ItemMaker
{
    using System.Windows;
    using System.Windows.Media;

    internal static class Ui
    {
        public static SolidColorBrush Brush(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        public static readonly Brush Panel = Brush("#F9E7EC");

        public static ImageBrush Crop(BitmapSource img, double aspect, double y = .5)
        {
            double a = (double)img.PixelWidth / img.PixelHeight, w = a > aspect ? aspect / a : 1, h = a > aspect ? 1 : a / aspect;
            return new ImageBrush(img) { Viewbox = new Rect((1 - w) / 2, (1 - h) * y, w, h) };
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource> filled = new System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource>();

        /// The picture on paper: see-through parts are filled.
        public static BitmapSource OnPaper(BitmapSource img, Color paper)
        {
            if (filled.TryGetValue(img, out BitmapSource done)) return done;
            int w = img.PixelWidth, h = img.PixelHeight; var px = new byte[w * h * 4]; img.CopyPixels(px, w * 4, 0);
            bool clear = false; for (int i = 3; i < px.Length && !clear; i += 4) clear = px[i] < 255;
            done = img;
            if (clear)
            {
                done = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                using (D.Graphics g = D.Graphics.FromImage(done.Bitmap)) { g.Clear(D.Color.FromArgb(paper.R, paper.G, paper.B)); g.DrawImage(img.Bitmap, new D.Rectangle(0, 0, w, h), 0, 0, w, h, D.GraphicsUnit.Pixel); }
            }
            filled.Add(img, done);
            return done;
        }

        public static Color Average(BitmapSource img, double shade)
        {
            var small = new TransformedBitmap(img, new ScaleTransform(Math.Min(1, 24.0 / img.PixelWidth), Math.Min(1, 24.0 / img.PixelHeight)));
            var px = new byte[small.PixelWidth * small.PixelHeight * 4];
            small.CopyPixels(px, small.PixelWidth * 4, 0);
            double r = 0, g = 0, b = 0, k = shade * 4 / px.Length;
            for (int i = 0; i < px.Length; i += 4) { b += px[i]; g += px[i + 1]; r += px[i + 2]; }
            return Color.FromRgb((byte)(r * k), (byte)(g * k), (byte)(b * k));
        }
    }
}
