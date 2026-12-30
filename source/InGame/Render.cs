using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using UnityEngine;

namespace ItemMaker
{
    /// Draws the editor's 3D shapes, pixel by pixel. That is quick enough for one object, looks the same as in the desktop program,
    /// and needs none of the game's shaders, lights or cameras.
    internal static class Render
    {
        private class Tex { public byte[] px; public int w, h; }
        private static readonly ConditionalWeakTable<BitmapSource, List<Tex>> known = new ConditionalWeakTable<BitmapSource, List<Tex>>();

        /// The picture and smaller versions of it, for clean edges at any distance.
        private static List<Tex> Levels(BitmapSource b) => known.GetValue(b, s =>
        {
            var l = new List<Tex>(); var t = new Tex { w = s.PixelWidth, h = s.PixelHeight, px = new byte[s.PixelWidth * s.PixelHeight * 4] };
            s.CopyPixels(t.px, t.w * 4, 0); l.Add(t);
            while (t.w > 2 && t.h > 2)
            {
                var n = new Tex { w = t.w / 2, h = t.h / 2 }; n.px = new byte[n.w * n.h * 4];
                for (int y = 0; y < n.h; y++)
                    for (int x = 0; x < n.w; x++)
                    {
                        int a = (y * 2 * t.w + x * 2) * 4, o = (y * n.w + x) * 4, c = a + t.w * 4, sum = t.px[a + 3] + t.px[a + 7] + t.px[c + 3] + t.px[c + 7];
                        for (int k = 0; k < 3; k++) n.px[o + k] = sum == 0 ? t.px[a + k] : (byte)((t.px[a + k] * t.px[a + 3] + t.px[a + 4 + k] * t.px[a + 7] + t.px[c + k] * t.px[c + 3] + t.px[c + 4 + k] * t.px[c + 7]) / sum);
                        n.px[o + 3] = (byte)(sum / 4);
                    }
                l.Add(t = n);
            }
            return l;
        });

        private class Layer { public bool shine; public float r, g, b, a, power; public List<Tex> tex; public float u, v, du, dv; public bool tile; }

        private static List<Layer> Layers(System.Windows.Media.Media3D.Material m)
        {
            var l = new List<Layer>();
            void Add(System.Windows.Media.Media3D.Material x)
            {
                if (x is MaterialGroup g) { foreach (var c in g.Children) Add(c); return; }
                System.Windows.Media.Brush b = x is DiffuseMaterial d ? d.Brush : ((SpecularMaterial)x).Brush;
                var y = new Layer { shine = x is SpecularMaterial, power = x is SpecularMaterial s ? (float)s.Power : 0, r = 1, g = 1, b = 1, a = 1 };
                if (b is SolidColorBrush c1) { y.r = c1.Color.R / 255f; y.g = c1.Color.G / 255f; y.b = c1.Color.B / 255f; y.a = c1.Color.A / 255f; }
                else if (b is ImageBrush i)
                {
                    y.tex = Levels(i.Image); y.tile = i.TileMode == TileMode.Tile;
                    y.u = (float)i.Viewbox.X; y.v = (float)i.Viewbox.Y; y.du = (float)i.Viewbox.Width; y.dv = (float)i.Viewbox.Height;
                    var tint = ((x as DiffuseMaterial)?.Color) ?? Colors.White;
                    y.r = tint.R / 255f; y.g = tint.G / 255f; y.b = tint.B / 255f;
                }
                l.Add(y);
            }
            Add(m);
            return l;
        }

        /// Seen from `away` along the Z axis with 30 degrees across, after turning about Y and tipping about X. Rows from the bottom.
        public static Color32[] Draw(Model3DGroup model, int w, int h, double away, double turn, double tip, Color32? back, int fine)
        {
            int W = w * fine, H = h * fine;
            var col = new Vector4[W * H]; var zb = new float[W * H];   // colour times alpha; 1/z, larger is nearer
            if (back is Color32 bg) { var c = new Vector4(bg.r / 255f, bg.g / 255f, bg.b / 255f, 1); for (int i = 0; i < col.Length; i++) col[i] = c; }
            float ct = (float)Math.Cos(turn * Math.PI / 180), st = (float)Math.Sin(turn * Math.PI / 180), cp = (float)Math.Cos(tip * Math.PI / 180), sp = (float)Math.Sin(tip * Math.PI / 180);
            float f = (float)(W / 2.0 / Math.Tan(Math.PI / 12)), dist = (float)away;
            Vector3 Turn(double x, double y, double z) { float a = (float)x * ct + (float)z * st, c = -(float)x * st + (float)z * ct; return new Vector3(a, (float)y * cp - c * sp, (float)y * sp + c * cp); }
            Vector3 sun = new Vector3(.35f, .5f, 1).normalized;

            foreach (GeometryModel3D g in model.Children)
            {
                MeshGeometry3D m = g.Geometry; int n = m.Positions.Count;
                if (n == 0) continue;
                var p = new Vector3[n]; var q = new Vector3[n]; var nr = new Vector3[n]; var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    p[i] = Turn(m.Positions[i].X, m.Positions[i].Y, m.Positions[i].Z);
                    float iz = 1 / Mathf.Max(.05f, dist - p[i].z);
                    q[i] = new Vector3(W / 2f + p[i].x * f * iz, H / 2f + p[i].y * f * iz, iz);
                    if (i < m.TextureCoordinates.Count) uv[i] = new Vector2((float)m.TextureCoordinates[i].X, (float)m.TextureCoordinates[i].Y);
                }
                List<int> t = m.TriangleIndices;
                if (m.Normals.Count == n) for (int i = 0; i < n; i++) nr[i] = Turn(m.Normals[i].X, m.Normals[i].Y, m.Normals[i].Z).normalized;
                else
                {
                    for (int i = 0; i + 2 < t.Count; i += 3) { Vector3 c = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]); nr[t[i]] += c; nr[t[i + 1]] += c; nr[t[i + 2]] += c; }
                    for (int i = 0; i < n; i++) nr[i].Normalize();
                }
                List<Layer> front = g.Material != null ? Layers(g.Material) : null, rear = g.BackMaterial != null ? g.BackMaterial == g.Material ? front : Layers(g.BackMaterial) : null;

                for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    float area = (q[b].x - q[a].x) * (q[c].y - q[a].y) - (q[c].x - q[a].x) * (q[b].y - q[a].y);
                    if (Mathf.Abs(area) < 1e-6f) continue;
                    List<Layer> mat = area > 0 ? front : rear;
                    if (mat == null) continue;
                    float way = area > 0 ? 1 : -1, inv = 1 / area;
                    int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(q[a].x, Mathf.Min(q[b].x, q[c].x)) - .5f)), x1 = Mathf.Min(W - 1, Mathf.FloorToInt(Mathf.Max(q[a].x, Mathf.Max(q[b].x, q[c].x)) - .5f));
                    int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(q[a].y, Mathf.Min(q[b].y, q[c].y)) - .5f)), y1 = Mathf.Min(H - 1, Mathf.FloorToInt(Mathf.Max(q[a].y, Mathf.Max(q[b].y, q[c].y)) - .5f));
                    if (x1 < x0 || y1 < y0) continue;
                    float spread = Mathf.Abs((uv[b].x - uv[a].x) * (uv[c].y - uv[a].y) - (uv[c].x - uv[a].x) * (uv[b].y - uv[a].y)) / Mathf.Abs(area);

                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + .5f, py = y + .5f;
                            float wa = ((q[b].x - px) * (q[c].y - py) - (q[c].x - px) * (q[b].y - py)) * inv, wb = ((q[c].x - px) * (q[a].y - py) - (q[a].x - px) * (q[c].y - py)) * inv, wc = 1 - wa - wb;
                            if (wa < 0 || wb < 0 || wc < 0) continue;
                            float iz = wa * q[a].z + wb * q[b].z + wc * q[c].z; int at = y * W + x;
                            if (iz < zb[at] - 1e-6f) continue;
                            float k = 1 / iz; wa *= q[a].z * k; wb *= q[b].z * k; wc *= q[c].z * k;
                            Vector3 nn = new Vector3(nr[a].x * wa + nr[b].x * wb + nr[c].x * wc, nr[a].y * wa + nr[b].y * wb + nr[c].y * wc, nr[a].z * wa + nr[b].z * wb + nr[c].z * wc) * way;
                            float len = nn.magnitude; if (len > 1e-6f) nn /= len;
                            float lit = .735f + .355f * Mathf.Max(0, Vector3.Dot(nn, sun));
                            float u = uv[a].x * wa + uv[b].x * wb + uv[c].x * wc, v = uv[a].y * wa + uv[b].y * wb + uv[c].y * wc;
                            Vector4 now = col[at]; bool any = false;
                            foreach (Layer l in mat)
                            {
                                if (l.shine)
                                {
                                    Vector3 eye = new Vector3(-(p[a].x * wa + p[b].x * wb + p[c].x * wc), -(p[a].y * wa + p[b].y * wb + p[c].y * wc), dist - (p[a].z * wa + p[b].z * wb + p[c].z * wc)).normalized;
                                    float s = Mathf.Pow(Mathf.Max(0, Vector3.Dot(nn, (eye + sun).normalized)), l.power) * .36f * l.a;
                                    now += new Vector4(l.r * s, l.g * s, l.b * s, now.w < s ? s - now.w : 0); any = true;
                                    continue;
                                }
                                float r = l.r, gr = l.g, bl = l.b, al = l.a;
                                if (l.tex != null) { Sample(l, u, v, spread, out float tr, out float tg, out float tb, out float ta); r *= tr; gr *= tg; bl *= tb; al *= ta; }
                                if (al < .004f) continue;
                                any = true;
                                float z = 1 - al, e = al * lit;
                                now = new Vector4(now.x * z + Mathf.Min(al, r * e), now.y * z + Mathf.Min(al, gr * e), now.z * z + Mathf.Min(al, bl * e), now.w * z + al);
                            }
                            if (any) { col[at] = now; zb[at] = Mathf.Max(zb[at], iz); }
                        }
                }
            }

            var o = new Color32[w * h]; float part = 1f / (fine * fine);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector4 s = default;
                    for (int j = 0; j < fine; j++) for (int i = 0; i < fine; i++) { Vector4 c = col[(y * fine + j) * W + x * fine + i]; s.x += Mathf.Min(1, c.x); s.y += Mathf.Min(1, c.y); s.z += Mathf.Min(1, c.z); s.w += Mathf.Min(1, c.w); }
                    s *= part;
                    if (s.w > .002f) o[y * w + x] = new Color32((byte)(Mathf.Min(1, s.x / s.w) * 255 + .5f), (byte)(Mathf.Min(1, s.y / s.w) * 255 + .5f), (byte)(Mathf.Min(1, s.z / s.w) * 255 + .5f), (byte)(s.w * 255 + .5f));
                }
            return o;
        }

        private static void Sample(Layer l, float u, float v, float spread, out float r, out float g, out float b, out float a)
        {
            if (l.tile) { u -= Mathf.Floor(u); v -= Mathf.Floor(v); } else { u = Mathf.Clamp01(u); v = Mathf.Clamp01(v); }
            u = l.u + u * l.du; v = l.v + v * l.dv;
            float cover = spread * l.du * l.dv * l.tex[0].w * l.tex[0].h;   // picture points per pixel
            int level = 0;
            while (cover > 2 && level + 1 < l.tex.Count) { cover /= 4; level++; }
            Tex t = l.tex[level];
            float fx = u * t.w - .5f, fy = v * t.h - .5f; int x = Mathf.FloorToInt(fx), y = Mathf.FloorToInt(fy); fx -= x; fy -= y;
            int xa = x < 0 ? 0 : x, xb = x + 1 >= t.w ? t.w - 1 : x + 1, ya = (y < 0 ? 0 : y) * t.w, yb = (y + 1 >= t.h ? t.h - 1 : y + 1) * t.w;
            if (xa >= t.w) xa = t.w - 1;
            float sr = 0, sg = 0, sb = 0, sa = 0;
            void Take(int at, float k) { at *= 4; float al = t.px[at + 3] / 255f * k; sb += t.px[at] * al; sg += t.px[at + 1] * al; sr += t.px[at + 2] * al; sa += al; }
            Take(ya + xa, (1 - fx) * (1 - fy)); Take(ya + xb, fx * (1 - fy)); Take(yb + xa, (1 - fx) * fy); Take(yb + xb, fx * fy);
            float n = sa > 0 ? 1 / (sa * 255) : 0; r = sr * n; g = sg * n; b = sb * n; a = sa;
        }
    }

    internal partial class Preview
    {
        /// The shop's picture of a 3D model.
        public static Pic Portrait(Item it)
        {
            bool figure = it.Format.Decor == null;
            int w = figure ? 900 : 800, h = figure ? 1500 : 800;
            Model3DGroup g = Build(it, out double width);
            double seen = Math.Max(1.72 * 1.16 * w / h, width * 1.16), away = seen / 2 / Math.Tan(Math.PI / 12) + width / 2;
            Color32[] px = Render.Draw(g, w, h, away, -20, 7, figure ? new Color32(0xF9, 0xE7, 0xEC, 255) : (Color32?)null, 2);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            byte[] png = t.EncodeToPNG();
            UnityEngine.Object.Destroy(t);
            var b = new BitmapImage(); b.BeginInit(); b.StreamSource = new System.IO.MemoryStream(png); if (h > 1000) b.DecodePixelHeight = 1000; b.EndInit();
            return new Pic { Bytes = png, Ext = ".png", Image = b };
        }

        public Entry Entry; public string Side; public bool Packed;
        private Model3DGroup model; private double tip = 9;
        public bool Empty => model == null;
        public string Hint { get; private set; }

        public void Show(Item it)
        {
            Format f = it.Format;
            tip = Down(it);
            if (f.IsSet) { model = Series(it, Entry, Side); Hint = f.Id == Sets.Cards ? "Add pictures to see your cards here" : "Add pictures to see your prizes here"; return; }
            bool ready = it.UsesShape ? it.Shape != null : it.Cover != null;
            Hint = it.UsesShape ? "Add a 3D model to see it here" : f.Decor != null || f.Silhouette ? "Add a picture to see it here" : "Add a cover to see your item here";
            model = f.Silhouette ? (ready ? Silhouette(it, Packed) : null) : Build(it, out _);
        }

        /// `ready` false: products are shown blank as long as there is no picture.
        public Color32[] Draw(int w, int h, double turn, int fine) => model == null ? null : Render.Draw(model, w, h, 4.3, turn, tip, new Color32(0xF9, 0xE7, 0xEC, 255), fine);
    }
}
