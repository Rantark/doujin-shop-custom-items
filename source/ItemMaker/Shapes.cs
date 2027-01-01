using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using CustomItems.Shared;

namespace ItemMaker
{
    /// The items as 3D shapes, built from the same crops and sizes the game uses. Shared with the editor inside the game.
    internal partial class Preview
    {
        /// The little figure of a prize with a 3D model.
        internal static Item Figure(Entry e) => new Item { Format = Format.Get("figure_loose"), OwnShape = true, Shape = e.Shape, Turn = e.Turn, Tilt = e.Tilt };

        private static Model3DGroup Build(Item it, out double width)
        {
            width = 1.4;
            if (it.UsesShape) return it.Shape != null ? Shape(it, out width) : null;
            if (it.Format.IsSurface) return Room(it);
            return it.Format.Decor != null ? Decoration(it) : Product(it);
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], BitmapSource> decoded = new System.Runtime.CompilerServices.ConditionalWeakTable<byte[], BitmapSource>();

        private static Model3DGroup Shape(Item it, out double width)
        {
            ModelFile m = it.Shape.Placed(1, it.Turn, it.Tilt, 1e9, out double[] s);
            double k = 1.72 / Math.Max(s[1], Math.Max(s[0], s[2]) * 1.2);
            width = Math.Sqrt(s[0] * s[0] + s[2] * s[2]) * k;
            var g = new Model3DGroup();
            foreach (ModelFile.Part p in m.Parts.OrderBy(p => p.Mat.Cutout))
            {
                int n = p.Pos.Length / 3;
                var pos = new Point3DCollection(n); var nrm = new Vector3DCollection(n); var uv = new PointCollection(n);
                for (int i = 0; i < n; i++)
                {
                    pos.Add(new Point3D(p.Pos[i * 3] * k, (p.Pos[i * 3 + 1] - s[1] / 2) * k, p.Pos[i * 3 + 2] * k));
                    nrm.Add(new Vector3D(p.Nrm[i * 3], p.Nrm[i * 3 + 1], p.Nrm[i * 3 + 2]));
                    uv.Add(new Point(p.Uv[i * 2], p.Uv[i * 2 + 1]));
                }
                var mesh = new MeshGeometry3D { Positions = pos, Normals = nrm, TextureCoordinates = uv, TriangleIndices = new Int32Collection(p.Tri) };
                Color c = Color.FromRgb((byte)(Math.Min(1, p.Mat.R) * 255), (byte)(Math.Min(1, p.Mat.G) * 255), (byte)(Math.Min(1, p.Mat.B) * 255));
                Brush brush = new SolidColorBrush(c);
                if (p.Mat.Image != null)
                {
                    try { brush = new ImageBrush(decoded.GetValue(p.Mat.Image, Decode)) { Stretch = Stretch.Fill, TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) }; }
                    catch (Exception) { }   // shown in its plain colour
                }
                var mat = new DiffuseMaterial(brush);
                if (brush is ImageBrush) mat.Color = c;
                g.Children.Add(new GeometryModel3D(mesh, mat) { BackMaterial = p.Mat.TwoSided ? mat : null });
            }
            return g;
        }

        private static BitmapSource Decode(byte[] file)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = 1024;
            b.StreamSource = new System.IO.MemoryStream(file);
            b.EndInit(); b.Freeze();
            return b;
        }

        /// How far the camera looks down on it.
        internal static double Down(Item it) => it.Format.Decor?.Surface == "floor" ? 34 : it.Format.IsSurface ? 20 : 9;

        /// A piece of a room, 3 x 3 metres and 2.8 high, open towards whoever looks.
        private static Model3DGroup Room(Item it)
        {
            const double k = .43, half = 1.5, high = 2.8;
            bool floor = it.Format.Decor.Surface == "floor";
            double[] s = it.Size() ?? new[] { 1.0, 1.0, 0 };
            Color white = Color.FromRgb(255, 252, 253);
            Brush pic = new SolidColorBrush(white), plain = new SolidColorBrush(floor ? Color.FromRgb(240, 232, 230) : Color.FromRgb(214, 200, 190));
            if (it.Cover != null)
            {
                pic = new ImageBrush(Ui.OnPaper(it.Cover.Image, white)) { Stretch = Stretch.Fill, TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
                RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            }
            var g = new Model3DGroup();
            void Side(Brush b, Point3D low, Vector3D along, Vector3D up, double w, double h)
            {
                var m = new MeshGeometry3D();
                foreach (var c in new[] { new Point(0, 0), new Point(1, 0), new Point(1, 1), new Point(0, 1) })
                {
                    m.Positions.Add(new Point3D((low.X + along.X * w * c.X + up.X * h * c.Y) * k, (low.Y + along.Y * w * c.X + up.Y * h * c.Y - high / 2) * k, (low.Z + along.Z * w * c.X + up.Z * h * c.Y) * k));
                    m.TextureCoordinates.Add(new Point(w * c.X / s[0], 1 - h * c.Y / s[1]));
                }
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) m.TriangleIndices.Add(i);
                g.Children.Add(new GeometryModel3D(m, new DiffuseMaterial(b)));
            }
            // Seen from inside only, so the walls in front are open.
            Side(floor ? pic : plain, new Point3D(-half, 0, half), new Vector3D(1, 0, 0), new Vector3D(0, 0, -1), half * 2, half * 2);
            Brush wall = floor ? plain : pic; var y = new Vector3D(0, 1, 0);
            Side(wall, new Point3D(-half, 0, -half), new Vector3D(1, 0, 0), y, half * 2, high);
            Side(wall, new Point3D(half, 0, half), new Vector3D(-1, 0, 0), y, half * 2, high);
            Side(wall, new Point3D(-half, 0, half), new Vector3D(0, 0, -1), y, half * 2, high);
            Side(wall, new Point3D(half, 0, -half), new Vector3D(0, 0, 1), y, half * 2, high);
            return g;
        }

        /// Posters, cutouts and stickers, drawn like the mod builds them.
        private static Model3DGroup Decoration(Item it)
        {
            string id = it.Format.Id;
            double aspect = it.Cover != null ? (double)it.Cover.Image.PixelWidth / it.Cover.Image.PixelHeight : .707;
            bool cut = (id == "cutout" || id == "floor_sticker") && it.Cover != null;
            Outline o = cut ? it.Cover.Outline : Outline.Rect();
            double left = o.X.Min(), right = o.X.Max(), top = o.Y.Min(), low = o.Y.Max();
            double k = 1.6 / Math.Max(low - top, (right - left) * aspect * 1.2);
            double X(double u) => (u - (left + right) / 2) * aspect * k;
            double Y(double v) => ((top + low) / 2 - v) * k;
            double w = (right - left) * aspect * k / 2, h = (low - top) * k / 2, thick = id == "cutout" ? .006 : .003;
            Color white = Color.FromRgb(255, 252, 253);
            var g = new Model3DGroup();
            Material paper = new DiffuseMaterial(new SolidColorBrush(white));
            Material front = paper;
            if (it.Cover != null)
            {
                var pic = new ImageBrush(Ui.OnPaper(it.Cover.Image, white)) { Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
                RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
                front = new DiffuseMaterial(pic);
            }
            Material back = id == "poster_hanging" ? front : id == "cutout" ? new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(201, 168, 126))) : paper;
            foreach (int s in new[] { 1, -1 })
            {
                var m = new MeshGeometry3D();
                bool flip = s < 0 && id == "poster_hanging";
                for (int i = 0; i < o.X.Length; i++) { m.Positions.Add(new Point3D(X(o.X[i]), Y(o.Y[i]), s * thick)); m.TextureCoordinates.Add(new Point(flip ? 1 - o.X[i] : o.X[i], o.Y[i])); }
                for (int i = 0; i < o.Tri.Length; i += 3) { m.TriangleIndices.Add(o.Tri[i]); m.TriangleIndices.Add(o.Tri[i + (s > 0 ? 2 : 1)]); m.TriangleIndices.Add(o.Tri[i + (s > 0 ? 1 : 2)]); }
                g.Children.Add(new GeometryModel3D(m, s > 0 ? front : back));
            }
            for (int i = 0; id == "cutout" && i < o.X.Length; i++)
            {
                int j = (i + 1) % o.X.Length;
                Face(g, new SolidColorBrush(Color.FromRgb(236, 230, 226)), new Point3D(X(o.X[j]), Y(o.Y[j]), thick), new Point3D(X(o.X[i]), Y(o.Y[i]), thick), new Point3D(X(o.X[i]), Y(o.Y[i]), -thick), new Point3D(X(o.X[j]), Y(o.Y[j]), -thick));
            }
            Color metal = Color.FromRgb(178, 176, 184), wire = Color.FromRgb(90, 84, 96);
            if (id == "poster_framed")
            {
                double b = .016;
                Box(g, metal, 0, h, .004, w + b, b, .02); Box(g, metal, 0, -h, .004, w + b, b, .02);
                Box(g, metal, -w, 0, .004, b, h, .02); Box(g, metal, w, 0, .004, b, h, .02);
            }
            if (id == "poster")
                foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                {
                    double cx = sx * (w - .012), cy = sy * (h - .012), a = .05, c = .018;
                    Point3D P(double along, double across) => new Point3D(cx + (along * sx - across * sx) * .707, cy + (-along * sy - across * sy) * .707, thick + .004);
                    var q = new[] { P(-a, -c), P(-a, c), P(a, c), P(a, -c) };
                    if (sx * sy < 0) Array.Reverse(q);
                    var tape = new SolidColorBrush(Color.FromArgb(170, 250, 244, 226));
                    Face(g, tape, q[0], q[1], q[2], q[3]); Face(g, tape, q[3], q[2], q[1], q[0]);
                }
            if (id == "poster_hanging")
            {
                Box(g, metal, 0, h, 0, w + .01, .022, .016); Box(g, metal, 0, -h, 0, w + .01, .022, .016);
                Box(g, wire, -w * .8, h + .16, 0, .003, .16, .003); Box(g, wire, w * .8, h + .16, 0, .003, .16, .003);
            }
            if (id == "cutout") Box(g, white, 0, -h, 0, Math.Max(w * .8, .12), .008, .15);
            return g;
        }

        private static void Box(Model3DGroup g, Color c, double x, double y, double z, double w, double h, double d)
        {
            var b = new SolidColorBrush(c);
            Point3D P(int i, int j, int k) => new Point3D(x + i * w, y + j * h, z + k * d);
            Face(g, b, P(-1, 1, 1), P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1));
            Face(g, b, P(1, 1, -1), P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1));
            Face(g, b, P(1, 1, 1), P(1, -1, 1), P(1, -1, -1), P(1, 1, -1));
            Face(g, b, P(-1, 1, -1), P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1));
            Face(g, b, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            Face(g, b, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
        }

        /// The charm on its chain, or the whole pack as it hangs in the shop.
        private static Model3DGroup Keychain(Item it, bool packed)
        {
            Charm c = it.Cover.Charm;
            double top = packed ? .136 : .0855, low = packed ? 0 : c.Low, wide = packed ? .064 : c.Width;
            double k = 1.72 / Math.Max(top - low, wide * 1.25), my = (top + low) / 2, mx = packed ? 0 : c.HoleX / 2;
            Point3D P(double x, double y, double z) => new Point3D((x - mx) * k, (y - my) * k, z * k);
            var g = new Model3DGroup();
            void Add(MeshGeometry3D m, Material mat, bool both = false) { m.Freeze(); g.Children.Add(new GeometryModel3D(m, mat) { BackMaterial = both ? mat : null }); }
            MeshGeometry3D Mesh(Charm.Part p)
            {
                var m = new MeshGeometry3D();
                for (int i = 0; i < p.Pos.Count / 3; i++)
                {
                    m.Positions.Add(P(p.Pos[i * 3], p.Pos[i * 3 + 1], p.Pos[i * 3 + 2]));
                    m.Normals.Add(new Vector3D(p.Nrm[i * 3], p.Nrm[i * 3 + 1], p.Nrm[i * 3 + 2]));
                    m.TextureCoordinates.Add(new Point(p.Uv[i * 2], p.Uv[i * 2 + 1]));
                }
                m.TriangleIndices = new Int32Collection(p.Tri);
                return m;
            }
            Material Plain(byte a, byte r, byte gr, byte b) => new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(a, r, gr, b)));
            Material Shiny(Color colour, double power) { var m = new MaterialGroup(); m.Children.Add(new DiffuseMaterial(new SolidColorBrush(colour))); m.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), power)); return m; }

            // Solid things first: what is see-through only shows what was drawn before it.
            Material metal = Shiny(Color.FromRgb(158, 160, 168), 30);
            var ring = new MeshGeometry3D();
            const int around = 28, tube = 8;
            for (int i = 0; i <= around; i++)
                for (int j = 0; j <= tube; j++)
                {
                    double a = i * 2 * Math.PI / around, b = j * 2 * Math.PI / tube, r = .0042 + .00045 * Math.Cos(b), side = .00045 * Math.Sin(b), out1 = Math.Sin(a) * r, x = out1 * .35 + side * .94, z = out1 * .94 - side * .35;
                    ring.Positions.Add(P(c.HoleX + x, Charm.HoleY + .0039 + Math.Cos(a) * r, z));
                    ring.Normals.Add(new Vector3D(Math.Sin(a) * Math.Cos(b) * .35 + Math.Sin(b) * .94, Math.Cos(a) * Math.Cos(b), Math.Sin(a) * Math.Cos(b) * .94 - Math.Sin(b) * .35));
                    if (i < around && j < tube) { int n = i * (tube + 1) + j; foreach (int t in new[] { n, n + 1, n + tube + 2, n, n + tube + 2, n + tube + 1 }) ring.TriangleIndices.Add(t); }
                }
            Add(ring, metal, true);
            var balls = new MeshGeometry3D();
            for (int q = 0; q < 26; q++)
            {
                double a = q * Math.PI / 13, bx = c.HoleX + Math.Sin(a) * .0074, by = Charm.HoleY + .0167 - Math.Cos(a) * .0089;
                int first = balls.Positions.Count;
                for (int i = 0; i <= 6; i++)
                    for (int j = 0; j <= 10; j++)
                    {
                        double u = i * Math.PI / 6, v = j * Math.PI / 5, nx = Math.Sin(u) * Math.Sin(v), ny = Math.Cos(u), nz = Math.Sin(u) * Math.Cos(v);
                        balls.Positions.Add(P(bx + nx * .0008, by + ny * .0008, nz * .0008)); balls.Normals.Add(new Vector3D(nx, ny, nz));
                        if (i < 6 && j < 10) { int n = first + i * 11 + j; foreach (int t in new[] { n, n + 11, n + 12, n, n + 12, n + 1 }) balls.TriangleIndices.Add(t); }
                    }
            }
            Add(balls, metal);

            var pic = new ImageBrush(it.Cover.Print) { Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
            RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            Add(Mesh(c.Print), new DiffuseMaterial(pic));
            Add(Mesh(c.Back), Plain(255, 246, 244, 244));
            if (packed)
            {
                var card = new ImageBrush(Card(it)) { Stretch = Stretch.Fill };
                Face(g, card, P(-.032, .136, .0003), P(-.032, .092, .0003), P(.032, .092, .0003), P(.032, .136, .0003));
                Face(g, Ui.Brush("#F2F1ED"), P(.032, .136, -.0003), P(.032, .092, -.0003), P(-.032, .092, -.0003), P(-.032, .136, -.0003));
            }
            var clear = new MaterialGroup();
            clear.Children.Add(Plain(40, 214, 236, 244)); clear.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 25));
            var rim = new MaterialGroup();
            rim.Children.Add(Plain(170, 226, 243, 248)); rim.Children.Add(new SpecularMaterial(Brushes.White, 18));
            Add(Mesh(c.Edge), rim, true);
            Add(Mesh(c.Faces), clear);
            if (packed)
            {
                Brush film = new SolidColorBrush(Color.FromArgb(46, 196, 205, 226)), seam = new SolidColorBrush(Color.FromArgb(90, 206, 208, 226));
                foreach (int s in new[] { 1, -1 })
                {
                    void Strip(Brush b, double x0, double x1, double y0, double y1) { x0 *= s; x1 *= s; double z = s * .006; Face(g, b, P(x0, y1, z), P(x0, y0, z), P(x1, y0, z), P(x1, y1, z)); }
                    Strip(film, -.0285, .0285, 0, .11); Strip(seam, -.032, -.0285, 0, .11); Strip(seam, .0285, .032, 0, .11);
                }
            }
            return g;
        }

        /// The picture's shape in clear acrylic: a keychain charm, or an acrylic stand on its base.
        private static Model3DGroup Silhouette(Item it, bool packed) => it.Format.Id == "acrylic_stand" ? Stand(it, packed) : Keychain(it, packed);

        /// The acrylic stand: the picture's shape in clear acrylic on a base, or the whole pack as it hangs in the shop.
        private static Model3DGroup Stand(Item it, bool packed)
        {
            Charm c = it.Cover.StandCharm;                            // the same cut, without the hole for a ring
            double s = .0864 / Math.Max(.001, c.Height);              // the slab is 86.4 mm tall, like the mod builds it
            double foot = c.Low * s, top = foot + .0864, baseH = .0075;
            double wide = Math.Max(c.Width * s, packed ? .066 : 0);
            double low = packed ? foot - .008 : foot - baseH, high = packed ? top + .046 : top;
            double k = 1.72 / Math.Max(high - low, wide * 1.25), my = (high + low) / 2;
            Point3D P(double x, double y, double z) => new Point3D(x * k, (y - my) * k, z * k);
            var g = new Model3DGroup();
            void Add(MeshGeometry3D m, Material mat, bool both = false) { m.Freeze(); g.Children.Add(new GeometryModel3D(m, mat) { BackMaterial = both ? mat : null }); }
            MeshGeometry3D Mesh(Charm.Part p)
            {
                var m = new MeshGeometry3D();
                for (int i = 0; i < p.Pos.Count / 3; i++)
                {
                    m.Positions.Add(P(p.Pos[i * 3] * s, p.Pos[i * 3 + 1] * s, p.Pos[i * 3 + 2]));
                    m.Normals.Add(new Vector3D(p.Nrm[i * 3], p.Nrm[i * 3 + 1], p.Nrm[i * 3 + 2]));
                    m.TextureCoordinates.Add(new Point(p.Uv[i * 2], p.Uv[i * 2 + 1]));
                }
                m.TriangleIndices = new Int32Collection(p.Tri);
                return m;
            }
            Material Plain(byte a, byte r, byte gr, byte b) => new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(a, r, gr, b)));

            // Solid things first: what is see-through only shows what was drawn before it.
            var pic = new ImageBrush(it.Cover.Print) { Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
            RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            Add(Mesh(c.Print), new DiffuseMaterial(pic));
            Add(Mesh(c.Back), Plain(255, 246, 244, 244));
            if (!packed)
            {
                // the clear base the plate stands in
                double hx = Math.Max(.028, c.Width * s * .82) / 2, hy = baseH / 2, hz = .03 / 2, cx = 0, cy = foot - baseH / 2, cz = .006;
                Brush glass = new SolidColorBrush(Color.FromArgb(150, 222, 240, 246));
                Face(g, glass, P(cx - hx, cy + hy, cz + hz), P(cx - hx, cy - hy, cz + hz), P(cx + hx, cy - hy, cz + hz), P(cx + hx, cy + hy, cz + hz));
                Face(g, glass, P(cx + hx, cy + hy, cz - hz), P(cx + hx, cy - hy, cz - hz), P(cx - hx, cy - hy, cz - hz), P(cx - hx, cy + hy, cz - hz));
                Face(g, glass, P(cx + hx, cy + hy, cz + hz), P(cx + hx, cy - hy, cz + hz), P(cx + hx, cy - hy, cz - hz), P(cx + hx, cy + hy, cz - hz));
                Face(g, glass, P(cx - hx, cy + hy, cz - hz), P(cx - hx, cy - hy, cz - hz), P(cx - hx, cy - hy, cz + hz), P(cx - hx, cy + hy, cz + hz));
                Face(g, glass, P(cx - hx, cy + hy, cz - hz), P(cx - hx, cy + hy, cz + hz), P(cx + hx, cy + hy, cz + hz), P(cx + hx, cy + hy, cz - hz));
                Face(g, glass, P(cx - hx, cy - hy, cz + hz), P(cx - hx, cy - hy, cz - hz), P(cx + hx, cy - hy, cz - hz), P(cx + hx, cy - hy, cz + hz));
            }
            var clear = new MaterialGroup();
            clear.Children.Add(Plain(40, 214, 236, 244)); clear.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 25));
            var rim = new MaterialGroup();
            rim.Children.Add(Plain(170, 226, 243, 248)); rim.Children.Add(new SpecularMaterial(Brushes.White, 18));
            Add(Mesh(c.Edge), rim, true);
            Add(Mesh(c.Faces), clear);
            if (packed)
            {
                Brush card = new ImageBrush(Card(it, "\u30A2\u30AF\u30EA\u30EB\u30B9\u30BF\u30F3\u30C9")) { Stretch = Stretch.Fill };
                Face(g, card, P(-.033, high, .0003), P(-.033, high - .046, .0003), P(.033, high - .046, .0003), P(.033, high, .0003));
                Face(g, Ui.Brush("#F2F1ED"), P(.033, high, -.0003), P(.033, high - .046, -.0003), P(-.033, high - .046, -.0003), P(-.033, high, -.0003));
                Brush film = new SolidColorBrush(Color.FromArgb(46, 196, 205, 226)), seam = new SolidColorBrush(Color.FromArgb(90, 206, 208, 226));
                foreach (int sd in new[] { 1, -1 })
                {
                    void Strip(Brush b, double x0, double x1, double y0, double y1) { x0 *= sd; x1 *= sd; double z = sd * .006; Face(g, b, P(x0, y1, z), P(x0, y0, z), P(x1, y0, z), P(x1, y1, z)); }
                    Strip(film, -.0295, .0295, low, high); Strip(seam, -.033, -.0295, low, high); Strip(seam, .0295, .033, low, high);
                }
            }
            return g;
        }

        /// The header card, with the title where the mod prints it.
        private static BitmapSource Card(Item it, string headline = "\u30A2\u30AF\u30EA\u30EB\u30AD\u30FC\u30DB\u30EB\u30C0\u30FC")
        {
            const double w = 640, h = 446;
            var v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(Ui.Brush("#FAF9F6"), null, new Rect(0, 0, w, h));
                d.DrawRectangle(Ui.Brush("#413733"), null, new Rect(0, h * .403, w, h * .023));
                d.DrawRectangle(new SolidColorBrush(it.Cover.Accent), null, new Rect(0, h * .425, w, h * .293));
                void Text(string s, double size, FontWeight weight, Brush brush, double y, double most)
                {
                    if (s.Length == 0) return;
                    var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, 1.0);
                    double k = Math.Min(1, most / t.Width);
                    d.PushTransform(new TransformGroup { Children = { new ScaleTransform(k, k), new TranslateTransform(w / 2 - t.Width * k / 2, y - t.Height * k / 2) } });
                    d.DrawText(t, new Point(0, 0));
                    d.Pop();
                }
                Text(headline, 46, FontWeights.SemiBold, Ui.Brush("#413733"), h * .24, w * .8);
                string title = it.TitleJa.Length > 0 ? it.TitleJa : it.Title;
                int cut = -1;
                if (title.Length > 18) for (int i = 1; i < title.Length - 1; i++) if (title[i] == ' ' && (cut < 0 || Math.Abs(i - title.Length / 2) < Math.Abs(cut - title.Length / 2))) cut = i;
                if (cut < 0) Text(title, 64, FontWeights.Bold, Brushes.White, h * .572, w * .9);
                else { Text(title.Substring(0, cut), 46, FontWeights.Bold, Brushes.White, h * .505, w * .9); Text(title.Substring(cut + 1), 46, FontWeights.Bold, Brushes.White, h * .64, w * .9); }
                d.DrawRoundedRectangle(Ui.Panel, null, new Rect(w * .375, h * .11, w * .25, h * .125), h * .06, h * .06);
            }
            var r = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
            r.Render(v); r.Freeze();
            return r;
        }

        /// A prize as it comes out of its capsule, the card of the machine, or a card, pack or box of a set.
        private static Model3DGroup Series(Item it, Entry e, string side)
        {
            if (it.Entries.Count == 0) return null;
            Brush Print(BitmapSource b) { var p = new ImageBrush(b); RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.HighQuality); return p; }
            var g = new Model3DGroup();
            if (it.Format.Id == Sets.Gacha)
            {
                if (side == "Machine card") { Slab(g, 1.02, .765, .012, Print(Prints.Machine(it)), Brushes.White, Brushes.White); return g; }
                if (e == null) return null;
                if (it.Kind == "minifig" && e.Shape != null) return Build(Figure(e), out _);
                if (e.Art == null) return null;
                if (it.Kind == "badge") return Badge(e.Art);
                if (it.Kind == "acst") return Stand(new Item { Format = Format.Get("acrylic_stand"), Cover = e.Art }, false);
                bool hangs = it.Kind == "keychain" || it.Kind == "strap";
                var one = new Item { Format = Format.Get(hangs ? CustomItems.Shared.Charm.Id : "cutout"), Cover = e.Art };
                return hangs ? Keychain(one, false) : Decoration(one);
            }
            var navy = Ui.Brush("#151A3A");
            if (side == "Pack") Slab(g, .6, .8625, .03, Ui.Crop(Prints.Pack(it), Prints.PackShape), Ui.Brush("#2A2C44"), navy);
            else if (side == "Box")
            {
                Brush front = Print(Prints.Box(it));
                Slab(g, .78, .474, .414, front, navy, navy);
                Brush pack = Ui.Crop(Prints.Pack(it), .414 / .474);
                foreach (int s in new[] { 1, -1 }) Face(g, pack, new Point3D(s * .781, .474, s * .414), new Point3D(s * .781, -.474, s * .414), new Point3D(s * .781, -.474, s * -.414), new Point3D(s * .781, .474, s * -.414));
            }
            else if (side == "Back" && it.Back != null)
                // the back of the cards: the set's own picture, or the picture from its item folder (back.png)
                Slab(g, .6, .838, .006, Print(it.Back.Image), navy, Brushes.White);
            else
            {
                if (e == null || e.Art == null) return null;
                Slab(g, .6, .838, .006, Print(Prints.Card(it, e)), navy, Brushes.White);
            }
            return g;
        }

        private static void Slab(Model3DGroup g, double w, double h, double d, Brush front, Brush back, Brush edge)
        {
            Face(g, front, new Point3D(-w, h, d), new Point3D(-w, -h, d), new Point3D(w, -h, d), new Point3D(w, h, d));
            Face(g, back, new Point3D(w, h, -d), new Point3D(w, -h, -d), new Point3D(-w, -h, -d), new Point3D(-w, h, -d));
            Face(g, edge, new Point3D(w, h, d), new Point3D(w, -h, d), new Point3D(w, -h, -d), new Point3D(w, h, -d));
            Face(g, edge, new Point3D(-w, h, -d), new Point3D(-w, -h, -d), new Point3D(-w, -h, d), new Point3D(-w, h, d));
            Face(g, edge, new Point3D(-w, h, -d), new Point3D(-w, h, d), new Point3D(w, h, d), new Point3D(w, h, -d));
            Face(g, edge, new Point3D(-w, -h, d), new Point3D(-w, -h, -d), new Point3D(w, -h, -d), new Point3D(w, -h, d));
        }

        private static Model3DGroup Badge(Pic art)
        {
            const int rings = 6, around = 64;
            var g = new Model3DGroup();
            foreach (int side in new[] { 1, -1 })
            {
                var m = new MeshGeometry3D();
                for (int r = 0; r <= rings; r++)
                    for (int i = 0; i <= around; i++)
                    {
                        double a = i * 2 * Math.PI / around, q = r / (double)rings, x = Math.Cos(a) * q, y = Math.Sin(a) * q;
                        m.Positions.Add(new Point3D(x * .8 * side, y * .8, side > 0 ? .12 * Math.Sqrt(1 - q * q * .98) : -.02));
                        m.TextureCoordinates.Add(new Point((x + 1) / 2, (1 - y) / 2));
                        if (r < rings && i < around) { int n = r * (around + 1) + i; foreach (int t in new[] { n, n + around + 1, n + around + 2, n, n + around + 2, n + 1 }) m.TriangleIndices.Add(t); }
                    }
                Material mat;
                if (side < 0) mat = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(176, 176, 184)));
                else { var both = new MaterialGroup(); both.Children.Add(new DiffuseMaterial(Ui.Crop(Ui.OnPaper(art.Image, Colors.White), 1))); both.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 40)); mat = both; }
                g.Children.Add(new GeometryModel3D(m, mat) { BackMaterial = mat });
            }
            return g;
        }

        private static Model3DGroup Product(Item it)
        {
            Format f = it.Format;
            double k = 1.72 / Math.Max(f.H, f.W * 1.25), w = f.W * k / 2, h = f.H * k / 2, d = Math.Max(f.Id == "figure_loose" ? .01 : f.D * k / 2, .012);
            var g = new Model3DGroup();
            Color plain = Color.FromRgb(255, 252, 253), accent = it.Cover != null ? Ui.Average(it.Cover.Image, .8) : plain;
            Brush paper = Ui.Brush("#F2EEE4"), side = new SolidColorBrush(accent);
            bool book = f.SpineOnRight, wrapped = f.Back;
            Brush front = f.Boxed && it.Spine != null ? Ui.Crop(Ui.OnPaper(it.Spine.Image, Colors.White), f.W / f.H) : it.Cover != null ? (Brush)Ui.Crop(Ui.OnPaper(it.Cover.Image, Colors.White), f.W / f.H, f.Boxed ? 0 : .5) : new SolidColorBrush(plain);
            Brush back = !wrapped ? new SolidColorBrush(plain) : it.Back != null ? Ui.Crop(it.Back.Image, f.W / f.H) : BackOf(it, f, accent);
            if (f.CardShape > 0)
            {
                // the product, and over it the card that closes the bag
                double cw = w * 1.05, ch = cw / f.CardShape, by = 1.72 / 2 / (h + ch); Pic card = it.Spine ?? HeaderCard.Make(it.Title.Length > 0 ? it.Title : "Title", it.Circle, f.CardShape, it.Cover);
                w *= by; h *= by; cw *= by; ch *= by; double low = -h - ch, mid = h - ch, top = h + ch; Brush rubber = new SolidColorBrush(Color.FromRgb(58, 56, 62));
                void Side(Brush b, double x, double y0, double y1, double z) { if (z > 0) Face(g, b, new Point3D(-x, y1, z), new Point3D(-x, y0, z), new Point3D(x, y0, z), new Point3D(x, y1, z)); else Face(g, b, new Point3D(x, y1, z), new Point3D(x, y0, z), new Point3D(-x, y0, z), new Point3D(-x, y1, z)); }
                Brush whole = it.Back != null ? Ui.Crop(it.Back.Image, f.W / f.H) : it.Cover != null ? front : new SolidColorBrush(plain), print = Ui.Crop(card.Image, f.CardShape);
                Side(front, w, low, mid, .012); Side(f.BackShape > 0 ? rubber : whole, w, low, mid, -.012); Side(print, cw, mid, top, .016); Side(f.BackShape > 0 && it.Back != null ? Ui.Crop(it.Back.Image, f.BackShape) : print, cw, mid, top, -.016);
                return g;
            }
            double thick = f.D / f.H;
            Brush spine = !f.HasSpine ? (wrapped ? side : new SolidColorBrush(plain)) : it.Spine != null ? Ui.Crop(it.Spine.Image, thick) : it.Cover != null ? Ui.Crop(it.Cover.Image, thick) : new SolidColorBrush(Color.FromRgb(246, 221, 228));
            Brush edge = book ? paper : wrapped ? side : new SolidColorBrush(plain);

            Face(g, front, new Point3D(-w, h, d), new Point3D(-w, -h, d), new Point3D(w, -h, d), new Point3D(w, h, d));
            Face(g, back, new Point3D(w, h, -d), new Point3D(w, -h, -d), new Point3D(-w, -h, -d), new Point3D(-w, h, -d));
            Face(g, f.SpineOnRight ? spine : edge, new Point3D(w, h, d), new Point3D(w, -h, d), new Point3D(w, -h, -d), new Point3D(w, h, -d));
            Face(g, f.SpineOnRight ? edge : spine, new Point3D(-w, h, -d), new Point3D(-w, -h, -d), new Point3D(-w, -h, d), new Point3D(-w, h, d));
            Face(g, edge, new Point3D(-w, h, -d), new Point3D(-w, h, d), new Point3D(w, h, d), new Point3D(w, h, -d));
            Face(g, edge, new Point3D(-w, -h, d), new Point3D(-w, -h, -d), new Point3D(w, -h, -d), new Point3D(w, -h, d));
            return g;
        }

        private static Brush BackOf(Item it, Format f, Color accent)
        {
            if (it.Cover == null) return new SolidColorBrush(accent);
            const int w = 600;
            int h = (int)Math.Round(w * f.H / f.W);
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(new SolidColorBrush(accent), null, new Rect(0, 0, w, h));
                d.DrawRectangle(Ui.Crop(it.Cover.Image, f.W / f.H), null, new Rect(w * .25, h * .18, w * .5, h * .5));
            }
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            r.Render(v); r.Freeze();
            return new ImageBrush(r);
        }

        private static void Face(Model3DGroup g, Brush brush, Point3D a, Point3D b, Point3D c, Point3D e)
        {
            var m = new MeshGeometry3D();
            foreach (var p in new[] { a, b, c, e }) m.Positions.Add(p);
            foreach (var t in new[] { new Point(0, 0), new Point(0, 1), new Point(1, 1), new Point(1, 0) }) m.TextureCoordinates.Add(t);
            foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) m.TriangleIndices.Add(i);
            g.Children.Add(new GeometryModel3D(m, new DiffuseMaterial(brush)));
        }
    }
}
