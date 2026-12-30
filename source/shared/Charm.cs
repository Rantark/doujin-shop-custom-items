using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomItems.Shared
{
    /// An acrylic keychain charm cut from a picture with a see-through background: a clear slab that follows the
    /// picture's edge, with a hole for the ring, and the print inside it on a thin white border. Measures as in the
    /// game's own keychains. Metres; seen from the front X runs right, Y up and Z towards the viewer.
    public class Charm
    {
        public class Part
        {
            public readonly List<double> Pos = new List<double>(), Nrm = new List<double>(), Uv = new List<double>();
            public readonly List<int> Tri = new List<int>();
            public int Add(double x, double y, double z, double nx, double ny, double nz, double u = .5, double v = .5)
            {
                Pos.Add(x); Pos.Add(y); Pos.Add(z); Nrm.Add(nx); Nrm.Add(ny); Nrm.Add(nz); Uv.Add(u); Uv.Add(v);
                return Pos.Count / 3 - 1;
            }
            public void Quad(int a, int b, int c, int d) { Tri.AddRange(new[] { a, b, c, a, c, d }); }
        }

        public const string Id = "keychain";
        public const double HoleY = .0593;                       // height of the hole above the foot of the pack
        private const double Cell = .25;                         // everything below is in millimetres
        private const double MaxHeight = 48, MaxWidth = 43, Border = .7, Margin = 1.35, Bevel = .35, Hole = 1.8, Clear = .8, Wall = 1.2;
        /// How wide a bay in the outline is rounded off. Wider ones are only tried to hold separate pieces together.
        private static readonly double[] Bays = { 2.2, 4.5, 8 };
        private const double Half = .0015, PrintZ = -.0006, BackZ = -.0009;

        public Part Faces = new Part(), Edge = new Part(), Print = new Part(), Back = new Part();
        public Part FarFaces = new Part(), FarEdge = new Part(), FarPrint = new Part(), FarBack = new Part();   // simpler, for a distance
        public double HoleX, Width, Height, Low;                 // of the slab; Low is its lowest point
        public double Left, Top, Right, Bottom;                  // the part of the picture the print shows, 0..1 across it, Y down; reaches a little outside
        public bool Dropped;                                     // some pieces were too far away to be held
        public bool Solid;                                       // the picture has no see-through parts

        private int w, h;
        private double[] slab, print;                            // cells inside the edge, negative outside
        private double ox, oy;

        /// alpha: iw x ih values, first row at the top. About 500 on the longer side is plenty.
        /// `hole` false leaves out the tab with the hole: an acrylic stand has no ring to hang it by.
        public static Charm Make(byte[] alpha, int iw, int ih, bool hole = true)
        {
            var on = alpha.Select(a => a > 127).ToArray();
            int[] piece = Outline.Pieces(on, iw, ih, out int[] sizes);
            int all = sizes.Sum();
            if (all == 0) throw new Exception("the picture is empty: every part of it is see-through");
            // Specks of dust would otherwise count as the edge of the picture.
            for (int i = 0; i < on.Length; i++) if (on[i] && sizes[piece[i]] < all * .0004) on[i] = false;
            var c = new Charm { Solid = on.All(x => x), noHole = !hole };
            for (int bay = 0; !c.Cut(on, iw, ih, Bays[bay], bay == Bays.Length - 1); bay = (bay + 1) % Bays.Length) { }
            return c;
        }
        private bool noHole;

        /// False when it does not hold together. With `drop` the loose pieces are then taken out of `on`, to cut it again at the size that fits the rest.
        private bool Cut(bool[] on, int iw, int ih, double bay, bool drop)
        {
            int x0 = iw, x1 = -1, y0 = ih, y1 = -1;
            for (int i = 0; i < on.Length; i++) if (on[i]) { int x = i % iw, y = i / iw; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            double pw = x1 - x0 + 1, ph = y1 - y0 + 1, mm = Math.Min(MaxHeight / ph, MaxWidth / pw), cells = mm / Cell;
            int pad = (int)Math.Ceiling((Border + Margin + bay + Bevel + 2 * Hole + Clear + Wall) / Cell) + 4;
            w = (int)Math.Ceiling(pw * cells) + pad * 2; h = (int)Math.Ceiling(ph * cells) + pad * 2;

            var art = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double px = (x - pad + .5) / cells + x0, py = (y - pad + .5) / cells + y0;
                    if (px >= x0 && py >= y0 && px < x1 + 1 && py < y1 + 1) art[y * w + x] = on[(int)py * iw + (int)px];
                }
            // A line thinner than a cell can be missed; the picture's largest part never is, unless there is nothing else.
            if (!art.Any(a => a)) for (int i = 0; i < on.Length; i++) if (on[i]) art[(int)((i / iw - y0) * cells + pad) * w + (int)((i % iw - x0) * cells + pad)] = true;

            double[] d = Distance(art), body = Body(d, bay);
            int[] parts = Outline.Pieces(body.Select(v => v > 0).ToArray(), w, h, out int[] sizes);
            if (sizes.Length > 1)
            {
                if (!drop) return false;
                var held = new int[sizes.Length];
                for (int i = 0; i < art.Length; i++) if (art[i]) held[parts[i]]++;
                int best = Array.IndexOf(held, held.Max());
                for (int i = 0; i < on.Length; i++)
                    if (on[i])
                    {
                        int k = Math.Min(h - 1, (int)((i / iw - y0 + .5) * cells + pad)) * w + Math.Min(w - 1, (int)((i % iw - x0 + .5) * cells + pad));
                        if (parts[k] != best) on[i] = false;
                    }
                Dropped = true;
                return false;
            }

            // The hole goes above the print, near the middle of its weight, where the picture reaches up high.
            double sum = 0, n = 0;
            for (int i = 0; i < art.Length; i++) if (art[i]) { sum += i % w; n++; }
            double mid = sum / n, away = (Border + Clear + Hole) / Cell, lowest = double.MaxValue, bestCost = double.MaxValue, hx = mid, hy = 0;
            var up = new double[w];
            for (int x = 0; x < w; x++)
            {
                up[x] = double.MaxValue;
                for (int y = 1; y < h; y++) if (d[y * w + x] <= away) { double a = d[(y - 1) * w + x], b = d[y * w + x]; up[x] = y - 1 + (a > b ? (a - away) / (a - b) : 1); break; }
                lowest = Math.Min(lowest, up[x]);
            }
            for (int x = pad; x < w - pad; x++)
            {
                if (up[x] > lowest + 10 / Cell) continue;
                double cost = up[x] - lowest + .8 * Math.Abs(x - mid);
                if (cost < bestCost) { bestCost = cost; hx = x; hy = up[x]; }
            }

            if (noHole) slab = Body(d, bay);
            else
            {
                double tab = (Hole + Wall) / Cell;
                var tabbed = (double[])d.Clone();
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tabbed[y * w + x] = Math.Min(tabbed[y * w + x], Math.Sqrt((x - hx) * (x - hx) + (y - hy) * (y - hy)) - tab + (Border + Margin) / Cell);
                slab = Body(tabbed, bay);
                int[] ground = Outline.Pieces(slab.Select(v => v <= 0).ToArray(), w, h, out _);
                for (int i = 0; i < slab.Length; i++) if (slab[i] <= 0 && ground[i] != ground[0]) slab[i] = 1;   // gaps in the slab are filled
            }
            print = d.Select(v => Border / Cell - v).ToArray();

            List<double[]> outer = Around(slab).Where(l => Area(l) > 0).OrderByDescending(Area).First();
            double left = outer.Min(p => p[0]), right = outer.Max(p => p[0]);
            ox = (left + right) / 2; oy = hy;
            HoleX = (hx - ox) * Cell / 1000;
            Width = ((right - left) * Cell + 2 * Bevel) / 1000;
            Low = Y(outer.Max(p => p[1])) - Bevel / 1000;
            Height = Y(outer.Min(p => p[1])) + Bevel / 1000 - Low;

            var prints = Around(print);
            List<double[]> ends = prints.SelectMany(l => l).ToList();
            double pl = ends.Min(p => p[0]), pr = ends.Max(p => p[0]), pt = ends.Min(p => p[1]), pb = ends.Max(p => p[1]);
            Left = ((pl - pad + .5) / cells + x0) / iw; Right = ((pr - pad + .5) / cells + x0) / iw;
            Top = ((pt - pad + .5) / cells + y0) / ih; Bottom = ((pb - pad + .5) / cells + y0) / ih;

            foreach (bool far in new[] { false, true })
            {
                double fine = far ? 1.6 : .3;
                List<double[]> rim = Outline.Simplify(outer, fine);
                List<double[]> hole = noHole ? null : Enumerable.Range(0, far ? 8 : 28).Select(i => -i * 2 * Math.PI / (far ? 8 : 28)).Select(a => new[] { hx + Math.Cos(a) * Hole / Cell, hy + Math.Sin(a) * Hole / Cell }).ToList();
                Part face = far ? FarFaces : Faces, edge = far ? FarEdge : Edge;
                var holes = new List<List<double[]>>(); if (hole != null) holes.Add(hole);
                foreach (int s in new[] { 1, -1 }) Sheet(face, rim, holes, s * Half, s, null);
                Side(edge, rim, far ? new[] { 1, 0, .9, .7, Bevel, .3, -.7, Bevel, -.3, -1, 0, -.9 } : null);
                if (hole != null) Side(edge, hole, new[] { 1, 0, 0, -1, 0, 0.0 });

                double least = (far ? 1.5 : .5) / (Cell * Cell);
                var solid = prints.Where(l => Area(l) > (far ? least : .2 / (Cell * Cell))).Select(l => Outline.Simplify(l, fine)).Where(l => l.Count > 2 && Area(l) > 0).ToList();
                var gaps = prints.Where(l => -Area(l) > least).Select(l => Outline.Simplify(l, fine)).Where(l => l.Count > 2 && Area(l) < 0).ToList();
                double[] at = { pl, pt, pr - pl, pb - pt };
                foreach (var l in solid)
                {
                    // Each gap belongs to the smallest piece around it.
                    var own = gaps.Where(g => solid.Where(o => Inside(g[0], o)).OrderBy(Area).FirstOrDefault() == l).ToList();
                    Sheet(far ? FarPrint : Print, l, own, PrintZ, 1, at);
                    Sheet(far ? FarBack : Back, l, own, BackZ, -1, at);
                }
            }
            return true;
        }

        private double X(double gx) => (gx - ox) * Cell / 1000;
        private double Y(double gy) => HoleY + (oy - gy) * Cell / 1000;

        /// How far (millimetres) a point lies inside the slab or the print; negative outside.
        public double InSlab(double x, double y) => At(slab, x, y);
        public double InPrint(double x, double y) => At(print, x, y);
        private double At(double[] f, double x, double y)
        {
            double gx = x * 1000 / Cell + ox, gy = oy - (y - HoleY) * 1000 / Cell;
            if (gx < 0 || gy < 0 || gx >= w - 1 || gy >= h - 1) return -99;
            int i = (int)gy * w + (int)gx;
            double tx = gx - (int)gx, ty = gy - (int)gy;
            return ((f[i] * (1 - tx) + f[i + 1] * tx) * (1 - ty) + (f[i + w] * (1 - tx) + f[i + w + 1] * tx) * ty) * Cell;
        }
        /// Where on the print's sheet a point lies, 0..1, Y down.
        public void OnPrint(double x, double y, out double u, out double v)
        {
            int n = Print.Pos.Count / 3;
            if (box == null) { box = new[] { 1e9, 1e9, -1e9, -1e9 }; for (int i = 0; i < n; i++) { double a = Print.Pos[i * 3], b = Print.Pos[i * 3 + 1]; box[0] = Math.Min(box[0], a); box[2] = Math.Max(box[2], a); box[1] = Math.Min(box[1], b); box[3] = Math.Max(box[3], b); } }
            u = (x - box[0]) / (box[2] - box[0]); v = (box[3] - y) / (box[3] - box[1]);
        }
        private double[] box;

        /// The slab without its tab: the picture plus a margin, with narrow bays closed so that close pieces hold together.
        private double[] Body(double[] d, double bay)
        {
            double r = (Border + Margin) / Cell;
            bay /= Cell;
            double[] e = Distance(d.Select(v => v > r + bay).ToArray());
            for (int i = 0; i < e.Length; i++) e[i] -= bay;
            return e;
        }

        /// The colour of the header card: the picture's strongest colour, dark enough for white letters. rgba: 4 bytes a pixel.
        public static void Accent(byte[] rgba, out byte r, out byte g, out byte b)
        {
            // Sorted into twelve hues; the one with the most colour in it wins, and neighbours help each other.
            var sums = new double[12, 4];
            for (int i = 0; i + 3 < rgba.Length; i += 4)
            {
                double x = rgba[i], y = rgba[i + 1], z = rgba[i + 2], hi = Math.Max(x, Math.Max(y, z)), span = hi - Math.Min(x, Math.Min(y, z));
                if (span < 40) continue;
                double hue = hi == x ? (y - z) / span + 6 : hi == y ? (z - x) / span + 2 : (x - y) / span + 4, k = rgba[i + 3] / 255.0 * span / 255;
                int at = (int)Math.Round(hue * 2) % 12;
                sums[at, 0] += x * k; sums[at, 1] += y * k; sums[at, 2] += z * k; sums[at, 3] += k;
            }
            int best = Enumerable.Range(0, 12).OrderByDescending(i => sums[i, 3] + (sums[(i + 1) % 12, 3] + sums[(i + 11) % 12, 3]) * .4).First();
            double sum = sums[best, 3], sr = sums[best, 0] / Math.Max(1e-9, sum), sg = sums[best, 1] / Math.Max(1e-9, sum), sb = sums[best, 2] / Math.Max(1e-9, sum);
            if (sum < rgba.Length / 4 * .002) { r = 205; g = 50; b = 80; return; }   // hardly any colour: the game's own red
            // More colour, then darker until white can be read on it.
            double grey = (sr + sg + sb) / 3;
            sr = Math.Max(0, grey + (sr - grey) * 1.5); sg = Math.Max(0, grey + (sg - grey) * 1.5); sb = Math.Max(0, grey + (sb - grey) * 1.5);
            double top = Math.Max(1, Math.Max(sr, Math.Max(sg, sb))) / 225;
            sr /= top; sg /= top; sb /= top;
            while (.2126 * Math.Pow(sr / 255, 2.2) + .7152 * Math.Pow(sg / 255, 2.2) + .0722 * Math.Pow(sb / 255, 2.2) > .2) { sr *= .96; sg *= .96; sb *= .96; }
            r = (byte)sr; g = (byte)sg; b = (byte)sb;
        }

        // ---- shapes

        /// The edges of everything above zero: clockwise on screen around a piece, the other way around a gap.
        private List<List<double[]>> Around(double[] f) { var all = Outline.Loops(f, w, h, 0); foreach (var l in all) l.Reverse(); return all; }

        private static double Area(List<double[]> l) { double a = 0; for (int i = 0; i < l.Count; i++) { var p = l[i]; var q = l[(i + 1) % l.Count]; a += p[0] * q[1] - q[0] * p[1]; } return a / 2; }

        private static bool Inside(double[] p, List<double[]> l)
        {
            bool isIn = false;
            for (int i = 0, j = l.Count - 1; i < l.Count; j = i++)
                if (l[i][1] > p[1] != l[j][1] > p[1] && p[0] < (l[j][0] - l[i][0]) * (p[1] - l[i][1]) / (l[j][1] - l[i][1]) + l[i][0]) isIn = !isIn;
            return isIn;
        }

        /// A flat sheet with gaps, facing the viewer (s = 1) or away.
        private void Sheet(Part to, List<double[]> rim, List<List<double[]>> gaps, double z, int s, double[] uv)
        {
            List<double[]> p = Bridge(rim, gaps);
            int first = to.Pos.Count / 3;
            foreach (double[] q in p) to.Add(X(q[0]), Y(q[1]), z, 0, 0, s, uv == null ? .5 : (q[0] - uv[0]) / uv[2], uv == null ? .5 : (q[1] - uv[1]) / uv[3]);
            // The loops run clockwise on screen; triangles run counter-clockwise when seen from their front.
            int[] t = Fill(p);
            for (int i = 0; i < t.Length; i += 3) { to.Tri.Add(first + t[i]); to.Tri.Add(first + t[i + (s > 0 ? 2 : 1)]); to.Tri.Add(first + t[i + (s > 0 ? 1 : 2)]); }
        }

        // z (share of half the thickness), how far out (mm), how much the light sees it from the front
        private static readonly double[] Round = { 1, 0, .9, .92, .2, .7, .72, Bevel, .25, -.72, Bevel, -.25, -.92, .2, -.7, -1, 0, -.9 };

        /// The wall along a loop. For a gap (counter-clockwise) it faces inwards by itself.
        private void Side(Part to, List<double[]> l, double[] rows)
        {
            rows = rows ?? Round;
            int n = l.Count, k = rows.Length / 3, first = to.Pos.Count / 3;
            for (int i = 0; i < n; i++)
            {
                double[] a = l[(i + n - 1) % n], b = l[i], c = l[(i + 1) % n];
                double ux = b[0] - a[0], uy = b[1] - a[1], vx = c[0] - b[0], vy = c[1] - b[1], ul = Math.Max(1e-9, Math.Sqrt(ux * ux + uy * uy)), vl = Math.Max(1e-9, Math.Sqrt(vx * vx + vy * vy));
                // clockwise on screen: outwards is to the left of the way along
                double nx = uy / ul + vy / vl, ny = -(ux / ul + vx / vl), nl = Math.Max(1e-9, Math.Sqrt(nx * nx + ny * ny));
                nx /= nl; ny /= nl;
                for (int j = 0; j < k; j++)
                {
                    double z = rows[j * 3], o = rows[j * 3 + 1] / Cell, f = rows[j * 3 + 2], side = Math.Sqrt(1 - f * f);
                    to.Add(X(b[0] + nx * o), Y(b[1] + ny * o), z * Half, nx * side, -ny * side, f);
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j + 1 < k; j++) { int a = first + i * k + j, b = first + (i + 1) % n * k + j; to.Quad(a, b, b + 1, a + 1); }
        }

        /// One loop out of a loop and its gaps, joined by cuts of no width.
        private static List<double[]> Bridge(List<double[]> rim, List<List<double[]>> gaps)
        {
            var p = new List<double[]>(rim);
            foreach (var g in gaps.OrderByDescending(g => g.Max(q => q[0])))
            {
                int m = 0;
                for (int i = 1; i < g.Count; i++) if (g[i][0] > g[m][0]) m = i;
                double[] a = g[m];
                double near = double.MaxValue;
                int to = -1;
                for (int i = 0; i < p.Count; i++)
                {
                    double[] u = p[i], v = p[(i + 1) % p.Count];
                    // only edges with their filled side towards the gap
                    if (!(u[1] <= a[1] && v[1] > a[1])) continue;
                    double x = u[0] + (v[0] - u[0]) * (a[1] - u[1]) / (v[1] - u[1]);
                    if (x < a[0] - 1e-9 || x >= near) continue;
                    near = x; to = u[0] > v[0] ? i : (i + 1) % p.Count;
                }
                if (to < 0) continue;
                // Another corner may stand in the way: then the one at the flattest angle is the first in sight.
                double[] hit = { near, a[1] }, end = p[to];
                double flat = double.MaxValue, dist = double.MaxValue;
                int pick = to;
                for (int i = 0; i < p.Count; i++)
                {
                    double[] q = p[i], b = p[(i + p.Count - 1) % p.Count], c = p[(i + 1) % p.Count];
                    if (q[0] < a[0] || Cross(b, q, c) > 0 && i != to || !InTri(q, a, hit, end)) continue;
                    double dx = q[0] - a[0], dy = Math.Abs(q[1] - a[1]), slope = dy / Math.Max(1e-12, dx), far = dx * dx + dy * dy;
                    if (slope < flat - 1e-12 || slope < flat + 1e-12 && far < dist) { flat = slope; dist = far; pick = i; }
                }
                var add = new List<double[]>();
                for (int i = 0; i <= g.Count; i++) add.Add(g[(m + i) % g.Count]);
                add.Add(p[pick]);
                p.InsertRange(pick + 1, add);
            }
            return p;
        }

        private static double Cross(double[] a, double[] b, double[] c) => (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
        private static bool InTri(double[] q, double[] a, double[] b, double[] c)
        {
            double x = Cross(a, b, q), y = Cross(b, c, q), z = Cross(c, a, q);
            return x >= -1e-12 && y >= -1e-12 && z >= -1e-12 || x <= 1e-12 && y <= 1e-12 && z <= 1e-12;
        }

        /// Ear clipping that copes with the cuts made by Bridge.
        private static int[] Fill(List<double[]> p)
        {
            var tri = new List<int>();
            int n = p.Count, left = n, at = 0, missed = 0;
            int[] next = Enumerable.Range(0, n).Select(i => (i + 1) % n).ToArray(), prev = Enumerable.Range(0, n).Select(i => (i + n - 1) % n).ToArray();
            bool Same(int i, int j) => p[i][0] == p[j][0] && p[i][1] == p[j][1];
            bool Ear(int b)
            {
                int a = prev[b], c = next[b];
                for (int k = next[c]; k != a; k = next[k])
                {
                    if (Same(k, a) || Same(k, b) || Same(k, c) || Cross(p[prev[k]], p[k], p[next[k]]) > 0) continue;
                    if (Cross(p[a], p[b], p[k]) >= 0 && Cross(p[b], p[c], p[k]) >= 0 && Cross(p[c], p[a], p[k]) >= 0) return false;
                }
                return true;
            }
            while (left > 2)
            {
                int a = prev[at], c = next[at];
                double turn = Cross(p[a], p[at], p[c]);
                // After a full round without an ear only slivers are left; they go one by one.
                if (Math.Abs(turn) < 1e-10 || turn > 0 && (missed > left || Ear(at)) || missed > left * 2)
                {
                    if (turn > 1e-10) { tri.Add(a); tri.Add(at); tri.Add(c); }
                    next[a] = c; prev[c] = a; left--; missed = 0;
                    at = next[c];
                    continue;
                }
                at = c; missed++;
            }
            return tri.ToArray();
        }

        /// For every cell the distance to the nearest set one, in cells (Felzenszwalb and Huttenlocher).
        private double[] Distance(bool[] set)
        {
            var f = set.Select(s => s ? 0 : 1e9).ToArray();
            int m = Math.Max(w, h);
            var v = new int[m]; var z = new double[m + 1]; var g = new double[m];
            void Line(int start, int step, int n)
            {
                int k = 0;
                v[0] = 0; z[0] = double.NegativeInfinity; z[1] = double.PositiveInfinity;
                for (int q = 0; q < n; q++) g[q] = f[start + q * step];
                for (int q = 1; q < n; q++)
                {
                    double s;
                    while ((s = (g[q] + (double)q * q - g[v[k]] - (double)v[k] * v[k]) / (2.0 * (q - v[k]))) <= z[k]) k--;
                    v[++k] = q; z[k] = s; z[k + 1] = double.PositiveInfinity;
                }
                k = 0;
                for (int q = 0; q < n; q++) { while (z[k + 1] < q) k++; f[start + q * step] = (q - v[k]) * (double)(q - v[k]) + g[v[k]]; }
            }
            for (int x = 0; x < w; x++) Line(x, w, h);
            for (int y = 0; y < h; y++) Line(y * w, 1, w);
            for (int i = 0; i < f.Length; i++) f[i] = Math.Sqrt(f[i]);
            return f;
        }
    }
}
