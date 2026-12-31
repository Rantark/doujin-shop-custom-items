using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using CustomItems.Shared;

namespace ItemMaker
{
    internal static class Ui
    {
        public static SolidColorBrush Brush(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
        public static readonly Brush Berry = Brush("#C93469"), Line = Brush("#C98AA0"), Soft = Brush("#75536A"), Panel = Brush("#F9E7EC"), Pink = Brush("#F6DDE4"), Bad = Brush("#B3261E");
        public static Path Icon(string data, Brush stroke, double thickness = 1.7) => new Path { Data = Geometry.Parse(data), Stroke = stroke, StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };

        /// The picture cropped to a shape around its middle: the crop the game makes.
        public static ImageBrush Crop(BitmapSource img, double aspect, double y = .5)
        {
            double a = (double)img.PixelWidth / img.PixelHeight;
            double w = a > aspect ? aspect / a : 1, h = a > aspect ? 1 : a / aspect;
            var b = new ImageBrush(img) { Viewbox = new Rect((1 - w) / 2, (1 - h) * y, w, h), Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality);
            b.Freeze();
            return b;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource> filled = new System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource>();

        /// The picture on paper: see-through parts are filled. In the 3D preview the paper cannot be a second face behind the picture:
        /// at the same depth some graphics cards show the paper, or stripes of both.
        public static BitmapSource OnPaper(BitmapSource img, Color paper)
        {
            if (filled.TryGetValue(img, out BitmapSource done)) return done;
            var from = new FormatConvertedBitmap(img, PixelFormats.Pbgra32, null, 0);
            int w = from.PixelWidth, h = from.PixelHeight; var px = new byte[w * h * 4]; from.CopyPixels(px, w * 4, 0);
            bool clear = false;
            for (int i = 0; i < px.Length; i += 4)
            {
                int rest = 255 - px[i + 3]; if (rest == 0) continue;
                clear = true;
                px[i] = (byte)Math.Min(255, px[i] + (paper.B * rest + 127) / 255); px[i + 1] = (byte)Math.Min(255, px[i + 1] + (paper.G * rest + 127) / 255); px[i + 2] = (byte)Math.Min(255, px[i + 2] + (paper.R * rest + 127) / 255); px[i + 3] = 255;
            }
            done = img;
            if (clear) { done = BitmapSource.Create(w, h, img.DpiX, img.DpiY, PixelFormats.Bgr32, null, px, w * 4); done.Freeze(); }
            filled.Add(img, done);
            return done;
        }

        public static Color Average(BitmapSource img, double shade)
        {
            var small = new FormatConvertedBitmap(new TransformedBitmap(img, new ScaleTransform(Math.Min(1, 24.0 / img.PixelWidth), Math.Min(1, 24.0 / img.PixelHeight))), PixelFormats.Bgra32, null, 0);
            var px = new byte[small.PixelWidth * small.PixelHeight * 4];
            small.CopyPixels(px, small.PixelWidth * 4, 0);
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i += 4) { b += px[i]; g += px[i + 1]; r += px[i + 2]; }
            double k = shade * 4 / px.Length;
            return Color.FromRgb((byte)(r * k), (byte)(g * k), (byte)(b * k));
        }
    }

    /// A place for one picture: click to choose, or drop a file on it.
    internal class Slot : StackPanel
    {
        public Action<string> Chosen;
        public Action Removed, Enlarge, Make, Crop; private readonly Button crop; public bool CanCrop = true;
        private readonly Button button, large;
        private readonly Border art;
        private readonly Rectangle dash;
        private readonly TextBlock empty;
        private readonly Button remove;
        private string name; public string Label => name;
        private readonly TextBlock label;

        public Slot(string name, string emptyText, ResourceDictionary res)
        {
            this.name = name;
            Margin = new Thickness(0, 0, 18, 0);
            VerticalAlignment = VerticalAlignment.Top;
            var g = new Grid();
            dash = new Rectangle { RadiusX = 8, RadiusY = 8, Stroke = Ui.Line, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = Brushes.White };
            empty = new TextBlock { Text = emptyText, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6), FontSize = 13, FontWeight = FontWeights.Normal, Foreground = Ui.Soft };
            art = new Border { CornerRadius = new CornerRadius(4) };
            g.Children.Add(dash); g.Children.Add(empty); g.Children.Add(art);
            var t = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            button = new Button { Content = g, Template = t, Cursor = Cursors.Hand, AllowDrop = true, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, FocusVisualStyle = (Style)res["Focus"] };
            button.Click += (s, e) =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose the " + this.name.ToLower(), Filter = MainWindow.PictureFilter };
                if (d.ShowDialog() == true) Chosen(d.FileName);
            };
            button.MouseEnter += (s, e) => dash.Stroke = Ui.Berry;
            button.MouseLeave += (s, e) => { dash.Stroke = Ui.Line; dash.Fill = Brushes.White; };
            button.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; dash.Fill = Ui.Pink; dash.Stroke = Ui.Berry; e.Handled = true; };
            button.DragLeave += (s, e) => { dash.Fill = Brushes.White; dash.Stroke = Ui.Line; };
            button.Drop += (s, e) => { dash.Fill = Brushes.White; if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) Chosen(f[0]); e.Handled = true; };
            Children.Add(button);
            Children.Add(label = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(0, 7, 0, 0) });
            remove = new Button { Content = "Remove", Style = (Style)res["Link"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 0, 0, 0) };
            AutomationProperties.SetName(remove, "Remove the " + name.ToLower());
            remove.Click += (s, e) => Removed();
            large = new Button { Content = "Enlarge", Style = (Style)res["Link"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 0, 0, 0) };
            AutomationProperties.SetName(large, "See the " + name.ToLower() + " large");
            large.Click += (s, e) => Enlarge();
            var make = new Button { Content = "Make", Style = (Style)res["Link"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 0, 0, 0), ToolTip = "Describe it, and ComfyUI on your computer draws it" };
            AutomationProperties.SetName(make, "Make a picture for the " + name.ToLower());
            make.Click += (s, e) => Make();
            crop = new Button { Content = "Crop", Style = (Style)res["Link"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 0, 0, 0), ToolTip = "Choose which part of the picture shows" };
            AutomationProperties.SetName(crop, "Choose which part of the picture shows on the " + name.ToLower()); crop.Click += (s, e) => Crop();
            Children.Add(make); Children.Add(crop); Children.Add(large); Children.Add(remove);
        }

        public void Rename(string text, string emptyText)
        {
            name = label.Text = text;
            empty.Text = emptyText;
            AutomationProperties.SetName(remove, "Remove the " + text.ToLower()); AutomationProperties.SetName(large, "See the " + text.ToLower() + " large");
        }

        /// `usual` is what the game shows while there is no picture: its upper part.
        public void Show(Pic pic, double width, double height, Pic usual = null)
        {
            button.Width = width; button.Height = height;
            art.Background = pic != null ? Ui.Crop(pic.Image, width / height) : usual != null ? Ui.Crop(usual.Image, width / height, 0) : null;
            dash.Visibility = empty.Visibility = pic == null && usual == null ? Visibility.Visible : Visibility.Hidden;
            crop.Visibility = (pic ?? usual) != null && CanCrop ? Visibility.Visible : Visibility.Collapsed;
            large.Visibility = remove.Visibility = pic != null ? Visibility.Visible : Visibility.Hidden;
            AutomationProperties.SetName(button, name + (pic == null ? ", empty, choose a picture" : ", choose another picture"));
        }
    }

    /// A slider whose value can also be left to the game.
    internal class AutoSlider : DockPanel
    {
        public Action Changed;
        private readonly Slider slider;
        private readonly TextBlock text;
        private readonly Button reset;
        private double start;
        private readonly Func<double, string> words;
        private bool quiet;
        public double? Value { get; private set; }

        /// `words` turns a value into text; without it the slider runs from 0 to 100%.
        public AutoSlider(string label, double start, ResourceDictionary res, Func<double, string> words = null, double max = 100, double step = 5)
        {
            this.start = start;
            this.words = words;
            Margin = new Thickness(0, 0, 0, 6);
            var l = new TextBlock { Text = label, Width = 130, VerticalAlignment = VerticalAlignment.Center };
            reset = new Button { Content = words != null ? "Usual" : "Automatic", Style = (Style)res["Link"], VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(reset, label + (words != null ? ": back to the usual value" : ": set to automatic"));
            text = new TextBlock { Width = words != null ? 64 : 78, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, FontSize = 13 };
            slider = new Slider { Minimum = 0, Maximum = max, SmallChange = step, LargeChange = max / 10, IsSnapToTickEnabled = true, TickFrequency = step, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(slider, label);
            slider.ValueChanged += (s, e) => { if (quiet) return; Value = slider.Value; Draw(); Changed(); };
            reset.Click += (s, e) => { Set(null); Changed(); };
            SetDock(l, Dock.Left); SetDock(reset, Dock.Right); SetDock(text, Dock.Right);
            Children.Add(l); Children.Add(reset); Children.Add(text); Children.Add(slider);
            Set(null);
        }

        public void Range(double min, double max, double usual) { quiet = true; slider.Minimum = min; slider.Maximum = max; slider.LargeChange = (max - min) / 10; start = usual; quiet = false; Set(Value); }
        public void Set(double? v) { quiet = true; Value = v; slider.Value = v ?? start; quiet = false; Draw(); }
        private void Draw()
        {
            text.Text = words != null ? words(Value ?? start) : Value == null ? "Automatic" : Math.Round(Value.Value) + "%";
            text.Foreground = Value == null ? Ui.Soft : Brushes.Black;
            slider.Foreground = Value == null ? Ui.Line : Ui.Berry;
            reset.Visibility = Value == null ? Visibility.Hidden : Visibility.Visible;
        }
    }

    /// The finished product as a turning 3D model, built from the same crops and sizes the game uses.
    internal partial class Preview : Grid
    {
        private readonly ModelVisual3D model = new ModelVisual3D();
        private readonly AxisAngleRotation3D turn = new AxisAngleRotation3D(new Vector3D(0, 1, 0), -24), tilt = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 9);
        private readonly TextBlock empty;
        private Point? grab;
        private double grabTurn;
        public Action Turned;
        public double Seen => turn.Angle;      // how far the item is turned right now
        public bool Packed;      // keychains: shown in their pack
        public Entry Entry;      // the chosen prize or card
        public string Side;      // series: which of its things is shown

        public Preview()
        {
            Background = Brushes.Transparent;
            var view = new Viewport3D { Camera = new PerspectiveCamera(new Point3D(0, 0, 4.3), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 30), ClipToBounds = true };
            view.Children.Add(new ModelVisual3D { Content = Lights() });
            var tr = new Transform3DGroup();
            tr.Children.Add(new RotateTransform3D(turn));
            tr.Children.Add(new RotateTransform3D(tilt));
            model.Transform = tr;
            view.Children.Add(model);
            Children.Add(view);
            empty = new TextBlock { Text = "Add a cover to see your item here", Foreground = Ui.Soft, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14) };
            Children.Add(empty);
            MouseLeftButtonDown += (s, e) => { grab = e.GetPosition(this); grabTurn = turn.Angle; turn.BeginAnimation(AxisAngleRotation3D.AngleProperty, null); turn.Angle = grabTurn; CaptureMouse(); };
            MouseMove += (s, e) => { if (grab != null) { turn.Angle = grabTurn + (e.GetPosition(this).X - grab.Value.X) * .8; Turned?.Invoke(); } };
            MouseLeftButtonUp += (s, e) => { grab = null; ReleaseMouseCapture(); };
            LostMouseCapture += (s, e) => grab = null;
        }

        public void TurnTo(double angle, bool animate = true)
        {
            double from = turn.Angle % 360;
            if (from - angle > 180) from -= 360;
            if (angle - from > 180) from += 360;
            turn.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
            turn.Angle = angle;
            if (animate && SystemParameters.ClientAreaAnimation)
                turn.BeginAnimation(AxisAngleRotation3D.AngleProperty, new DoubleAnimation(from, angle, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
        }

        public void Show(Item it)
        {
            Format f = it.Format;
            tilt.Angle = Down(it); Steady(true);
            if (f.IsSet)
            {
                model.Content = Series(it, Entry, Side);
                empty.Text = f.Id == Sets.Cards ? "Add pictures to see your cards here" : "Add pictures to see your prizes here";
                empty.Visibility = model.Content == null ? Visibility.Visible : Visibility.Hidden;
                return;
            }
            bool ready = it.UsesShape ? it.Shape != null : it.Cover != null;
            empty.Text = it.UsesShape ? "Add a 3D model to see it here" : f.Decor != null || f.Id == Charm.Id ? "Add a picture to see it here" : "Add a cover to see your item here";
            empty.Visibility = ready ? Visibility.Hidden : Visibility.Visible;
            model.Content = f.Id == Charm.Id ? (ready ? Keychain(it, Packed) : null) : Build(it, out _);
        }

        /// Some graphics cards draw 3D in this kind of window with holes: sides are missing or in stripes. Windows can draw it without them, always the same.
        internal void Steady(bool on)
        {
            if (PresentationSource.FromVisual(this) is System.Windows.Interop.HwndSource s && s.CompositionTarget != null) s.CompositionTarget.RenderMode = on ? System.Windows.Interop.RenderMode.SoftwareOnly : System.Windows.Interop.RenderMode.Default;
        }

        /// The shop's picture of a 3D model.
        public static Pic Portrait(Item it)
        {
            bool figure = it.Format.Decor == null;
            int w = figure ? 900 : 800, h = figure ? 1500 : 800;
            Model3DGroup g = Build(it, out double width);
            var turned = new Transform3DGroup();
            turned.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -20)));
            turned.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 7)));
            double seen = Math.Max(1.72 * 1.16 * w / h, width * 1.16), away = seen / 2 / Math.Tan(Math.PI / 12) + width / 2;
            var view = new Viewport3D { Width = w, Height = h, Camera = new PerspectiveCamera(new Point3D(0, 0, away), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 30) };
            view.Children.Add(new ModelVisual3D { Content = Lights() });
            view.Children.Add(new ModelVisual3D { Content = g, Transform = turned });
            var back = new Border { Width = w, Height = h, Background = figure ? Ui.Panel : null, Child = view };
            back.Measure(new Size(w, h)); back.Arrange(new Rect(0, 0, w, h)); back.UpdateLayout();
            var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            b.Render(back);
            return Pic.Of(b);
        }

        private static Model3DGroup Lights()
        {
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(188, 186, 188)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(92, 90, 88), new Vector3D(-.35, -.5, -1)));
            return lights;
        }
    }
}
