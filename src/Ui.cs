using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SpectraPen
{
    static class Ui
    {
        public static T Res<T>(string k) => (T)Application.Current.FindResource(k);
        public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");

        // 24-unit icons; a leading "*" means the path is filled rather than stroked.
        static readonly Dictionary<string, string> icons = new()
        {
            ["Cursor"] = "M5,3 L5,18.5 9.2,14.8 12,21 14.8,19.7 12,13.7 17.8,13.4 Z",
            ["Pen"] = "M4,20 L5.2,15.4 16.2,4.4 A1.9,1.9 0 0 1 18.9,4.4 L19.6,5.1 A1.9,1.9 0 0 1 19.6,7.8 L8.6,18.8 Z M14,6.6 L17.4,10",
            ["Highlighter"] = "M8.5,12.5 L16,3.8 20.6,7.8 13,16.4 Z M8.5,12.5 L7.2,16.4 9.2,18 13,16.4 M7.6,17 L5.4,19 8,19.2 M3.5,22 L20.5,22",
            ["Eraser"] = "M9,19.5 L3.8,14.3 A1.6,1.6 0 0 1 3.8,12 L12,3.8 A1.6,1.6 0 0 1 14.3,3.8 L20,9.5 A1.6,1.6 0 0 1 20,11.8 L12.3,19.5 Z M8.2,7.8 L16,15.6 M9,19.5 L20.5,19.5",
            ["Line"] = "M5,19 L19,5",
            ["Arrow"] = "M5,19 L19,5 M10,5 L19,5 19,14",
            ["Rect"] = "M4,6 L20,6 20,18 4,18 Z",
            ["Ellipse"] = "M3.5,12 A8.5,6.5 0 1 1 20.5,12 A8.5,6.5 0 1 1 3.5,12",
            ["Text"] = "M5,7.5 L5,5 19,5 19,7.5 M12,5 L12,19.5 M9,19.5 L15,19.5",
            ["Step"] = "M3.5,12 A8.5,8.5 0 1 1 20.5,12 A8.5,8.5 0 1 1 3.5,12 M10,9.6 L12.4,8 12.4,16",
            ["Laser"] = "M4,20 L12.5,11.5 M15.5,3 L15.5,5.5 M21,8.5 L18.5,8.5 M19.6,4.4 L17.8,6.2 M19.6,12.6 L17.8,10.8 M11.4,4.4 L13.2,6.2 M15.5,8.5 L15.5,8.51",
            ["Move"] = "M12,3 L12,21 M3,12 L21,12 M9.4,5.6 L12,3 14.6,5.6 M9.4,18.4 L12,21 14.6,18.4 M5.6,9.4 L3,12 5.6,14.6 M18.4,9.4 L21,12 18.4,14.6",
            ["fade"] = "M3,16 C6,8 8,8 10,13 S14,17 15.5,11 M17.6,8.6 L17.61,8.6 M19.6,6.2 L19.61,6.2 M21.4,3.8 L21.41,3.8",
            ["halo"] = "M9,8.5 L9,18.5 11.7,16.1 13.4,20 15.2,19.2 13.5,15.4 17,15.2 Z M5,14 A7.6,7.6 0 1 1 19.6,11",
            ["spot"] = "M3,8 L3,4 7,4 M17,4 L21,4 21,8 M21,16 L21,20 17,20 M7,20 L3,20 3,16 M7.5,12 A4.5,4.5 0 1 1 16.5,12 A4.5,4.5 0 1 1 7.5,12",
            ["white"] = "M3,4.5 L21,4.5 M4.5,4.5 L4.5,15.5 19.5,15.5 19.5,4.5 M12,15.5 L8.5,20.5 M12,15.5 L15.5,20.5",
            ["black"] = "*M3,3.6 L21,3.6 21,5.4 20.3,5.4 20.3,16.4 13.6,16.4 16.4,20.2 15,21.2 12,17 9,21.2 7.6,20.2 10.4,16.4 3.7,16.4 3.7,5.4 3,5.4 Z",
            ["shot"] = "M4,7.5 L7.6,7.5 9.2,5 14.8,5 16.4,7.5 20,7.5 20,19 4,19 Z M8.7,13 A3.3,3.3 0 1 1 15.3,13 A3.3,3.3 0 1 1 8.7,13",
            ["undo"] = "M8,5 L4,9 8,13 M4,9 L14,9 A5,5 0 0 1 14,19 L9,19",
            ["redo"] = "M16,5 L20,9 16,13 M20,9 L10,9 A5,5 0 0 0 10,19 L15,19",
            ["clear"] = "M4.5,6.5 L19.5,6.5 M9,6.5 L9,4 15,4 15,6.5 M6.5,6.5 L7.4,20 16.6,20 17.5,6.5 M10.3,10 L10.3,16.5 M13.7,10 L13.7,16.5",
            ["settings"] = "M4,7 L13,7 M18,7 L20,7 M4,17 L6,17 M11,17 L20,17 M13,7 A2.5,2.5 0 1 1 18,7 A2.5,2.5 0 1 1 13,7 M6,17 A2.5,2.5 0 1 1 11,17 A2.5,2.5 0 1 1 6,17",
            ["ghost"] = "M5,20 L5,11 A7,7 0 0 1 19,11 L19,20 16.6,18 14.3,20 12,18 9.7,20 7.4,18 Z M9.5,10.5 L9.5,11.5 M14.5,10.5 L14.5,11.5",
            ["up"] = "M7,14.5 L12,9.5 17,14.5", ["down"] = "M7,9.5 L12,14.5 17,9.5", ["left"] = "M14.5,7 L9.5,12 14.5,17", ["right"] = "M9.5,7 L14.5,12 9.5,17",
            ["pick"] = "M4,20 L4.6,16.8 12.4,9 15,11.6 7.2,19.4 Z M11,7.6 L16.4,13 M13.4,8 L16.2,5.2 A1.9,1.9 0 0 1 18.8,7.8 L16,10.6",
            ["close"] = "M6,6 L18,18 M18,6 L6,18",
        };
        public static Path Icon(string id, double size = 20, Brush b = null)
        {
            var d = icons[id]; bool fill = d[0] == '*'; if (fill) d = d[1..];
            var p = new Path { Data = Geometry.Parse("M0,0 M24,24 " + d), Width = size, Height = size, Stretch = Stretch.None, IsHitTestVisible = false };
            p.Data = new GeometryGroup { Children = { Geometry.Parse(d) }, Transform = new ScaleTransform(size / 24, size / 24) };
            b ??= Res<Brush>("Fg"); if (fill) p.Fill = b; else { p.Stroke = b; p.StrokeThickness = 1.6; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; }
            return p;
        }
        public static void Paint(Path p, Brush b) { if (p.Fill != null) p.Fill = b; else p.Stroke = b; }

        public static TextBlock Label(string t, double size = 12.5, bool dim = false, bool bold = false) => new() { Text = t, FontSize = size, Foreground = Res<Brush>(dim ? "Dim" : "Fg"), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        public static Button Btn(string t, Action a) { var b = new Button { Content = t, Style = Res<Style>("Btn") }; b.Click += (_, _) => a(); return b; }
        public static CheckBox Switch(bool v, Action<bool> set, string text = null) { var c = new CheckBox { IsChecked = v, Style = Res<Style>("Switch"), Content = text }; c.Click += (_, _) => set(c.IsChecked == true); return c; }
        static int group;
        public static FrameworkElement Segments(string cur, Action<string> set, params (string id, string label)[] opts)
        {
            var g = new UniformGrid { Rows = 1 }; string name = "g" + group++;
            foreach (var (id, label) in opts) { var r = new RadioButton { Content = label, GroupName = name, IsChecked = id == cur, Style = Res<Style>("Seg") }; r.Checked += (_, _) => set(id); g.Children.Add(r); }
            return new Border { Child = g, Background = Col.Brush("#121317"), CornerRadius = new CornerRadius(7), Padding = new Thickness(2) };
        }
        public static Slider Slider(double mn, double mx, double v, Action<double> set) { var s = new Slider { Minimum = mn, Maximum = mx, Value = v, SmallChange = (mx - mn) / 50, LargeChange = (mx - mn) / 10 }; s.ValueChanged += (_, e) => set(e.NewValue); return s; }
        // Squared scale: fine control over thin strokes, quick travel to thick ones.
        public static double ToSize(Tool t, double u) { var (a, b) = Settings.Range(t); return Math.Round(a + (b - a) * u * u); }
        public static double FromSize(Tool t, double s) { var (a, b) = Settings.Range(t); return Math.Sqrt(Math.Clamp((s - a) / (b - a), 0, 1)); }
        public static Border Card(UIElement c) => new() { Child = c, Background = Res<Brush>("Bg"), BorderBrush = Res<Brush>("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), SnapsToDevicePixels = true };
    }

    // Drag anywhere: hue runs across, light to dark runs down.
    class SpectrumPad : Border
    {
        public event Action<Color> Picked; public event Action Done;
        public SpectrumPad()
        {
            CornerRadius = new CornerRadius(6); Cursor = System.Windows.Input.Cursors.Cross; BorderThickness = new Thickness(0); ClipToBounds = true; Focusable = false;
            var hue = new LinearGradientBrush { EndPoint = new Point(1, 0) }; for (int i = 0; i <= 12; i++) hue.GradientStops.Add(new GradientStop(Col.FromHsv(i * 30 % 360, 1, 1), i / 12.0)); Background = hue;
            var lum = new LinearGradientBrush { EndPoint = new Point(0, 1) }; void S(byte a, byte v, double o) => lum.GradientStops.Add(new GradientStop(Color.FromArgb(a, v, v, v), o));
            S(255, 255, 0); S(0, 255, .5); S(0, 0, .5); S(255, 0, 1);
            Child = new Border { CornerRadius = new CornerRadius(6), Background = lum, IsHitTestVisible = false };
            MouseLeftButtonDown += (_, e) => { CaptureMouse(); Hit(e.GetPosition(this)); e.Handled = true; };
            MouseMove += (_, e) => { if (IsMouseCaptured) Hit(e.GetPosition(this)); };
            MouseLeftButtonUp += (_, _) => { if (IsMouseCaptured) { ReleaseMouseCapture(); Done?.Invoke(); } };
        }
        void Hit(Point p)
        {
            double x = Math.Clamp(p.X / ActualWidth, 0, .9999), y = Math.Clamp(p.Y / ActualHeight, 0, 1);
            Picked?.Invoke(y < .5 ? Col.FromHsv(x * 360, y * 2, 1) : Col.FromHsv(x * 360, 1, 2 - y * 2));
        }
    }

    // A gradient surface with a draggable marker, reporting position as 0..1 on each axis.
    class GradientPad : Grid
    {
        readonly Border marker = new() { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), BorderBrush = Brushes.White, BorderThickness = new Thickness(2.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        readonly bool flat; double u, v; public event Action<double, double> Moved; public event Action Done;
        public readonly List<Rectangle> Layers = new();
        public GradientPad(double h, bool flat, params Brush[] fills)
        {
            Height = h; this.flat = flat; Background = Brushes.Transparent;
            foreach (var f in fills) { var r = new Rectangle { Fill = f, RadiusX = 6, RadiusY = 6 }; Layers.Add(r); Children.Add(r); }
            marker.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = .8 }; Children.Add(marker);
            SizeChanged += (_, _) => Lay();
            MouseLeftButtonDown += (_, e) => { CaptureMouse(); Hit(e.GetPosition(this)); };
            MouseMove += (_, e) => { if (IsMouseCaptured) Hit(e.GetPosition(this)); };
            MouseLeftButtonUp += (_, _) => { if (IsMouseCaptured) { ReleaseMouseCapture(); Done?.Invoke(); } };
        }
        void Hit(Point p) { Set(Math.Clamp(p.X / ActualWidth, 0, 1), flat ? .5 : Math.Clamp(p.Y / ActualHeight, 0, 1)); Moved?.Invoke(u, v); }
        public void Set(double x, double y) { u = x; v = y; Lay(); }
        public void Tint(Color c) => marker.Background = Col.Brush(c);
        void Lay() => marker.Margin = new Thickness(Math.Clamp(u * ActualWidth - 8, -3, Math.Max(-3, ActualWidth - 13)), flat ? (ActualHeight - 16) / 2 : Math.Clamp(v * ActualHeight - 8, -3, Math.Max(-3, ActualHeight - 13)), -8, -8);
    }

    class ColorPicker : StackPanel
    {
        double h, s, v; bool busy; Color cur;
        readonly GradientPad sv, hue; readonly TextBox hex, r, g, b; readonly Border chip;
        public event Action<Color> Changed; public event Action<Color> Committed;
        public ColorPicker(Color c, double height = 170)
        {
            var white = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0); var black = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90);
            sv = new GradientPad(height, false, Brushes.Red, white, black);
            var rainbow = new LinearGradientBrush { EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(Col.FromHsv(i * 60 % 360, 1, 1), i / 6.0));
            hue = new GradientPad(14, true, rainbow) { Margin = new Thickness(0, 12, 0, 12) };
            sv.Moved += (x, y) => { s = x; v = 1 - y; Push(); }; hue.Moved += (x, _) => { h = Math.Min(x * 360, 359.99); Push(); };
            sv.Done += () => Committed?.Invoke(cur); hue.Done += () => Committed?.Invoke(cur);
            Children.Add(sv); Children.Add(hue);
            TextBox F(string tip) { var t = new TextBox { Style = Ui.Res<Style>("Field"), Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(4, 5, 0, 5), ToolTip = tip }; t.GotKeyboardFocus += (_, _) => t.SelectAll(); return t; }
            hex = F("Hex color"); r = F("Red, 0–255"); g = F("Green, 0–255"); b = F("Blue, 0–255");
            chip = new Border { Width = 30, CornerRadius = new CornerRadius(6), BorderBrush = Col.Brush("#40FFFFFF"), BorderThickness = new Thickness(1) };
            var row = new Grid(); foreach (var w in new[] { GridLength.Auto, new GridLength(1.8, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star) }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            int k = 0; foreach (var e in new UIElement[] { chip, hex, r, g, b }) { Grid.SetColumn(e, k++); row.Children.Add(e); }
            Children.Add(row);
            hex.TextChanged += (_, _) => { if (busy) return; var t = hex.Text.Trim().TrimStart('#'); if (t.Length is 3 or 6 && t.All(Uri.IsHexDigit)) Typed(Col.Parse("#" + t), hex); };
            foreach (var t in new[] { r, g, b }) t.TextChanged += (_, _) => { if (!busy && byte.TryParse(r.Text, out var R) && byte.TryParse(g.Text, out var G) && byte.TryParse(b.Text, out var B)) Typed(Color.FromRgb(R, G, B), t); };
            foreach (var t in new[] { hex, r, g, b }) t.LostKeyboardFocus += (_, _) => { Sync(null); Committed?.Invoke(cur); };
            Set(c);
        }
        void Typed(Color c, TextBox from) { Take(c); Sync(from); Changed?.Invoke(cur); }
        void Take(Color c) { cur = Color.FromRgb(c.R, c.G, c.B); var x = Col.ToHsv(cur); if (x.s > 0 && x.v > 0) h = x.h; if (x.v > 0) s = x.s; v = x.v; }
        public void Set(Color c) { if (Color.FromRgb(c.R, c.G, c.B) == cur && hex.Text != "") return; Take(c); Sync(null); }
        void Push() { cur = Col.FromHsv(h, s, v); Sync(null); Changed?.Invoke(cur); }
        void Sync(TextBox skip)
        {
            busy = true; sv.Layers[0].Fill = Col.Brush(Col.FromHsv(h, 1, 1)); sv.Set(s, 1 - v); sv.Tint(cur); hue.Set(h / 360, .5); hue.Tint(Col.FromHsv(h, 1, 1)); chip.Background = Col.Brush(cur);
            if (skip != hex) hex.Text = Col.Hex(cur); if (skip == null || skip == hex) { r.Text = cur.R.ToString(); g.Text = cur.G.ToString(); b.Text = cur.B.ToString(); }
            busy = false;
        }
    }
}
