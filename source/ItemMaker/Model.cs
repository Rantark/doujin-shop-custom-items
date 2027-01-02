using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using CustomItems.Shared;
using Microsoft.VisualBasic.FileIO;

namespace ItemMaker
{
    /// What the game does with each type of product (sizes in metres, prices and rules from the game's own code).
    public class Format
    {
        public string Id, Name, Icon, CoverHint;
        public double W, H, D;
        public double PriceFactor;
        public bool Back, Spine, SpineOnRight;
        public string Pages;          // the name of its pages, null = it has none
        public DecorKind Decor;       // set for decorations
        /// Goods in a clear bag with a printed card on top, which has a picture of its own. It is kept as the item's spine.
        public double CardShape; public double SideShape => CardShape > 0 ? CardShape : Boxed ? (BoxShape > 0 ? BoxShape : W / H) : D / H; public double BoxShape;
        /// It is sold in a box whose front has a picture of its own, a part of the cover when there is none. That one is kept as the spine, too.
        public bool Boxed; public bool HasSpine => Spine && CardShape <= 0 && !Boxed; public double SideTurn => Boxed ? -24 : SpineOnRight ? -68 : 68;
        public double BackShape = 0; public double BackOf => BackShape > 0 ? BackShape : W / H;
        public string SideName => CardShape > 0 ? "Card on top" : Boxed ? "Box" : "Spine"; public string BackName => BackShape > 0 ? "Card, back side" : "Back";
        private static Format file, pad;
        /// Some goods have another shape than the others.
        public Format For(string model)
        {
            if (Id != "goods" || model == null) return this;
            if (model.StartsWith("goods_file")) return file ?? (file = new Format { Id = Id, Name = Name, Icon = Icon, W = .22, H = .314, D = .006, PriceFactor = PriceFactor, Back = true, Spine = true, CardShape = 4.44, CoverHint = "1000 x 1427" });
            // the rubber side of a mouse pad has no print, so its back picture goes on the back of the card
            if (model.StartsWith("goods_pad")) return pad ?? (pad = new Format { Id = Id, Name = Name, Icon = Icon, W = .24, H = .197, D = .006, PriceFactor = PriceFactor, Back = true, Spine = true, CardShape = 4.86, BackShape = 4.87, CoverHint = "1220 x 1000" });
            return this;
        }
        public bool IsSet => Id == Sets.Gacha || Id == Sets.Cards;   // many prizes or cards in one item
        /// Keychains and acrylic stands: a picture with a see-through background, cut to its own shape.
        public bool Silhouette => Id == Charm.Id || Id == "acrylic_stand";

        public static readonly Format[] All =
        {
            new Format { Id = "manga", Name = "Manga", W = .128, H = .182, D = .016, PriceFactor = 1, Back = true, Spine = true, SpineOnRight = true, Pages = "Pages", CoverHint = "1000 x 1422",
                Icon = "M7,4 H19 A2,2 0 0 1 21,6 V24 H9 A2,2 0 0 1 7,22 Z M7,22 A2,2 0 0 1 9,20 H21 M11,8 H17 M11,11 H15" },
            new Format { Id = "doujin", Name = "Doujinshi", W = .182, H = .257, D = .004, PriceFactor = 1, Back = true, Spine = true, SpineOnRight = true, Pages = "Pages", CoverHint = "1000 x 1412",
                Icon = "M14,7 C11,4.5 7,4.5 4,5.5 V22 C7,21 11,21 14,23.5 C17,21 21,21 24,22 V5.5 C21,4.5 17,4.5 14,7 Z M14,7 V23.5" },
            new Format { Id = "magazine", Name = "Magazine", W = .182, H = .257, D = .008, PriceFactor = .9, Back = true, Spine = true, SpineOnRight = true, Pages = "Pages", CoverHint = "1000 x 1412",
                Icon = "M6,4 H22 V24 H6 Z M9,8 H19 M9,12 H14 V20 H9 Z M17,12 H19 M17,16 H19 M17,20 H19" },
            new Format { Id = "dvd", Name = "DVD", W = .135, H = .19, D = .014, PriceFactor = 3.5, Back = true, Spine = true, Pages = "Screenshots", CoverHint = "1000 x 1407",
                Icon = "M14,4 A10,10 0 1 1 13.99,4 Z M14,11 A3,3 0 1 1 13.99,11 Z M8,14 A6,6 0 0 1 14,8" },
            new Format { Id = "game", Name = "PC game", W = .21, H = .3, D = .06, PriceFactor = 6, Back = true, Spine = true, Pages = "Screenshots", CoverHint = "1050 x 1500",
                Icon = "M9,9 H19 A5,5 0 0 1 24,14 L25,19 A2.6,2.6 0 0 1 20.5,21 L18,18 H10 L7.5,21 A2.6,2.6 0 0 1 3,19 L4,14 A5,5 0 0 1 9,9 Z M8,13.5 H12 M10,11.5 V15.5 M18,12.5 V12.6 M20,14.6 V14.7" },
            new Format { Id = "goods", Name = "Goods", W = .08, H = .12, D = .02, PriceFactor = 1.2, Back = true, CoverHint = "800 x 1200",
                Icon = "M14,3 A3,3 0 1 1 13.99,3 Z M14,9 V11 M8,11 H20 A2,2 0 0 1 22,13 V23 A2,2 0 0 1 20,25 H8 A2,2 0 0 1 6,23 V13 A2,2 0 0 1 8,11 Z M14,15 L15,17.2 L17.4,17.4 L15.6,19 L16.2,21.3 L14,20 L11.8,21.3 L12.4,19 L10.6,17.4 L13,17.2 Z" },
            new Format { Id = Charm.Id, Name = "Keychain", W = .064, H = .136, D = .019, PriceFactor = 1.2, CoverHint = "any shape",
                Icon = "M14,2 A3,3 0 1 1 13.99,2 Z M14,8 V13.5 M7,11.5 L11,13.5 H17 L21,11.5 V19 A7,6 0 0 1 7,19 Z M11.3,18.4 V18.5 M16.7,18.4 V18.5 M13,21.4 H15" },
            new Format { Id = "acrylic_stand", Name = "Acrylic stand", W = .08, H = .12, D = .03, PriceFactor = 1.5, CoverHint = "any shape",
                Icon = "M14,3 A3,3 0 1 1 13.99,3 Z M10,11 H18 L20,18 H17.5 V24 H10.5 V18 H8 Z M5,24 H23" },
            new Format { Id = "tapestry", Name = "Tapestry", W = .515, H = .728, D = .006, PriceFactor = 3, CoverHint = "1030 x 1456",
                Icon = "M5,7 H23 M7,7 V23 H21 V7 M5,23 H23 M9,7 L14,3 L19,7 M10,19 L13,14 L15,17 L16.5,15 L18,19 Z" },
            new Format { Id = "dakimakura", Name = "Dakimakura", W = .3, H = .42, D = .07, PriceFactor = 7, Spine = true, Boxed = true, CoverHint = "1000 x 2400",
                Icon = "M10,3 C12,4 16,4 18,3 C19.5,3 20,4 20,5 C19,11 19,17 20,23 C20,24.5 19.5,25 18,25 C16,24 12,24 10,25 C8.5,25 8,24.5 8,23 C9,17 9,11 8,5 C8,4 8.5,3 10,3 Z" },
            new Format { Id = "figure", Name = "Boxed figure", W = .22, H = .32, D = .18, PriceFactor = 9, Back = true, Spine = true, CoverHint = "1000 x 1455",
                Icon = "M5,8 L14,4 L23,8 V21 L14,25 L5,21 Z M5,8 L14,12 L23,8 M14,12 V25" },
            new Format { Id = "figure_loose", Name = "Loose figure", W = .15, H = .25, D = .15, PriceFactor = 6, CoverHint = "900 x 1500",
                Icon = "M14,3 A3.2,3.2 0 1 1 13.99,3 Z M14,9.4 V17 M9,13 L14,11 L19,13 M14,17 L11,22 M14,17 L17,22 M7,25 H21 A7,3 0 0 0 7,25 Z" },
            Deco("poster_framed", "Framed poster", "M6,3 H22 V25 H6 Z M9,6 H19 V22 H9 Z M9,18 L12.5,13.5 L15,16.5 L16.5,15 L19,18"),
            Deco("poster", "Taped poster", "M7,5 H21 V23 H7 Z M5,8 L10,3 M18,3 L23,8 M5,20 L10,25 M18,25 L23,20 M10,18 L13,13.5 L15,16 L18,18"),
            Deco("poster_hanging", "Hanging poster", "M4,3 H24 M9,3 V8 M19,3 V8 M7,8 H21 V24 H7 Z M10,20 L13,15.5 L15,18 L18,20"),
            Deco("cutout", "Cutout", "M14,3 A3,3 0 1 1 13.99,3 Z M10,11 H18 L20,18 H17.5 V24 H10.5 V18 H8 Z M5,24 H23"),
            Deco("floor_sticker", "Floor sticker", "M14,8 C20,8 25,11 25,15 C25,19 20,22 14,22 C8,22 3,19 3,15 C3,11 8,8 14,8 Z M14,12 L15.2,14 H18 L15.8,15.6 L16.8,18 L14,16.6 L11.2,18 L12.2,15.6 L10,14 H12.8 Z"),
            Deco("prop", "3D object", "M14,3 L24,8.5 V19.5 L14,25 L4,19.5 V8.5 Z M4,8.5 L14,14 L24,8.5 M14,14 V25"),
            Deco("floor", "Floor", "M9,8 H19 L25,22 H3 Z M14,8 V22 M7.2,12.2 H20.8 M5.2,17 H22.8"),
            Deco("wallpaper", "Wallpaper", "M5,4 H23 V24 H5 Z M11,4 V24 M17,4 V24 M8,9 V9.1 M8,17 V17.1 M14,13 V13.1 M14,20 V20.1 M20,9 V9.1 M20,17 V17.1"),
            new Format { Id = Sets.Gacha, Name = "Capsule toys", W = .236, H = .177, PriceFactor = 1, Icon = "M14,3 A7,7 0 1 1 13.99,3 Z M7,10 H21 M8,16 L6,25 H22 L20,16 M12,21 H16" },
            new Format { Id = Sets.Cards, Name = "Card set", W = .063, H = .088, PriceFactor = 1, Spine = true, Boxed = true, BoxShape = 790 / 960.0, Icon = "M11,6 L21,4 L25,21 L15,23.5 Z M9,8 L4,10 L8.5,25 L13,23.6 M17,10.5 L18.2,12.8 L20.6,12.8 L19,14.7 L19.8,17 L17.6,16 L15.6,17.6 L15.9,15.2 L14,13.7 L16.4,13 Z" },
        };

        private static Format Deco(string id, string name, string icon) => new Format { Id = id, Name = name, Icon = icon, W = DecorKind.Get(id).Surface != null ? 1 : .707, H = 1, Decor = DecorKind.Get(id) };
        public bool IsSurface => Decor?.Surface != null;   // a floor or wallpaper
        /// What it is called in the middle of a sentence.
        public string Word => Id == "dvd" ? "DVD" : Id == "game" ? "PC game" : Id == "prop" ? "3D object" : BackShape > 0 ? "mouse pad" : CardShape > 0 ? "clear file" : Name.ToLower();

        public static Format Get(string id)
        {
            string s = (id ?? "").Trim().ToLowerInvariant();
            if (s == "daki" || s == "dakimakura_pack" || s == "daki_pack") s = "dakimakura";
            if (s == "eroge") s = "game";
            if (s == "doujinshi") s = "doujin";
            if (s == "ova" || s == "bluray" || s == "blu-ray" || s == "bd") s = "dvd";
            if (s == "pvc" || s == "pvc_figure") s = "figure";
            if (s == "capsule_toys") s = Sets.Gacha;
            if (s == "tankoubon" || s == "adult_manga" || s == "comic") s = "manga";
            if (s == "stand" || s == "acst") s = "acrylic_stand";
            return All.FirstOrDefault(f => f.Id == s);
        }

        public int Retail(int heat) => Decor != null ? Decor.Price : Id == Sets.Gacha ? 300 : Id == Sets.Cards ? Sets.PackPrice : Rules.Round10(new[] { 700, 500, 1100, 2200, 4800, 12000 }[heat] * PriceFactor);
    }

    public static class Rules
    {
        public static readonly string[] Ratings = { "All ages", "Mild", "Ecchi", "18+", "Hardcore", "Extreme" };
        public static readonly string[] Tags = { "romance", "comedy", "fantasy", "action", "scifi", "slice_of_life", "idol", "office", "onsen", "swimsuit",
                                                 "maid", "yuri", "elf", "monster", "gyaru", "cosplay", "nurse", "teacher", "milf", "harem" };
        public static readonly string[,] Customers = { { "first_timer", "First-timers" }, { "couple", "Couples" }, { "tourist", "Tourists" },
                                                       { "salaryman", "Salarymen" }, { "artist", "Artists" }, { "collector", "Collectors" } };
        public static readonly string[,] GoodsModels = { { "", "Hanging pack" }, { "goods_file_yukemuri", "Clear file" }, { "goods_pad_rin", "Mouse pad" },
            { "goods_h0_01", "Foil surprise pack" } };
        public const string Own = "own";
        public static readonly string[,] FigureModels = { { Own, "Your own 3D model" }, { "", "Flat stand-up of your cover" }, { "fig3d_kimono", "Kimono figure" }, { "fig3d_rin", "Rin figure" }, { "fig3d_bunny", "Bunny figure" },
            { "fig3d_racequeen", "Race queen figure" }, { "fig3d_dark_elf", "Dark elf figure" }, { "fig3d_saeko", "Saeko figure" }, { "fig3d_maid", "Maid figure" }, { "fig3d_lilim", "Lilim figure" },
            { "fig3d_mio", "Mio figure" }, { "fig3d_kagerou", "Kagerou figure" }, { "fig3d_miko", "Miko figure" } };

        public static int Round10(double yen) => Math.Max(10, (int)Math.Round(yen / 10) * 10);
        public static int Wholesale(int retail, int heat) => Round10(retail * new[] { .58, .48, .43, .33, .25, .17 }[heat]);
    }

    /// A picture held in memory, ready to be written as a file the game can read.
    public class Pic
    {
        public byte[] Bytes;
        public string Ext;
        public byte[] Mosaic;     // the "_mosaic" twin of a page, kept with it
        public string MosaicExt;
        public int Wide, High;    // of a loaded file
        public string Was;        // the size of the picture it was made from, until the person was told
        public BitmapSource Image;
        /// The whole picture; Image is a smaller one for the screen.
        public BitmapSource Full()
        {
            var i = new BitmapImage();
            i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; i.StreamSource = new MemoryStream(Bytes); i.EndInit(); i.Freeze();
            return i;
        }
        public Artwork Edit;      // what it was put together from in the picture editor
        internal List<KeyValuePair<string, BitmapSource>> Toned;   // in black and white, as it was last drawn
        private Outline outline;
        /// Where a cutout of this picture is cut.
        public Outline Outline
        {
            get
            {
                if (outline != null) return outline;
                Outline.Grid(Image.PixelWidth, Image.PixelHeight, out int gw, out int gh);
                var small = new FormatConvertedBitmap(new TransformedBitmap(Image, new System.Windows.Media.ScaleTransform((double)gw / Image.PixelWidth, (double)gh / Image.PixelHeight)), System.Windows.Media.PixelFormats.Bgra32, null, 0);
                int w = small.PixelWidth, h = small.PixelHeight;
                var px = new byte[w * h * 4];
                small.CopyPixels(px, w * 4, 0);
                var alpha = new byte[gw * gh];
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) alpha[y * gw + x] = px[(Math.Min(h - 1, y) * w + Math.Min(w - 1, x)) * 4 + 3];
                return outline = Outline.Trace(alpha, gw, gh);
            }
        }
        private System.Windows.Media.Color? tint;
        /// The picture's strongest colour, dark enough for white letters.
        public System.Windows.Media.Color Tint
        {
            get
            {
                if (tint != null) return tint.Value;
                byte[] px = Small(Math.Min(1, 64.0 / Math.Max(Image.PixelWidth, Image.PixelHeight)), out _, out _);
                for (int i = 0; i < px.Length; i += 4) { byte b = px[i]; px[i] = px[i + 2]; px[i + 2] = b; }
                Charm.Accent(px, out byte red, out byte green, out byte blue);
                tint = System.Windows.Media.Color.FromRgb(red, green, blue);
                return tint.Value;
            }
        }
        private Charm charm, standCharm;
        private BitmapSource print;
        private System.Windows.Media.Color accent;
        /// The keychain charm the mod makes from this picture. Fails when all of it is see-through.
        public Charm Charm => CharmOf(true);
        /// The same cut as a stand: no tab with a hole, since an acrylic stand has no ring.
        public Charm StandCharm => CharmOf(false);
        private Charm CharmOf(bool hole)
        {
            {
                if (charm == null)
                {
                double k = Math.Min(1, 512.0 / Math.Max(Image.PixelWidth, Image.PixelHeight));
                byte[] px = Small(k, out int w, out int h);
                var alpha = new byte[w * h];
                for (int i = 0; i < alpha.Length; i++) alpha[i] = px[i * 4 + 3];
                Charm c = Charm.Make(alpha, w, h);

                accent = Tint;

                // The print: the picture on white, a little beyond its edges.
                double cw = c.Right - c.Left, ch = c.Bottom - c.Top, pw = 700, ph = 900;
                var v = new System.Windows.Media.DrawingVisual();
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(v, System.Windows.Media.BitmapScalingMode.HighQuality);
                using (var d = v.RenderOpen())
                {
                    d.DrawRectangle(System.Windows.Media.Brushes.White, null, new System.Windows.Rect(0, 0, pw, ph));
                    d.DrawImage(Image, new System.Windows.Rect(-c.Left / cw * pw, -c.Top / ch * ph, pw / cw, ph / ch));
                }
                var r = new RenderTargetBitmap((int)pw, (int)ph, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                r.Render(v); r.Freeze();
                print = r;
                charm = c;
                if (!hole) return charm;
                }
                if (hole) return charm;
                if (standCharm == null)
                {
                    double k = Math.Min(1, 512.0 / Math.Max(Image.PixelWidth, Image.PixelHeight));
                    byte[] px = Small(k, out int w, out int h);
                    var alpha = new byte[w * h];
                    for (int i = 0; i < alpha.Length; i++) alpha[i] = px[i * 4 + 3];
                    standCharm = Charm.Make(alpha, w, h, false);
                }
                return standCharm;
            }
        }
        public BitmapSource Print => Charm != null ? print : null;
        public System.Windows.Media.Color Accent => Charm != null ? accent : default;

        private byte[] Small(double k, out int w, out int h)
        {
            var s = new FormatConvertedBitmap(new TransformedBitmap(Image, new System.Windows.Media.ScaleTransform(k, k)), System.Windows.Media.PixelFormats.Bgra32, null, 0);
            w = s.PixelWidth; h = s.PixelHeight;
            var px = new byte[w * h * 4];
            s.CopyPixels(px, w * 4, 0);
            return px;
        }

        /// A picture that is in memory already.
        public static Pic Of(byte[] bytes)
        {
            BitmapFrame f = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            return new Pic { Bytes = bytes, Ext = bytes.Length > 1 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? ".jpg" : ".png", Image = Preview(bytes, f.PixelWidth, f.PixelHeight) };
        }
        public static Pic Of(BitmapSource image)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image));
            var ms = new MemoryStream();
            enc.Save(ms);
            return new Pic { Bytes = ms.ToArray(), Ext = ".png", Image = Preview(ms.ToArray(), image.PixelWidth, image.PixelHeight) };
        }
        public const int MaxSide = 4096;

        /// The same picture in another size, as sharp as it can be: small text in books depends on it. A JPG stays one.
        public Pic Scaled(int w, int h)
        {
            BitmapSource f = Full();
            bool clear = Ext != ".jpg" && f.Format != System.Windows.Media.PixelFormats.Bgr32 && f.Format != System.Windows.Media.PixelFormats.Bgr24;
            var even = new FormatConvertedBitmap(f, clear ? System.Windows.Media.PixelFormats.Pbgra32 : System.Windows.Media.PixelFormats.Bgr24, null, 0);
            var small = new TransformedBitmap(even, new System.Windows.Media.ScaleTransform((double)w / f.PixelWidth, (double)h / f.PixelHeight));
            Pic made = Ext == ".jpg" ? Of(Prints.Jpg(small)) : Of(small);
            made.Wide = w; made.High = h;
            return made;
        }

        public static readonly string[] Types = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp" };
        public static bool IsPicture(string path) => Types.Contains(Path.GetExtension(path).ToLowerInvariant());

        public static Pic Load(string path)
        {
            string name = Path.GetFileName(path);
            byte[] bytes = File.ReadAllBytes(path);
            BitmapFrame frame;
            try
            {
                frame = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            }
            catch (Exception) { throw new Exception(name + " is not a picture this app can read. Save it as PNG or JPG and try again."); }

            // The game reads PNG and JPG only. The kind is taken from the file's content, since names can be wrong.
            bool png = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50, jpg = bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;
            var pic = new Pic { Bytes = bytes, Ext = png ? ".png" : ".jpg" };
            int side = Math.Max(frame.PixelWidth, frame.PixelHeight);
            BitmapSource source = frame;
            if (!png && !jpg || side > MaxSide)
            {
                if (side > MaxSide)
                {
                    double k = (double)MaxSide / side;
                    source = new TransformedBitmap(frame, new System.Windows.Media.ScaleTransform(k, k));
                }
                if (jpg) pic.Bytes = Prints.Jpg(source);
                else
                {
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(source));
                    var ms = new MemoryStream();
                    enc.Save(ms);
                    pic.Bytes = ms.ToArray();
                    pic.Ext = ".png";
                }
            }
            pic.Wide = source.PixelWidth; pic.High = source.PixelHeight;
            pic.Image = Preview(pic.Bytes, source.PixelWidth, source.PixelHeight);
            return pic;
        }

        private static BitmapSource Preview(byte[] bytes, int w, int h)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (h >= w && h > 1000) b.DecodePixelHeight = 1000;
            else if (w > 1000) b.DecodePixelWidth = 1000;
            b.StreamSource = new MemoryStream(bytes);
            b.EndInit();
            b.Freeze();
            return b;
        }
    }

    /// A 3D model as it is stored in an item folder: always one file with everything in it.
    public class Shape3D
    {
        public byte[] Bytes;
        public string Ext, Name, Source;
        public ModelFile File;
        public const string Filter = "3D models|*.glb;*.gltf;*.vrm;*.obj;*.stl";

        /// How far a model is turned once the side now seen in the preview is its front. Nearly every model faces a quarter turn, so a view close to one counts as that.
        public static double Front(double turn, double seen)
        {
            seen = Math.IEEERemainder(seen, 360);
            double quarter = Math.Round(seen / 90) * 90, t = Math.Round(Math.IEEERemainder(turn + (Math.Abs(seen - quarter) <= 30 ? quarter : seen), 360));
            return t == -180 ? 180 : t;
        }
        public static double Tipped(double tilt) => tilt >= 180 ? -90 : tilt + 90;
        public const string FrontText = "This side is the front", FrontHint = "Turn the model in the preview until you see its front, then press the button.", FrontSet = "The front is set.", FrontSame = "This side is the front already.";

        public static bool IsModel(string path) => ModelFile.Types.Contains(Path.GetExtension(path).ToLowerInvariant());

        public static Shape3D Load(string path)
        {
            string name = Path.GetFileName(path), ext = Path.GetExtension(path).ToLowerInvariant();
            try
            {
                if (ext == ".fbx" || ext == ".blend" || ext == ".dae" || ext == ".3ds" || ext == ".pmx" || ext == ".max") throw new ModelException("the game cannot use " + ext.Substring(1).ToUpper() + " files. Open it in a 3D program such as Blender and export it as GLB");
                ModelFile f = ModelFile.Load(path, new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 2000 }.DeserializeObject);
                bool whole = ext == ".glb" || ext == ".vrm";
                return new Shape3D { File = f, Name = name, Source = path, Ext = whole ? ext : ".glb", Bytes = whole ? System.IO.File.ReadAllBytes(path) : f.ToGlb() };
            }
            catch (ModelException ex) { throw new Exception(name + " cannot be used: " + ex.Message + "."); }
        }

        public static string Find(string dir) => ModelFile.Types.Select(e => Path.Combine(dir, "model" + e)).FirstOrDefault(System.IO.File.Exists);

        /// A fresh copy, turned and sized, so the original stays as it was read.
        public ModelFile Placed(double height, double turn, double tilt, double maxWidth, out double[] size)
        {
            var c = new ModelFile();
            foreach (ModelFile.Part p in File.Parts) c.Parts.Add(new ModelFile.Part { Pos = (float[])p.Pos.Clone(), Nrm = (float[])p.Nrm.Clone(), Uv = p.Uv, Tri = p.Tri, Mat = p.Mat });
            size = c.Place(height, turn, tilt, maxWidth);
            return c;
        }
    }

    /// The Items folder. An item is a folder with an item.json; folders without one only keep things in order, as deep as you like.
    /// The item list in both programs: items in a folder of their own lie under its name, which can be folded.
    public static class Folds
    {
        private static HashSet<string> closed; private static string file;

        private static HashSet<string> Shut()
        {
            if (closed != null) return closed;
            closed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string config = Path.GetFullPath(Path.Combine(ItemFolders.Root, "..", "..", "..", "config"));
            file = Path.Combine(Directory.Exists(config) ? config : Path.GetFullPath(Path.Combine(ItemFolders.Root, "..")), "CustomItems.Folders.json");
            try { if (File.Exists(file) && Json.Read(File.ReadAllText(file)) is Dictionary<string, object> d && d.TryGetValue("closed", out object v) && v is List<object> l) foreach (object o in l) closed.Add(o + ""); } catch (Exception) { }
            return closed;
        }
        private static void Keep() { try { File.WriteAllText(file, JsonText.Write(new Dictionary<string, object> { ["closed"] = closed.Select(s => (object)s).ToList() })); } catch (Exception) { } }

        public static void Renamed(string was, string now) { foreach (string f in Shut().Where(c => (c + "/").StartsWith(was + "/", StringComparison.OrdinalIgnoreCase)).ToList()) { closed.Remove(f); if (now != null) closed.Add(now + f.Substring(was.Length)); } Keep(); }
        public static bool Closed(string folder) => Shut().Contains(folder);
        public static void Turn(string folder) { if (!Shut().Remove(folder)) closed.Add(folder); Keep(); }
        /// Is it, or a folder around it, closed?
        public static bool Hidden(string folder) => Up(folder).Any(Closed);
        /// The folder of an item is opened, when the item itself is.
        public static bool Still;   // while items are being moved around, nothing opens by itself
        public static bool Reveal(string dir) { if (Still) return false; List<string> shut = Up(ItemFolders.Under(dir) is string u && u.Length > 0 ? u : Other).Where(Closed).ToList(); foreach (string f in shut) closed.Remove(f); if (shut.Count > 0) Keep(); return shut.Count > 0; }
        public static string Outer(string folder) => folder.Contains('/') ? folder.Substring(0, folder.LastIndexOf('/')) : "";
        /// Stands for the items in no pack or folder. No folder can be called this.
        public const string Other = "*";
        private static IEnumerable<string> Up(string folder) { for (string f = folder; f.Length > 0; f = Outer(f)) yield return f; }
        public static int Depth(string folder) => folder.Length == 0 ? 0 : folder.Count(c => c == '/') + 1;

        /// Every folder with what lies directly in it, and then the single items as Other, which is always there.
        public static List<KeyValuePair<string, List<Item>>> Of(List<Item> all)
        {
            var by = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase) { [""] = new List<Item>() };
            foreach (string e in Folders.All()) by[e] = new List<Item>();
            foreach (Item it in all) { string u = ItemFolders.Under(it.Dir); foreach (string f in Up(u)) if (!by.ContainsKey(f)) by[f] = new List<Item>(); by[u].Add(it); }
            by[Other] = by[""]; by.Remove("");
            return by.OrderBy(b => b.Key == Other).ThenBy(b => string.Join("\u0001", b.Key.Split('/').Select(n => n.TrimStart('_'))), StringComparer.OrdinalIgnoreCase).ToList();
        }
        public static bool In(Item it, string folder) => folder == Other ? ItemFolders.Under(it.Dir).Length == 0 : (ItemFolders.Under(it.Dir) + "/").StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
        public static string Name(string folder) => folder == Other ? "Other" : folder.Substring(folder.LastIndexOf('/') + 1).TrimStart('_');
        public static string About(string folder, int items, int broken) => (Folders.IsPack(folder) ? "Pack, " : "") + (items == 0 ? (Folders.IsPack(folder) ? "empty" : "Empty") : items == 1 ? "1 item" : items + " items") + (Name(folder).Length < folder.Length - folder.LastIndexOf('/') - 1 ? ", off" : "") + (broken > 0 ? ", " + broken + " to fix" : "");
    }

    /// The small pictures in lists. They are read on other threads, so that a list is there at once however many items it has,
    /// and kept until their file changes.
    public static class Thumbs
    {
        private const int High = 100;
        private class One { public long Size; public DateTime Written, Read; public bool Done; public BitmapSource Image; public readonly List<Action> Waiting = new List<Action>(); }
        private static readonly Dictionary<string, One> known = new Dictionary<string, One>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<KeyValuePair<string, One>> line = new Queue<KeyValuePair<string, One>>();
        private static readonly int most = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1));
        private static int busy;

        /// True when the answer is known already: the picture, or null when there is none that can be read.
        /// Otherwise `then` gets that answer later, by way of `post`, which brings it to the thread of the list.
        public static bool Get(string path, out BitmapSource image, Action<Action> post, Action<BitmapSource> then)
        {
            image = null;
            if (path == null) return true;
            var f = new FileInfo(path);
            if (!f.Exists) return true;
            lock (known)
            {
                // What could not be read may only have been in use, so that is tried again after a moment.
                if (!known.TryGetValue(path, out One one) || one.Size != f.Length || one.Written != f.LastWriteTimeUtc || one.Done && one.Image == null && (DateTime.UtcNow - one.Read).TotalSeconds > 3)
                {
                    known[path] = one = new One { Size = f.Length, Written = f.LastWriteTimeUtc };
                    line.Enqueue(new KeyValuePair<string, One>(path, one));
                    if (busy < most) { busy++; System.Threading.ThreadPool.QueueUserWorkItem(_ => Work()); }
                }
                if (one.Done) { image = one.Image; return true; }
                one.Waiting.Add(() => post(() => then(one.Image)));
                return false;
            }
        }

        private static void Work()
        {
            while (true)
            {
                KeyValuePair<string, One> next;
                lock (known) { if (line.Count == 0) { busy--; return; } next = line.Dequeue(); }
                BitmapSource made = null;
                try
                {
                    var b = new BitmapImage();
                    b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelHeight = High;
                    b.StreamSource = new MemoryStream(File.ReadAllBytes(next.Key)); b.EndInit(); b.Freeze();
                    made = b;
                }
                catch (Exception) { }
                List<Action> tell;
                lock (known) { next.Value.Image = made; next.Value.Read = DateTime.UtcNow; next.Value.Done = true; tell = next.Value.Waiting.ToList(); next.Value.Waiting.Clear(); }
                foreach (Action a in tell) try { a(); } catch (Exception) { }
            }
        }
    }

    /// Making, naming and filling the folders that items lie in. They are plain folders in Items, written here as "Series/Volumes".
    public static class Folders
    {
        private static readonly List<KeyValuePair<string, string>> moves = new List<KeyValuePair<string, string>>();

        public static string Full(string folder) => folder.Length == 0 || folder == Folds.Other ? ItemFolders.Root : Path.Combine(ItemFolders.Root, folder.Replace('/', Path.DirectorySeparatorChar));
        /// Every folder that is not an item, the empty ones too.
        public static List<string> All() { var found = new List<string>(); if (ItemFolders.Root != null && Directory.Exists(ItemFolders.Root)) ItemFolders.Look(ItemFolders.Root, 0, new List<string>(), found); return found.Select(d => ItemFolders.Under(Path.Combine(d, "x"))).ToList(); }

        public static string Clean(string name) => string.Join("/", (name ?? "").Split('/', '\\').Select(p => p.Trim()).Where(p => p.Length > 0));
        /// What is wrong with a name for a new folder, or for the folder that has the old one. Null when it can be used.
        public static string Wrong(string name, string old)
        {
            string n = Clean(name); if (n.Length == 0) return "Give the folder a name.";
            if (n.Length > 100) return "This name is too long.";
            foreach (string p in n.Split('/'))
            {
                char bad = p.FirstOrDefault(c => c < ' ' || "<>:\"|?*".IndexOf(c) >= 0); if (bad != 0) return bad < ' ' ? "This name has a sign in it that Windows does not allow." : "A folder's name cannot have " + bad + " in it.";
                if (p.StartsWith(".") || p.EndsWith(".")) return "A folder's name cannot start or end with a dot.";
                if (Regex.IsMatch(p, @"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\..*)?$", RegexOptions.IgnoreCase)) return "Windows does not allow the name \u201C" + p + "\u201D.";
            }
            if (old != null && n.Equals(old, StringComparison.OrdinalIgnoreCase)) return null;
            if (old != null && (n + "/").StartsWith(old + "/", StringComparison.OrdinalIgnoreCase)) return "A folder cannot go into itself.";
            string at = ""; foreach (string p in n.Split('/')) { at += (at.Length > 0 ? "/" : "") + p; if (ItemFolders.IsItem(Full(at))) return "\u201C" + p + "\u201D is the folder of an item. Choose another name."; }
            return Directory.Exists(Full(n)) || File.Exists(Full(n)) ? "There is already a folder with this name." : null;
        }

        /// Every folder in Items is a pack, also one from before there were packs. Folders inside only when they have a pack.json.
        public static bool IsPack(string folder) => folder.Length > 0 && folder != Folds.Other && (!folder.Contains('/') || PackInfo.Read(Full(folder)) != null);
        /// Where an item can be moved to: packs and folders, and out of them.
        public static List<string> Places() => All().OrderBy(f => string.Join("\u0001", f.Split('/').Select(n => n.TrimStart('_'))), StringComparer.OrdinalIgnoreCase).Concat(new[] { Folds.Other }).ToList();
        public static string Kind(string folder) => folder == Folds.Other ? "Single items" : IsPack(folder) ? "Pack" + (PackInfo.Read(Full(folder)) is PackInfo p && p.Author.Length > 0 ? " by " + p.Author : "") : "Folder";

        public static void Begin() => moves.Clear();
        /// Where something is now that was there before Begin.
        public static string Now(string dir)
        {
            foreach (var m in moves) if ((dir + Path.DirectorySeparatorChar).StartsWith(m.Key + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) dir = m.Value + dir.Substring(m.Key.Length);
            return dir;
        }
        private static void Move(string from, string to)
        {
            try { if (from.Equals(to, StringComparison.OrdinalIgnoreCase)) { string between = from + "~"; Directory.Move(from, between); from = between; Directory.Move(from, to); from = to; } else Directory.Move(from, to); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Exception("\u201C" + Path.GetFileName(from).TrimStart('_') + "\u201D could not be moved. Is it open in another program?"); }
            moves.Add(new KeyValuePair<string, string>(from, to));
        }

        public static void Make(string name) => Directory.CreateDirectory(Full(Clean(name)));
        public static void Rename(string old, string name)
        {
            string now = Clean(name); if (now == old) return;
            Directory.CreateDirectory(Full(Folds.Outer(now))); Move(Full(old), Full(now)); Folds.Renamed(old, now);
        }
        /// Puts an item into a folder, "" for none.
        public static void Put(string dir, string folder)
        {
            if (ItemFolders.Under(dir).Equals(folder, StringComparison.OrdinalIgnoreCase)) return;
            string parent = Full(folder), name = Path.GetFileName(dir), bare = name.TrimStart('_'), free = Item.FreeFolder(parent, bare);
            // without an ID of its own it goes by its folder's name, which must not change then
            if (free != bare && !Item.Load(dir, false).Json.ContainsKey("id")) throw new Exception("There is already a folder called \u201C" + bare + "\u201D there. Save the item once, then it can be moved.");
            Move(dir, Path.Combine(parent, (name.StartsWith("_") ? "_" : "") + free));
        }
        /// Exactly these items lie directly in the folder afterwards. The ones taken out go one folder up.
        public static void Fill(string folder, IEnumerable<string> dirs)
        {
            var want = new HashSet<string>(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string d in ItemFolders.All()) if (want.Contains(d)) Put(d, folder); else if (ItemFolders.Under(d).Equals(folder, StringComparison.OrdinalIgnoreCase)) Put(d, Folds.Outer(folder));
        }
        /// A new folder, or an old one under the name it has now, with exactly these items.
        public static void Arrange(string old, string name, List<string> dirs) { if (old == null) Make(name); else Rename(old, name); Fill(Clean(name), dirs.Select(Now).ToList()); }
        /// The folder that a pack with this name lies in. An old one keeps its place, and its folder too while the name stays. "_" at the start switches it off.
        public static string ForPack(string old, string typed)
        {
            string n = PackInfo.Clean(typed); bool off = n.StartsWith("_"); n = n.TrimStart('_').Trim(); if (n.Length == 0) return "";
            if (old != null && PackTyped(old) == (off ? "_" : "") + n) return old;
            string outer = old == null ? "" : Folds.Outer(old); return (outer.Length > 0 ? outer + "/" : "") + (off ? "_" : "") + Import.CleanName(n);
        }
        /// The name of a pack, as it is typed.
        public static string PackTyped(string folder) => (folder.Substring(folder.LastIndexOf('/') + 1).StartsWith("_") ? "_" : "") + (PackInfo.Read(Full(folder))?.Name ?? Folds.Name(folder));
        /// Makes a pack, or changes one, or makes a folder one. Gives back its folder.
        public static string ArrangePack(string old, PackInfo pack, List<string> dirs)
        {
            string now = ForPack(old, pack.Name); pack.Name = PackInfo.Clean(pack.Name).TrimStart('_').Trim();
            bool mine = old == null || PackInfo.Read(Full(old)) == null; Arrange(old, now, dirs); pack.Store(Full(now)); if (mine) PackInfo.Remember(pack.Author); return now;
        }
        /// Takes a folder away. Everything in it goes one folder up. False when it had other files, so it is still there.
        public static bool Remove(string folder)
        {
            string dir = Full(folder), up = Folds.Outer(folder); List<string> inside = All().Where(f => Folds.Outer(f).Equals(folder, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (string f in inside) if (Directory.Exists(Path.Combine(Full(up), Path.GetFileName(Full(f))))) throw new Exception("There is already a folder called \u201C" + Folds.Name(f) + "\u201D outside. Rename one of them first.");
            Fill(folder, new string[0]);
            foreach (string f in inside) { string to = (up.Length > 0 ? up + "/" : "") + Path.GetFileName(Full(f)); Move(Full(f), Full(to)); Folds.Renamed(f, to); }
            Folds.Renamed(folder, null);
            if (Directory.GetFileSystemEntries(dir).All(f => Path.GetFileName(f).Equals(PackInfo.FileName, StringComparison.OrdinalIgnoreCase))) File.Delete(Path.Combine(dir, PackInfo.FileName));   // it only told about this folder
            if (Directory.GetFileSystemEntries(dir).Length > 0) return false;
            Directory.Delete(dir); return true;
        }
    }

    public static class ItemFolders
    {
        private static string root;
        public static string Root { get => root; set => root = Path.GetFullPath(value); }   // written one way, so that paths can be compared

        public static List<string> All()
        {
            var found = new List<string>();
            if (Root != null && Directory.Exists(Root)) Look(Root, 0, found);
            return found;
        }
        public static bool IsItem(string d) => File.Exists(Path.Combine(d, "item.json")) || new[] { "cover", "pack", "header" }.Any(n => Item.Find(d, n) != null);
        internal static void Look(string dir, int depth, List<string> found, List<string> folders = null)
        {
            string[] inside;
            try { inside = Directory.GetDirectories(dir); } catch (Exception) { return; }
            foreach (string d in inside.OrderBy(d => Path.GetFileName(d).TrimStart('_'), StringComparer.OrdinalIgnoreCase))
            {
                if (Path.GetFileName(d).StartsWith(".")) continue;
                // One with a cover and no item.json is an item that lost it: it is shown as one that needs fixing.
                if (IsItem(d)) found.Add(d);
                else if (depth < 30) { folders?.Add(d); Look(d, depth + 1, found, folders); }
            }
        }

        /// The folders an item lies in, "" for one directly in Items.
        public static string Under(string dir)
        {
            string parent = Path.GetDirectoryName(Path.GetFullPath(dir)), root = Path.GetFullPath(Root ?? parent).TrimEnd('\\', '/');
            return parent.Length > root.Length && parent.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? parent.Substring(root.Length + 1).Replace('\\', '/') : "";
        }

        /// "_name" switches an item off, or everything in a folder.
        public static bool Off(string dir) => OffFolder(dir) != null;
        public static string OffFolder(string dir) => (Path.GetFileName(dir) + "/" + Under(dir)).Split('/').FirstOrDefault(n => n.StartsWith("_") || n.StartsWith("."));

        /// An id somebody wrote: capitals become small, and everything but letters, digits, - and _ becomes a dash.
        public static string KeepId(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9_]+", "-").Trim('-', '_');
        private static string Bare(string id) => Regex.Replace(id, "[-_]", "");

        /// An id made from a name. Items without an id of their own go by their folder's name like this in saved games, so this must stay as it is.
        public static string CleanId(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

        /// The id an item has in saved games: the one in item.json, else its folder name.
        public static string IdOf(string dir)
        {
            string id = null;
            try { if (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(Path.Combine(dir, "item.json"))) is Dictionary<string, object> d && d.TryGetValue("id", out object v) && v != null) id = KeepId(Convert.ToString(v, CultureInfo.InvariantCulture)); } catch (Exception) { }
            return string.IsNullOrEmpty(id) ? CleanId(Path.GetFileName(dir)) : id;
        }

        /// The folder of another item with this id. A card set's id loses its - and _ in the game, so they do not count.
        public static string Other(string id, string than, bool onlyOn) => All().FirstOrDefault(d => !string.Equals(d, than, StringComparison.OrdinalIgnoreCase) && !(onlyOn && Off(d)) && Bare(IdOf(d)) == Bare(id));

        public static string FreeId(string title)
        {
            string slug = KeepId(title);
            if (slug.Length > 48) slug = slug.Substring(0, 48).Trim('-', '_');
            if (slug.Length == 0) slug = "item";
            var taken = new HashSet<string>(All().Select(d => Bare(IdOf(d))));
            string id = slug;
            for (int n = 2; taken.Contains(Bare(id)); n++) id = slug + "-" + n;
            return id;
        }
    }

    /// One item folder: item.json and its pictures. Fields this app does not know are kept as they are.
    public class Item
    {
        public string Dir;                    // null until the first save
        public Dictionary<string, object> Json = new Dictionary<string, object>();
        private Format format = Format.All[0];
        public Format Format { get => format.For(Model); set => format = value; }
        public string Id = "";                // what saved games know it by; empty: made from the title at the first save
        private string savedId = "", savedTitle = "";
        public string Into;                   // a copy goes into the same folder as the first one
        public string Title = "", TitleJa = "", Circle = "", Model = "";
        public int Heat;
        public List<string> Tags = new List<string>();
        public int? Retail, Wholesale, Quality, FromDay;   // FromDay: sold from that day of the save on
        public double? Hype;
        public SaleEvents Events = new SaleEvents();
        public bool Limited, FullPages;      // FullPages: the pages of a book have no margins and no numbers
        public Dictionary<string, double> Appeal = new Dictionary<string, double>();
        public Pic Back;
        private Pic cover, spine, box;
        /// What a box shows a part of while it has no picture of its own: the cover, or the rarest card of a set.
        public Pic Usual => Cover ?? (Format.Id == Sets.Cards ? Entries.Where(e => e.Art != null).OrderByDescending(e => e.Power).Select(e => e.Art).FirstOrDefault() : null);
        /// The box of a pillow is kept apart: a spine is no picture for it when the type is changed.
        public Pic Spine { get => Format.Boxed ? box : spine; set { if (Format.Boxed) box = value; else spine = value; } }
        /// A box that shows a part of the cover goes along when the cover changes.
        public Pic Cover
        {
            get => cover;
            set
            {
                Pic was = cover; cover = value; Artwork a = box?.Edit;
                if (was == null || was == value || a?.Base == null || a.Base != was && !a.Base.Bytes.SequenceEqual(was.Bytes)) return;
                if (value == null) { box = null; return; }
                a = a.Copy(); a.Base = value; a.Twin = null; box = a.Render();
            }
        }
        public Shape3D Shape;
        public bool OwnShape;                 // loose figures: use Shape and not one of the game's models
        public double? Height, Look;          // metres; what a decoration adds to the shop's look
        public double Turn, Tilt;
        public string Series = "";                 // null: written by hand in a form this app leaves alone
        public bool UsesShape => Format.Id == "prop" || Format.Id == "figure_loose" && OwnShape;
        public double UsualHeight => Format.Decor != null ? Format.Decor.Height : DecorKind.FigureHeight;
        public double MaxHeight => Format.Decor != null ? Format.Decor.MaxHeight : DecorKind.FigureMax;
        public bool PictureReady => Cover != null || UsesShape && Shape != null;

        /// Width, height and depth in metres as the mod will make it; null while that is not known yet.
        public double[] Size()
        {
            if (UsesShape)
            {
                if (Shape == null) return null;
                Shape.Placed(Math.Min(MaxHeight, Height ?? UsualHeight), Turn, Tilt, Format.Decor != null ? DecorKind.MaxWidth : DecorKind.FigureWidth, out double[] s);
                return s;
            }
            if (Format.Decor == null) return new[] { Format.W, Format.H, Format.D };
            if (Cover == null) return null;
            double aspect = (double)Cover.Image.PixelWidth / Cover.Image.PixelHeight;
            Format.Decor.Size(Height ?? 0, aspect, out double w, out double h);
            if (Format.Id == "cutout") { Outline o = Cover.Outline; w = h * aspect * (o.X.Max() - o.X.Min()) / (o.Y.Max() - o.Y.Min()); }
            return new[] { w, h, 0 };
        }
        public List<Pic> Pages = new List<Pic>();

        // capsule toys and card sets
        public List<Entry> Entries = new List<Entry>();
        public string Kind = "keychain", Code = "";
        public bool Finished;                 // the pictures are complete cards
        public string PrintsFrom;             // a copy takes those pictures along from here
        private bool ownPrints;               // header, pack or box drawn by hand: never replaced
        public int Next;                      // the number the next prize or card gets
        public string CodeOrUsual => Code.Length > 0 ? Code : Sets.CodeFor(Title);
        public bool PagesChanged, HasSkin;
        public string Problem;                // why its item.json could not be read

        public bool On => Dir == null || !ItemFolders.Off(Dir);
        public string Name => Title.Length > 0 ? Title : Dir != null ? Path.GetFileName(Dir).TrimStart('_') : "New item";

        private static readonly string[] Known = { "id", "title", "title_en", "titleEn", "name_en", "name", "title_ja", "titleJa", "title_jp", "titleJp", "name_ja", "circle", "artist", "brand", "maker",
            "format", "heat", "heat_tier", "tier", "tags", "genres", "retail", "retail_price", "price", "list_price", "msrp", "wholesale", "wholesale_price", "cost",
            "hype", "popularity", "quality", "limited", "appeal", "model_from", "height", "look", "model_turn", "model_tilt", "cover_auto", "kind", "code", "finished_cards", "auto_prints", "prizes", "cards", "next_no", "from_day", "rush", "rush_days", "sale_day", "sale_days", "sale_every", "sale_off", "spreads", "full_pages" };

        public static Item Load(string dir, bool pictures)
        {
            dir = Path.GetFullPath(dir);
            var it = new Item { Dir = dir };
            try
            {
                string path = Path.Combine(dir, "item.json");
                if (!File.Exists(path)) throw new Exception("item.json is missing");
                it.Json = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string, object> ?? throw new Exception("item.json is empty");
                it.Read();
            }
            catch (Exception ex)
            {
                it.Json = new Dictionary<string, object>();
                it.Problem = ex.Message;
            }
            it.Id = it.savedId = ItemFolders.IdOf(dir); it.savedTitle = it.Title;
            it.HasSkin = Find(dir, "skin") != null;
            if (pictures)
            {
                if (it.Format.IsSet) it.LoadEntries(dir);
                if (!it.AutoCover) it.Cover = TryLoad(it, Find(dir, "cover"));
                string shape = Shape3D.Find(dir);
                if (shape != null && (it.Format.Id == "prop" || it.Format.Id == "figure_loose"))
                {
                    it.OwnShape = true;
                    try { it.Shape = Shape3D.Load(shape); }
                    catch (Exception ex) { it.Problem = it.Problem ?? ex.Message; }
                }
                it.Back = TryLoad(it, Find(dir, "back"));
                it.Spine = TryLoad(it, Find(dir, "spine"));
                if (it.box != null && it.box.Image.PixelWidth < it.box.Image.PixelHeight * .3) it.box = null;   // the spine of a book it was before
                string pages = Path.Combine(dir, "pages");
                if (Directory.Exists(pages))
                    foreach (string f in Sorted(Directory.GetFiles(pages).Where(Readable)))
                    {
                        string stem = Path.GetFileNameWithoutExtension(f);
                        if (stem.EndsWith("_mosaic", StringComparison.OrdinalIgnoreCase)) continue;
                        Pic p = TryLoad(it, f);
                        if (p == null) continue;
                        string twin = Find(pages, stem + "_mosaic");
                        if (twin != null) { p.Mosaic = File.ReadAllBytes(twin); p.MosaicExt = Path.GetExtension(twin); }
                        it.Pages.Add(p);
                    }
                foreach (var one in it.Pictures()) one.Value.Edit = Artwork.Read(Path.Combine(dir, "edit"), one.Key, one.Value);
                // items of other people come without what their pages were made of
                foreach (object s in ItemMaker.Json.List(it.Any("spreads")).Where(ItemMaker.Json.Number))
                {
                    int n = Convert.ToInt32(s) - 1; if (n < 0 || n + 1 >= it.Pages.Count || it.Pages[n].Edit != null || it.Pages[n + 1].Edit != null) continue;
                    try { it.JoinPages(n); } catch (Exception) { }
                }
            }
            return it;
        }

        private bool AutoCover => Any("cover_auto") is bool b && b;

        private static Pic TryLoad(Item it, string path)
        {
            if (path == null) return null;
            try { return Pic.Load(path); }
            catch (Exception ex) { it.Problem = it.Problem ?? ex.Message; return null; }
        }

        private static bool Readable(string f) => new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(f).ToLowerInvariant());
        public static string Find(string dir, string name) => new[] { ".png", ".jpg", ".jpeg" }.Select(e => Path.Combine(dir, name + e)).FirstOrDefault(File.Exists);
        public static IEnumerable<string> Sorted(IEnumerable<string> files) =>
            files.OrderBy(f => Regex.Replace(Path.GetFileName(f), "[0-9]+", m => m.Value.PadLeft(8, '0')), StringComparer.OrdinalIgnoreCase);

        private object Any(params string[] keys)
        {
            foreach (string k in keys) if (Json.TryGetValue(k, out object v) && v != null) return v;
            return null;
        }
        private static string Text(object v, params string[] inner)
        {
            if (v is Dictionary<string, object> d) return inner.Where(d.ContainsKey).Select(k => d[k] as string).FirstOrDefault() ?? "";
            return v == null || v is object[] ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
        }
        private static double? Num(object v)
        {
            if (v == null || v is bool || v is object[] || v is IDictionary) return null;
            return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : (double?)null;
        }
        private static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));

        private void Read()
        {
            object title = Any("title_en", "titleEn", "title", "name_en", "name");
            Title = Text(title, "en");
            TitleJa = Text(Any("title_ja", "titleJa", "title_jp", "titleJp", "name_ja"));
            if (TitleJa.Length == 0 && title is Dictionary<string, object>) TitleJa = Text(title, "ja", "jp");
            Circle = Text(Any("circle", "artist", "brand", "maker"), "en", "ja", "key");
            Format = Format.Get(Text(Any("format"))) ?? throw new Exception("item.json has no type the game knows");
            Heat = (int)Clamp(Num(Any("heat", "heat_tier", "tier")) ?? 0, 0, 5);
            object tags = Any("tags", "genres");
            if (tags is object[] a) Tags = a.Where(x => x != null).Select(x => x.ToString()).Distinct().ToList();
            else if (tags is string s) Tags = s.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
            Retail = Price(Any("retail", "retail_price", "price", "list_price", "msrp"));
            Wholesale = Price(Any("wholesale", "wholesale_price", "cost"));
            FromDay = Num(Any("from_day")) is double day && day > 1 ? (int?)Math.Min(9999, day) : null;
            Events = SaleEvents.Read(k => Any(k));
            Hype = Num(Any("hype", "popularity"));
            if (Hype > 1.5) Hype /= 100;
            if (Hype != null) Hype = Hype < 0 ? null : (double?)Clamp(Hype.Value, 0, 1);
            Quality = (int?)Num(Any("quality"));
            if (Quality != null) Quality = (int)Clamp(Quality.Value, 0, 100);
            Limited = Any("limited") is bool b && b;
            FullPages = Any("full_pages") is bool full && full;
            Model = Text(Any("model_from"));
            if (Format.Id == "goods" && Model.StartsWith("goods_key")) { Format = Format.Get(Charm.Id); Model = ""; }   // how keychains were made before version 1.2
            Series = Any("series") is Dictionary<string, object> ? null : Text(Any("series"));
            Height = Num(Any("height")) is double tall && tall > 0 ? (double?)Clamp(tall, .01, MaxHeight) : null;
            Look = Num(Any("look")) is double look ? (double?)Clamp(look, 0, 10) : null;
            Turn = Num(Any("model_turn")) ?? 0; Tilt = Num(Any("model_tilt")) ?? 0;
            if (Format.IsSet) ReadEntries();
            if (Any("appeal") is Dictionary<string, object> ap)
                foreach (var kv in ap) if (Num(kv.Value) is double v) Appeal[kv.Key] = Clamp(v, 0, 1);
        }
        private void ReadEntries()
        {
            Kind = Sets.KindOf(Text(Any("kind"))); Code = Text(Any("code")).ToUpperInvariant();
            Finished = Any("finished_cards") is bool b && b;
            if (Format.Id == Sets.Gacha) Retail = Sets.Prices.OrderBy(p => Math.Abs(p - (Num(Any("price", "retail")) ?? 300))).First();
            int at = 0;
            foreach (var d in ((Any(Format.Id == Sets.Gacha ? "prizes" : "cards") as object[]) ?? new object[0]).OfType<Dictionary<string, object>>())
            {
                at++;
                object V(string k) => d.TryGetValue(k, out object v) ? v : null;
                int? N(string k, int lo, int hi) => Num(V(k)) is double n ? (int?)Clamp(n, lo, hi) : null;
                string rarity = Text(V("rarity")).Trim().ToUpperInvariant();
                var e = new Entry
                {
                    Json = d, No = N("no", 1, Sets.MaxCards) ?? at, Name = Text(V("name")), NameJa = Text(V("name_ja")), Secret = V("secret") is bool x && x, Rarity = Sets.Rarities.Contains(rarity) ? rarity : "C",
                    Element = Text(V("element")).Trim().ToLowerInvariant(), Flavor = Text(V("flavor")), FlavorJa = Text(V("flavor_ja")), Cost = N("cost", 0, 6), Attack = N("attack", 0, 99), Health = N("health", 1, 99),
                    Turn = Num(V("model_turn")) ?? 0, Tilt = Num(V("model_tilt")) ?? 0
                };
                if (Entries.All(o => o.No != e.No)) Entries.Add(e);
            }
            Next = (int)Math.Max(Num(Any("next_no")) ?? 0, Entries.Select(e => e.No).DefaultIfEmpty(0).Max() + 1);
        }

        private void LoadEntries(string dir)
        {
            bool cards = Format.Id == Sets.Cards, auto = Any("auto_prints") is bool b && b;
            ownPrints = !auto && new[] { "header", "pack", "box" }.Any(n => Find(dir, n) != null);
            string folder = Path.Combine(dir, cards ? "cards" : "prizes"), art = Path.Combine(folder, "art");
            if (cards && !Finished && Entries.Count > 0 && Entries.All(e => Find(art, e.No.ToString()) == null)) Finished = true;   // put together by hand
            foreach (Entry e in Entries)
            {
                string given = Text(e.Json.TryGetValue("picture", out object g) ? g : null), model = Text(e.Json.TryGetValue("model", out object m) ? m : null);
                bool made = e.Json.TryGetValue("picture_auto", out object pa) && pa is bool pb && pb;
                string pic = given.Length > 0 ? Path.Combine(dir, given) : Find(art, e.No.ToString()) ?? Find(folder, e.No.ToString());
                if (pic != null && !File.Exists(pic)) { Problem = Problem ?? "the picture " + given + " is missing"; pic = null; }
                e.Art = TryLoad(this, pic);
                if (!made) e.Own = e.Art;
                string shape = model.Length > 0 ? Path.Combine(dir, model) : ModelFile.Types.Select(t => Path.Combine(folder, e.No + t)).FirstOrDefault(File.Exists);
                if (!cards && shape != null && File.Exists(shape)) try { e.Shape = Shape3D.Load(shape); } catch (Exception ex) { Problem = Problem ?? ex.Message; }
            }
        }

        private List<object> EntriesJson()
        {
            bool cards = Format.Id == Sets.Cards;
            string[] mine = { "no", "name", "name_ja", "secret", "rarity", "element", "flavor", "flavor_ja", "cost", "attack", "health", "picture", "model", "picture_auto", "model_turn", "model_tilt" };
            return Entries.OrderBy(e => e.No).Select(e =>
            {
                var o = new Dictionary<string, object> { ["no"] = e.No };
                if (e.Name.Length > 0) o["name"] = e.Name;
                if (e.NameJa.Length > 0) o["name_ja"] = e.NameJa;
                if (!cards && e.Secret) o["secret"] = true;
                if (!cards && e.Own == null && e.Shape != null) o["picture_auto"] = true;
                if (!cards && e.Shape != null && e.Turn != 0) o["model_turn"] = e.Turn;
                if (!cards && e.Shape != null && e.Tilt != 0) o["model_tilt"] = e.Tilt;
                if (cards)
                {
                    o["rarity"] = e.Rarity; o["element"] = e.ElementOrUsual;
                    if (e.Cost != null) o["cost"] = e.Cost;
                    if (e.Attack != null) o["attack"] = e.Attack;
                    if (e.Health != null) o["health"] = e.Health;
                    if (e.Flavor.Length > 0) o["flavor"] = e.Flavor;
                    if (e.FlavorJa.Length > 0) o["flavor_ja"] = e.FlavorJa;
                }
                foreach (var kv in e.Json) if (!mine.Contains(kv.Key)) o[kv.Key] = kv.Value;
                return (object)o;
            }).ToList();
        }

        public Entry Add(Pic picture, string name)
        {
            Next = Math.Max(Next, Entries.Select(e => e.No).DefaultIfEmpty(0).Max() + 1);
            if (Next > Sets.MaxCards) throw new Exception("A set can have numbers up to " + Sets.MaxCards + ".");
            var n = new Entry { No = Next++, Art = picture, Own = picture, Name = name };
            Entries.Add(n);
            return n;
        }

        private void PutEntries()
        {
            bool cards = Format.Id == Sets.Cards;
            string folder = Path.Combine(Dir, cards ? "cards" : "prizes");
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry e in Entries)
            {
                if (cards)
                {
                    if (e.Art != null) { files["art\\" + e.No + e.Art.Ext] = e.Art.Bytes; files[e.No + ".jpg"] = Prints.Jpg(Prints.Card(this, e)); }
                }
                else
                {
                    if (e.Art != null) files[e.No + e.Art.Ext] = e.Art.Bytes;
                    if (Kind == "minifig" && e.Shape != null) files[e.No + e.Shape.Ext] = e.Shape.Bytes;
                }
            }
            Directory.CreateDirectory(cards ? Path.Combine(folder, "art") : folder);
            foreach (var kv in files)
            {
                string to = Path.Combine(folder, kv.Key);
                if (!(File.Exists(to) && new FileInfo(to).Length == kv.Value.Length && File.ReadAllBytes(to).SequenceEqual(kv.Value))) Replace(to, kv.Value);
            }
            // Numbered files that belong to nothing any more.
            foreach (string f in Directory.GetFiles(folder, "*", System.IO.SearchOption.AllDirectories))
                if (Regex.IsMatch(Path.GetFileNameWithoutExtension(f), "^[0-9]+$") && !files.ContainsKey(f.Substring(folder.Length + 1))) Recycle(f, false);

            if (ownPrints)
            {
                if (PrintsFrom != null)
                    foreach (string n in new[] { "header", "pack", "box" })
                        if (Find(PrintsFrom, n) is string own && Find(Dir, n) == null) File.Copy(own, Path.Combine(Dir, Path.GetFileName(own)));
                PrintsFrom = null;
                if (cards && Spine != null) Put("box", Shot(Prints.Box(this)));   // a picture chosen for the box wins over the old one
                return;
            }
            if (cards) { Put("pack", Shot(Prints.Pack(this))); Put("box", Shot(Prints.Box(this))); }
            else Put("header", Shot(Prints.Machine(this)));
        }
        private static Pic Shot(BitmapSource b) => new Pic { Bytes = Prints.Jpg(b), Ext = ".jpg", Image = b };

        private static int? Price(object v) => Num(v) is double d && d >= 1 ? (int?)Math.Min(999990, d) : null;

        public Dictionary<string, object> ToJson()
        {
            var o = new Dictionary<string, object>();
            if (Id.Length > 0) o["id"] = Id;
            o["title"] = Title;
            if (TitleJa.Length > 0) o["title_ja"] = TitleJa;
            if (Circle.Length > 0) o["circle"] = Circle;
            o["format"] = Format.Id;
            o["heat"] = Format.IsSurface ? 0 : Heat;
            if (Tags.Count > 0) o["tags"] = Tags;
            if (!string.IsNullOrEmpty(Series)) o["series"] = Series;
            if (Height != null && (Format.Decor != null || UsesShape)) o["height"] = Math.Round(Height.Value, 3);
            if (Look != null && Format.Decor != null && !Format.IsSurface) o["look"] = Math.Round(Look.Value, 2);
            if (UsesShape && Turn != 0) o["model_turn"] = Turn;
            if (UsesShape && Tilt != 0) o["model_tilt"] = Tilt;
            if (UsesShape && Cover == null) o["cover_auto"] = true;
            if (Retail != null) o["retail"] = Retail;
            if (Wholesale != null) o["wholesale"] = Wholesale;
            if (FromDay > 1) o["from_day"] = FromDay;
            if (SaleEvents.For(Format)) Events.Write(o);
            // where a picture goes across two pages, so that the mod joins them at the fold
            var list = new PageList(this); List<object> spreads = list.Book ? Enumerable.Range(0, Pages.Count).Where(list.Two).Select(i => (object)(i + 1)).ToList() : new List<object>(); if (spreads.Count > 0) o["spreads"] = spreads; else o.Remove("spreads");
            if (list.Book && FullPages) o["full_pages"] = true;
            if (Hype != null) o["hype"] = Math.Round(Hype.Value, 2);
            if (Quality != null) o["quality"] = Quality;
            if (Limited) o["limited"] = true;
            if (Model.Length > 0 && (Format.Id == "goods" || Format.Id == "figure_loose" && !OwnShape)) o["model_from"] = Model;
            if (Appeal.Count > 0) o["appeal"] = Appeal.ToDictionary(k => k.Key, k => (object)Math.Round(k.Value, 2));
            if (Format.IsSet)
            {
                bool cards = Format.Id == Sets.Cards;
                foreach (string k in new[] { "series", "tags", "hype", "quality", "limited", "appeal", "wholesale" }) o.Remove(k);
                if (cards) { o.Remove("circle"); o["code"] = CodeOrUsual; if (Finished) o["finished_cards"] = true; }
                else { o.Remove("retail"); o["price"] = Retail ?? 300; o["kind"] = Kind; }
                if (!ownPrints) o["auto_prints"] = true;
                o["next_no"] = Next;
                o[cards ? "cards" : "prizes"] = EntriesJson();
            }
            foreach (var kv in Json) if (!Known.Contains(kv.Key) && !(kv.Key == "series" && Series != null)) o[kv.Key] = kv.Value;
            return o;
        }

        /// What is wrong with the id, or null.
        public string IdProblem()
        {
            string id = ItemFolders.KeepId(Id);
            if (id.Length == 0) return Id.Trim().Length > 0 ? "Use letters a to z and digits." : null;
            string other = ItemFolders.Other(id, Dir, id == savedId);
            return other == null || !On && id == savedId ? null : "\u201C" + Load(other, false).Name + "\u201D already uses this ID. Choose another one.";
        }

        /// A new item, with everything of this one.
        public static Item Copy(string dir)
        {
            Item copy = Load(dir, true);
            copy.Into = Path.GetDirectoryName(dir); copy.PrintsFrom = dir; copy.Dir = null; copy.HasSkin = false; copy.Json.Remove("id"); copy.Id = copy.savedId = copy.savedTitle = ""; copy.Title += " (copy)";
            return copy;
        }

        private static string FolderName(string title, string id)
        {
            string slug = ItemFolders.CleanId(title);
            if (slug.Length > 48) slug = slug.Substring(0, 48).Trim('-');
            return slug.Length == 0 ? id : slug;
        }
        internal static string FreeFolder(string parent, string name)
        {
            string free = name;
            for (int n = 2; Directory.Exists(Path.Combine(parent, free)) || Directory.Exists(Path.Combine(parent, "_" + free)); n++) free = name + "-" + n;
            return free;
        }

        /// The folder takes a new ID as its name. Else one that was named after the title follows the title, and one you named yourself stays as it is.
        private void NameFolder()
        {
            string now = Path.GetFileName(Dir), bare = now.TrimStart('_'), was = FolderName(savedTitle, savedId), name = FolderName(Title, Id);
            if (savedId.Length > 0 && Id != savedId) { name = Id; if (bare.Equals(name, StringComparison.OrdinalIgnoreCase)) return; }
            else if (savedTitle.Length == 0 || name == was || !Regex.IsMatch(bare, "^" + Regex.Escape(was) + "(-[0-9]+)?$", RegexOptions.IgnoreCase)) return;
            string parent = Path.GetDirectoryName(Dir), to = Path.Combine(parent, (now.StartsWith("_") ? "_" : "") + FreeFolder(parent, name));
            try { Directory.Move(Dir, to); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return; }   // open somewhere: it keeps its old name
            if (Shape != null && Shape.Source != null && Shape.Source.StartsWith(Dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) Shape.Source = to + Shape.Source.Substring(Dir.Length);
            Dir = to;
        }

        /// Everything is written next to its target first, so a failed save never leaves half an item.
        public void Save(string itemsDir)
        {
            // The id is chosen once and stays when the title changes, else a shop would lose what it has of the item.
            if (IdProblem() is string wrong) throw new Exception(wrong);
            Id = ItemFolders.KeepId(Id);
            if (Id.Length == 0) Id = savedId.Length > 0 ? savedId : ItemFolders.FreeId(Title);
            if (Dir == null)
            {
                string parent = Into != null && Directory.Exists(Into) ? Into : itemsDir;
                string dir = Path.GetFullPath(Path.Combine(parent, FreeFolder(parent, FolderName(Title, Id))));
                Directory.CreateDirectory(dir);
                Dir = dir;
                PagesChanged = Pages.Count > 0;
            }
            Put("cover", Cover ?? (UsesShape && Shape != null ? ItemMaker.Preview.Portrait(this) : null));
            if (Format.IsSet) PutEntries();
            PutShape();
            Put("back", Back);
            Put("spine", Spine);
            if (PagesChanged)
            {
                string pages = Path.Combine(Dir, "pages"), fresh = Path.Combine(Dir, "pages.new");
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                if (Pages.Count > 0)
                {
                    Directory.CreateDirectory(fresh);
                    for (int i = 0; i < Pages.Count; i++)
                    {
                        File.WriteAllBytes(Path.Combine(fresh, (i + 1) + Pages[i].Ext), Pages[i].Bytes);
                        if (Pages[i].Mosaic != null) File.WriteAllBytes(Path.Combine(fresh, (i + 1) + "_mosaic" + Pages[i].MosaicExt), Pages[i].Mosaic);
                    }
                }
                if (Directory.Exists(pages)) Recycle(pages, true);
                if (Directory.Exists(fresh)) Directory.Move(fresh, pages);
                PagesChanged = false;
            }
            Artwork.Keep(Path.Combine(Dir, "edit"), Pictures().Where(p => p.Value.Edit != null));
            Dictionary<string, object> json = ToJson();
            Replace(Path.Combine(Dir, "item.json"), new UTF8Encoding(false).GetBytes(JsonText.Write(json)));
            Json = json;
            Problem = null;
            NameFolder();
            savedId = Id; savedTitle = Title; Into = null;
        }

        private void JoinPages(int n)
        {
            Pic both = Manga.Join(Pages[n + 1], Pages[n]); string pair = "shared-" + n;
            for (int i = 0; i < 2; i++) Pages[n + i].Edit = new Artwork { Base = both, Aspect = (double)both.Image.PixelWidth / both.Image.PixelHeight, Half = 2 - i, Pair = pair };
        }

        /// Everything that can be changed in the picture editor, with the name its parts are kept under.
        private IEnumerable<KeyValuePair<string, Pic>> Pictures()
        {
            var all = new List<KeyValuePair<string, Pic>>(); void Add(string name, Pic p) { if (p != null) all.Add(new KeyValuePair<string, Pic>(name, p)); }
            Add("cover", Cover); Add("back", Back); Add("spine", Spine);
            foreach (Entry e in Entries) Add("n" + e.No, e.Own);
            for (int i = 0; i < Pages.Count; i++) Add("p" + (i + 1), Pages[i]);
            return all;
        }

        private void PutShape()
        {
            string old = Shape3D.Find(Dir);
            if (UsesShape && Shape != null)
            {
                if (old != null && string.Equals(old, Shape.Source, StringComparison.OrdinalIgnoreCase)) return;
                string target = Path.Combine(Dir, "model" + Shape.Ext);
                Replace(target, Shape.Bytes);
                Shape.Source = target;
                if (old != null && !string.Equals(old, target, StringComparison.OrdinalIgnoreCase)) Recycle(old, false);
            }
            else if (old != null) Recycle(old, false);
        }

        private void Put(string name, Pic pic)
        {
            string target = pic != null ? Path.Combine(Dir, name + pic.Ext) : null;
            if (pic != null && !(File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(pic.Bytes))) Replace(target, pic.Bytes);
            foreach (string e in new[] { ".png", ".jpg", ".jpeg" })
            {
                string f = Path.Combine(Dir, name + e);
                if (File.Exists(f) && !string.Equals(f, target, StringComparison.OrdinalIgnoreCase)) Recycle(f, false);
            }
        }

        private static void Replace(string path, byte[] bytes)
        {
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static void Recycle(string path, bool folder)
        {
            if (folder) FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            else FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        public void Switch(bool on)
        {
            if (Dir == null || on == On) return;
            string name = Path.GetFileName(Dir), parent = Path.GetDirectoryName(Dir);
            if (on && !name.StartsWith("_")) throw new Exception("It lies in \u201C" + ItemFolders.OffFolder(Dir) + "\u201D, and everything in there is off. Take the _ off that folder's name.");
            if (on && ItemFolders.Other(savedId, Dir, true) is string other) throw new Exception("\u201C" + Load(other, false).Name + "\u201D has the same ID. Give this one another ID first.");
            string to = Path.Combine(parent, on ? name.TrimStart('_') : "_" + name);
            if (Directory.Exists(to)) throw new Exception("There is already a folder called " + Path.GetFileName(to) + ".");
            Directory.Move(Dir, to);
            Dir = to;
        }
    }

    public static class JsonText
    {
        public static string Write(object o) { var sb = new StringBuilder(); Put(sb, o, 0); return sb.Append('\n').ToString(); }

        private static void Put(StringBuilder sb, object o, int depth)
        {
            string pad = new string(' ', depth * 2 + 2), end = new string(' ', depth * 2);
            if (o == null) sb.Append("null");
            else if (o is bool b) sb.Append(b ? "true" : "false");
            else if (o is string s) Quote(sb, s);
            else if (o is IDictionary<string, object> d)
            {
                if (d.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                int n = 0;
                foreach (var kv in d)
                {
                    sb.Append(pad); Quote(sb, kv.Key); sb.Append(": "); Put(sb, kv.Value, depth + 1);
                    sb.Append(++n < d.Count ? ",\n" : "\n");
                }
                sb.Append(end).Append('}');
            }
            else if (o is IEnumerable list)
            {
                if (o is List<object> rows && rows.Count > 0)
                {
                    sb.Append("[\n");
                    for (int i = 0; i < rows.Count; i++) { sb.Append(pad); Put(sb, rows[i], depth + 1); sb.Append(i + 1 < rows.Count ? ",\n" : "\n"); }
                    sb.Append(end).Append(']');
                    return;
                }
                sb.Append('[');
                bool first = true;
                foreach (object x in list) { if (!first) sb.Append(", "); first = false; Put(sb, x, depth + 1); }
                sb.Append(']');
            }
            else sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
        }

        private static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}
