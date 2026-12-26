using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SpectraPen
{
    class Halo : Window
    {
        readonly Ellipse glow = new(); readonly Canvas rings = new(); readonly Grid g = new(); bool l, r; Point last = new(double.NaN, 0);
        public Halo()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Focusable = false; Title = "Spectra Pen halo"; IsHitTestVisible = false; WindowStartupLocation = WindowStartupLocation.Manual;
            glow.HorizontalAlignment = HorizontalAlignment.Center; glow.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(glow); g.Children.Add(rings); Content = g;
            SourceInitialized += (_, _) => { Native.NoActivate(this); Native.Ex(this, Native.WS_EX_TRANSPARENT, true); };
        }
        public void Restyle()
        {
            var s = Core.S; Width = Height = s.HaloSize + 80; glow.Width = glow.Height = s.HaloSize; var c = Col.Parse(s.HaloColor);
            glow.Fill = s.HaloRing ? null : Col.Brush(Col.Alpha(c, s.HaloOpacity)); glow.Stroke = Col.Brush(Col.Alpha(c, s.HaloRing ? Math.Min(1, s.HaloOpacity + .35) : Math.Min(1, s.HaloOpacity + .15))); glow.StrokeThickness = s.HaloRing ? 5 : 1.5; last = new(double.NaN, 0);
        }
        public void Follow()
        {
            var p = Native.Cursor; if (p != last) { last = p; var b = Native.Bounds(this); Native.Move(this, (int)(p.X - b.Width / 2), (int)(p.Y - b.Height / 2)); }
            bool a = Native.Down(1), z = Native.Down(2); if (Core.S.HaloClicks) { if (a && !l) Ring(Core.S.ClickColor); if (z && !r) Ring(Core.S.RightClickColor); } l = a; r = z;
        }
        void Ring(string color)
        {
            double m = Core.S.HaloSize + 60; var e = new Ellipse { Width = m, Height = m, Stroke = Col.Brush(color), StrokeThickness = 5, RenderTransformOrigin = new Point(.5, .5) }; Canvas.SetLeft(e, 10); Canvas.SetTop(e, 10); var t = new ScaleTransform(.2, .2); e.RenderTransform = t; rings.Children.Add(e);
            var d = new Duration(TimeSpan.FromMilliseconds(420)); var grow = new DoubleAnimation(.2, 1, d) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }; var fade = new DoubleAnimation(1, 0, d); fade.Completed += (_, _) => rings.Children.Remove(e);
            t.BeginAnimation(ScaleTransform.ScaleXProperty, grow); t.BeginAnimation(ScaleTransform.ScaleYProperty, grow); e.BeginAnimation(OpacityProperty, fade);
        }
    }

    class Toast : Window
    {
        static Toast one; readonly TextBlock t = Ui.Label("", 14, false, true); readonly DispatcherTimer timer = new();
        Toast()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; Focusable = false; FontFamily = Ui.Font; IsHitTestVisible = false; Title = "Spectra Pen message"; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -20000;
            var c = Ui.Card(t); c.Padding = new Thickness(16, 9, 16, 9); Content = c; timer.Tick += (_, _) => { timer.Stop(); Hide(); }; SourceInitialized += (_, _) => { Native.NoActivate(this); Native.Ex(this, Native.WS_EX_TRANSPARENT, true); };
        }
        public static void Pop(string text, double secs)
        {
            if (Core.Capturing) return; one ??= new Toast(); one.t.Text = text; one.Show(); one.UpdateLayout(); var a = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea; var b = Native.Bounds(one);
            Native.Move(one, (int)(a.X + (a.Width - b.Width) / 2), (int)(a.Bottom - b.Height - 60)); Native.Top(one); one.timer.Stop(); one.timer.Interval = TimeSpan.FromSeconds(secs); one.timer.Start();
        }
        public static void Gone() => one?.Hide();
    }

    static class Capture
    {
        class Session { public BitmapSource Shot; public Rect Virt; public bool Pick, Dragging, Done; public Point A, B, Mouse; public List<Freeze> Wins = new(); public Rect Sel => new(A, B); }
        static Session s; static IntPtr before; static bool haloWas, panelWas, barWas;

        static async void Begin(bool pick, Action<BitmapSource> direct = null)
        {
            if (Core.Capturing) return; foreach (var o in Core.Overlays) o.EndAll();
            Core.Capturing = true; before = Native.GetForegroundWindow(); Toast.Gone();
            panelWas = Core.Panel != null; barWas = Core.Bar.IsVisible; haloWas = Core.HaloWin?.IsVisible == true;
            Core.Panel?.Hide(); if (barWas) Core.Bar.Hide(); if (haloWas) Core.HaloWin.Hide();
            try
            {
                await System.Threading.Tasks.Task.Delay(140);
                var v = Forms.SystemInformation.VirtualScreen; var shot = Grab(v);
                if (direct != null) { Restore(); direct(shot); return; }
                s = new Session { Shot = shot, Virt = new Rect(v.X, v.Y, v.Width, v.Height), Pick = pick, Mouse = Native.Cursor };
                foreach (var m in Forms.Screen.AllScreens) s.Wins.Add(new Freeze(s, m.Bounds));
                foreach (var w in s.Wins) w.Show(); (s.Wins.FirstOrDefault(w => w.Area.Contains(s.Mouse)) ?? s.Wins[0]).Activate();
            }
            catch (Exception ex) { Finish(); Core.Toast("Couldn't capture the screen: " + ex.Message, 4); }
        }
        static void Restore() { Core.Capturing = false; if (barWas) Core.Bar.Show(); if (haloWas) Core.HaloWin?.Show(); Core.Modes(); Core.Raise(); Core.Tick(); }
        static void Finish()
        {
            var w = s?.Wins; s = null; if (w != null) foreach (var x in w) x.Close(); Restore();
            if (panelWas && Core.Panel != null) { Core.Panel.Show(); Core.Panel.Activate(); Core.Raise(); } else if (before != IntPtr.Zero) Native.SetForegroundWindow(before);
        }
        public static BitmapSource Grab(System.Drawing.Rectangle v)
        {
            using var b = new System.Drawing.Bitmap(v.Width, v.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(v.X, v.Y, 0, 0, v.Size);
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, v.Width, v.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat);
            try { var r = BitmapSource.Create(v.Width, v.Height, 96, 96, PixelFormats.Bgr32, null, d.Scan0, d.Stride * v.Height, d.Stride); r.Freeze(); return r; } finally { b.UnlockBits(d); }
        }
        static BitmapSource Crop(BitmapSource b, Rect virt, Rect r)
        {
            r.Intersect(virt); var i = new Int32Rect((int)(r.X - virt.X), (int)(r.Y - virt.Y), Math.Max(1, (int)r.Width), Math.Max(1, (int)r.Height)); var c = new CroppedBitmap(b, i); c.Freeze(); return c;
        }
        public static void Region() => Begin(false);
        public static void PickColor() => Begin(true);
        public static void Full() { var a = Core.Here.Area; Begin(false, b => { var v = Forms.SystemInformation.VirtualScreen; var c = Crop(b, new Rect(v.X, v.Y, v.Width, v.Height), a); if (Core.S.AfterShot == "copy") Copy(c); else Save(c); }); }

        public static void WritePng(BitmapSource b, string path) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(path); e.Save(f); }
        static async void Copy(BitmapSource b) { for (int i = 0; i < 6; i++) try { Clipboard.SetImage(b); Core.Toast("Screenshot copied"); return; } catch { await System.Threading.Tasks.Task.Delay(80); } Core.Toast("Another app is holding the clipboard. Try again.", 3); }
        static void Save(BitmapSource b)
        {
            try { Directory.CreateDirectory(Core.S.ShotFolder); var p = System.IO.Path.Combine(Core.S.ShotFolder, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff") + ".png"); WritePng(b, p); Core.Toast("Saved to " + Core.S.ShotFolder, 2.2); } catch (Exception ex) { Core.Toast("Couldn't save: " + ex.Message, 4); }
        }
        static void SaveAs(BitmapSource b)
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg", FileName = "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") };
            if ((Core.Bar.IsVisible ? d.ShowDialog(Core.Bar) : d.ShowDialog()) != true) return;
            try { if (d.FilterIndex == 2) { var e = new JpegBitmapEncoder { QualityLevel = 94 }; e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(d.FileName); e.Save(f); } else WritePng(b, d.FileName); Core.Toast("Screenshot saved"); } catch (Exception ex) { Core.Toast("Couldn't save: " + ex.Message, 4); }
        }

        class Freeze : Window
        {
            public readonly Rect Area; readonly Session s; readonly Shade shade; readonly Grid g = new(); readonly StackPanel bar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(6) }; readonly Border card; public double Scale = 1;
            public Freeze(Session s, System.Drawing.Rectangle r)
            {
                this.s = s; Area = new Rect(r.X, r.Y, r.Width, r.Height); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; Cursor = Cursors.Cross; Title = "Spectra Pen capture"; WindowStartupLocation = WindowStartupLocation.Manual; Left = r.X; Top = r.Y; Width = Height = 200; FontFamily = Ui.Font;
                var img = new Image { Source = Crop(s.Shot, s.Virt, Area), Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor); shade = new Shade(this, s); g.Children.Add(img); g.Children.Add(shade);
                void B(string t, Action<BitmapSource> a) { var b = Ui.Btn(t, () => Take(a)); b.Margin = new Thickness(2); b.Cursor = Cursors.Arrow; bar.Children.Add(b); }
                B("Copy", Copy); B("Save", Save); B("Save as…", SaveAs); var x = Ui.Btn("Cancel", Finish); x.Margin = new Thickness(2); bar.Children.Add(x);
                card = Ui.Card(bar); card.HorizontalAlignment = HorizontalAlignment.Left; card.VerticalAlignment = VerticalAlignment.Top; card.Visibility = Visibility.Collapsed; card.Cursor = Cursors.Arrow; card.MouseLeftButtonDown += (_, e) => e.Handled = true; g.Children.Add(card); Content = g;
                SourceInitialized += (_, _) => { Native.Ex(this, Native.WS_EX_TOOLWINDOW, true); Fit(); };
                MouseLeftButtonDown += (_, e) => { var p = At(e); if (s.Pick) { var c = Pixel(p); Finish(); Core.SetColor(c); Core.Remember(Col.Hex(c)); Core.Toast(Col.Hex(c)); return; } foreach (var w in s.Wins) w.card.Visibility = Visibility.Collapsed; s.A = s.B = p; s.Dragging = true; s.Done = false; CaptureMouse(); Redraw(); };
                MouseMove += (_, e) => { s.Mouse = At(e); if (s.Dragging) s.B = s.Mouse; if (s.Dragging || s.Pick) Redraw(); };
                MouseLeftButtonUp += (_, e) =>
                {
                    if (!s.Dragging) return; s.Dragging = false; ReleaseMouseCapture(); s.B = At(e); if (s.Sel.Width < 4 || s.Sel.Height < 4) { s.A = s.B = default; Redraw(); return; }
                    s.Done = true; Redraw(); if (Core.S.AfterShot == "copy") Take(Copy); else if (Core.S.AfterShot == "save") Take(Save); else (s.Wins.FirstOrDefault(w => w.Area.Contains(s.B)) ?? this).ShowBar();
                };
                MouseRightButtonDown += (_, _) => Finish();
                PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Finish(); e.Handled = true; } else if (s.Done && (e.Key == Key.Enter || e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)) { Take(Copy); e.Handled = true; } else if (s.Done && e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { Take(Save); e.Handled = true; } };
            }
            void Take(Action<BitmapSource> a) { var c = Crop(s.Shot, s.Virt, s.Sel); Finish(); a(c); }
            void ShowBar()
            {
                card.Visibility = Visibility.Visible; card.UpdateLayout(); card.Measure(new Size(2000, 2000)); var z = card.DesiredSize; var r = shade.Local(s.Sel); double w = Area.Width / Scale, h = Area.Height / Scale;
                double x = Math.Clamp(r.Right - z.Width, 8, w - z.Width - 8), y = r.Bottom + 8 + z.Height < h ? r.Bottom + 8 : r.Y - z.Height - 8 > 0 ? r.Y - z.Height - 8 : h - z.Height - 12; card.Margin = new Thickness(x, y, 0, 0); Activate();
            }
            void Redraw() { foreach (var w in s.Wins) w.shade.InvalidateVisual(); }
            void Fit() { Native.Place(this, (int)Area.X, (int)Area.Y, (int)Area.Width, (int)Area.Height); Scale = VisualTreeHelper.GetDpi(this).DpiScaleX; shade.InvalidateVisual(); }
            protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Dispatcher.BeginInvoke(Fit); }
            Point At(MouseEventArgs e) { var p = e.GetPosition(g); return new Point(Math.Round(p.X * Scale + Area.X), Math.Round(p.Y * Scale + Area.Y)); }
            Color Pixel(Point p) { var b = new byte[4]; int x = (int)Math.Clamp(p.X - s.Virt.X, 0, s.Virt.Width - 1), y = (int)Math.Clamp(p.Y - s.Virt.Y, 0, s.Virt.Height - 1); s.Shot.CopyPixels(new Int32Rect(x, y, 1, 1), b, 4, 0); return Color.FromRgb(b[2], b[1], b[0]); }

            class Shade : FrameworkElement
            {
                readonly Freeze f; readonly Session s; public Shade(Freeze f, Session s) { this.f = f; this.s = s; IsHitTestVisible = false; }
                public Rect Local(Rect r) => new((r.X - f.Area.X) / f.Scale, (r.Y - f.Area.Y) / f.Scale, r.Width / f.Scale, r.Height / f.Scale);
                FormattedText T(string t, double z) => new(t, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), z, Brushes.White, f.Scale);
                protected override void OnRender(DrawingContext dc)
                {
                    var all = new Rect(0, 0, ActualWidth, ActualHeight);
                    if (s.Pick)
                    {
                        if (!f.Area.Contains(s.Mouse)) return; var m = Local(new Rect(s.Mouse, new Size(0, 0))).TopLeft; const int n = 15; const double z = 10; var c = f.Pixel(s.Mouse);
                        double x = m.X + 24 + n * z > all.Width ? m.X - 24 - n * z : m.X + 24, y = m.Y + 30 + n * z + 34 > all.Height ? m.Y - 60 - n * z : m.Y + 24;
                        dc.DrawRoundedRectangle(Col.Brush("#1C1E22"), new Pen(Col.Brush("#3D414A"), 1), new Rect(x - 5, y - 5, n * z + 10, n * z + 40), 8, 8);
                        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) dc.DrawRectangle(Col.Brush(f.Pixel(new Point(s.Mouse.X + i - n / 2, s.Mouse.Y + j - n / 2))), null, new Rect(x + i * z, y + j * z, z + .3, z + .3));
                        dc.DrawRectangle(null, new Pen(Col.Brush(Col.Contrast(c)), 2), new Rect(x + n / 2 * z, y + n / 2 * z, z, z)); dc.DrawRoundedRectangle(Col.Brush(c), null, new Rect(x, y + n * z + 7, 22, 22), 4, 4); dc.DrawText(T(Col.Hex(c), 13), new Point(x + 30, y + n * z + 9)); return;
                    }
                    var dim = Col.Brush(Color.FromArgb(120, 0, 0, 0)); var r = Local(s.Sel);
                    if (s.Sel.Width < 1 || s.Sel.Height < 1) { dc.DrawRectangle(dim, null, all); var h = T("Drag to select an area · Esc to cancel", 15); double hx = (all.Width - h.Width) / 2; dc.DrawRoundedRectangle(Col.Brush("#1C1E22"), null, new Rect(hx - 16, 40, h.Width + 32, 40), 10, 10); dc.DrawText(h, new Point(hx, 49)); return; }
                    dc.DrawGeometry(dim, null, Geometry.Combine(new RectangleGeometry(all), new RectangleGeometry(r), GeometryCombineMode.Exclude, null)); dc.DrawRectangle(null, new Pen(Brushes.White, 1.5), r);
                    var t = T($"{s.Sel.Width:0} × {s.Sel.Height:0}", 12); double ty = r.Y > 28 ? r.Y - 26 : r.Y + 6; dc.DrawRoundedRectangle(Col.Brush("#1C1E22"), null, new Rect(r.X, ty, t.Width + 14, 21), 5, 5); dc.DrawText(t, new Point(r.X + 7, ty + 2));
                }
            }
        }
    }

    class SettingsWindow : Window
    {
        readonly StackPanel page = new() { Margin = new Thickness(26, 20, 26, 26) }; readonly ScrollViewer scroll; Action rebind;
        public SettingsWindow()
        {
            Title = "Spectra Pen settings"; Width = 760; Height = 620; MinWidth = 640; MinHeight = 420; Background = Ui.Res<Brush>("Bg"); Foreground = Ui.Res<Brush>("Fg"); FontFamily = Ui.Font; Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; Icon = BitmapFrame.Create(new Uri("pack://application:,,,/app.ico"));
            var nav = new StackPanel { Width = 150, Margin = new Thickness(12, 18, 8, 12) }; scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var d = new DockPanel(); var side = new Border { Child = nav, Background = Col.Brush("#17181C") }; DockPanel.SetDock(side, Dock.Left); d.Children.Add(side); d.Children.Add(scroll); Content = d; bool first = true;
            foreach (var (n, a) in new (string, Action)[] { ("General", General), ("Drawing", Drawing), ("Stylus & mouse", StylusPage), ("Cursor", CursorPage), ("Boards", Boards), ("Screenshots", Shots), ("Hotkeys", Keys) })
            { var r = new RadioButton { Content = n, Style = Ui.Res<Style>("Seg"), HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 3), FontSize = 13.5 }; r.Checked += (_, _) => { rebind?.Invoke(); rebind = null; probe = null; page.Children.Clear(); scroll.ScrollToTop(); Head(n); a(); }; nav.Children.Add(r); if (first) { r.IsChecked = true; first = false; } }
            Closed += (_, _) => rebind?.Invoke();
            // Listens for whatever the stylus sends while the detector is showing.
            SourceInitialized += (_, _) => System.Windows.Interop.HwndSource.FromHwnd(Native.Handle(this)).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool hd) =>
            {
                if (probe != null && m is 0x245 or 0x246 && probe != null) { var p = Native.PointerHistory((uint)(w.ToInt64() & 0xFFFF), out bool pen); if (pen && p.Count > 0) { var q = p[^1]; probe(q.Eraser ? "eraser" : q.Barrel ? "side" : "tip", q.Contact ? $"pressure {q.Pressure * 100:0}%" : "hovering"); } }
                return IntPtr.Zero;
            });
            PreviewMouseDown += (_, e) => { if (e.StylusDevice == null && e.ChangedButton is MouseButton.Right or MouseButton.Middle && e.StylusDevice == null) probe?.Invoke(e.ChangedButton == MouseButton.Right ? "right" : "middle", null); };
            PreviewKeyDown += (_, e) =>
            {
                var k = e.Key == Key.System ? e.SystemKey : e.Key; if (probe == null || k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.Escape or Key.Space) return;
                var mod = Keyboard.Modifiers; probe("key", Hotkeys.Pretty((mod.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (mod.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (mod.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + k));
            };
        }
        Action<string, string> probe;
        void StylusPage()
        {
            var says = Ui.Label("Press a stylus button here, or hold the stylus just above the screen and press it.", 13); says.HorizontalAlignment = HorizontalAlignment.Center; says.TextAlignment = TextAlignment.Center;
            page.Children.Add(new Border { Child = says, Height = 84, Padding = new Thickness(16), CornerRadius = new CornerRadius(8), Background = Col.Brush("#121317"), BorderBrush = Ui.Res<Brush>("Line"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 10) });
            var rows = new Dictionary<string, Grid>();
            void Bind(string key, string label, string note, string cur, Action<string> set)
            {
                var c = new ComboBox { Width = 190, MaxDropDownHeight = 280 }; var ids = new List<string> { "none" }; c.Items.Add("Nothing"); if (key == "eraser") { ids.Add("tip"); c.Items.Add("Selected tool"); }
                foreach (var a in Actions.All.Where(a => a.Group != "Quick colors" && a.Id is not ("toggle" or "quit"))) { ids.Add(a.Id); c.Items.Add(a.Label); }
                c.SelectedIndex = Math.Max(0, ids.IndexOf(cur)); c.SelectionChanged += (_, _) => { set(ids[c.SelectedIndex]); Core.SaveSoon(); }; Row(label, note, c); var g = (Grid)page.Children[^1]; g.Margin = new Thickness(-10, 2, -10, 2); ((FrameworkElement)g.Children[0]).Margin = new Thickness(10, 5, 18, 5); c.Margin = new Thickness(0, 0, 10, 0); rows[key] = g;
            }
            Bind("side", "Stylus side button", "Sent when the driver sets a button to right click.", S.StylusButton, v => S.StylusButton = v);
            Bind("eraser", "Stylus eraser", "Keep \"Selected tool\" if this row lights up when you use the drawing tip.", S.EraserSignal, v => S.EraserSignal = v);
            Bind("middle", "Middle click", "From a mouse, or a button the driver sets to middle click.", S.MiddleClick, v => S.MiddleClick = v);
            Bind("right", "Right click", "From a mouse. A quick way out of drawing, even in ghost mode.", S.RightClick, v => S.RightClick = v);
            Choice("When a button chooses a tool", "The eraser always works only while it's in use.", S.ButtonsHold ? "h" : "t", v => S.ButtonsHold = v == "h", null, ("t", "Press to switch"), ("h", "Hold to use"));
            page.Children.Add(new Border { Height = 8 }); page.Children.Add(Ui.Label("These work while a drawing tool is on. To switch from the normal cursor too, set the stylus button to a keyboard shortcut in your tablet's driver and match it on the Hotkeys page.", 12, true));
            probe = (what, extra) =>
            {
                foreach (var (k, g) in rows) g.Background = k == what ? Col.Brush("#33507A") : null;
                says.Text = what switch { "side" => "Side button", "eraser" => "Eraser", "middle" => "Middle click", "right" => "Right click", "key" => $"That sends the keyboard shortcut {extra}. Assign it on the Hotkeys page.", _ => "Stylus tip" } + (extra != null && what != "key" ? " · " + extra : "") + (rows.ContainsKey(what) ? "\nThe highlighted row below sets what it does." : "");
            };
        }
        static Settings S => Core.S;
        void Head(string t) { var l = Ui.Label(t, 21, false, true); l.Margin = new Thickness(0, 0, 0, 12); page.Children.Add(l); }
        void Row(string label, string note, FrameworkElement e)
        {
            var g = new Grid { MinHeight = 46, Margin = new Thickness(0, 2, 0, 2) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 18, 5), Children = { Ui.Label(label, 13.5) } }; if (note != null) t.Children.Add(Ui.Label(note, 12, true)); e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, 1); g.Children.Add(t); g.Children.Add(e); page.Children.Add(g);
        }
        void Flag(string l, string n, bool v, Action<bool> set, Action after = null) => Row(l, n, Ui.Switch(v, x => { set(x); Core.SaveSoon(); after?.Invoke(); Core.Refresh(); }));
        void Num(string l, string n, double mn, double mx, double v, double step, string unit, Action<double> set, Action after = null)
        {
            string F(double x) => (unit == "%" ? Math.Round(x * 100).ToString() : x.ToString("0.##")) + (unit == "%" ? "%" : " " + unit); var t = Ui.Label(F(v), 12.5); t.Width = 58; t.TextAlignment = TextAlignment.Right; var s = Ui.Slider(mn, mx, v, x => { x = Math.Round(x / step) * step; t.Text = F(x); set(x); Core.SaveSoon(); after?.Invoke(); }); s.Width = 170; Row(l, n, new StackPanel { Orientation = Orientation.Horizontal, Children = { s, t } });
        }
        void Choice(string l, string n, string v, Action<string> set, Action after, params (string, string)[] o) => Row(l, n, Ui.Segments(v, x => { set(x); Core.SaveSoon(); after?.Invoke(); }, o));
        void Tint(string l, string v, Action<string> set, Action after)
        {
            var b = new Button { Style = Ui.Res<Style>("Swatch"), Width = 46, Height = 26, Background = Col.Brush(v), ToolTip = "Change color" }; Row(l, null, b); int at = page.Children.Count; Border open = null;
            b.Click += (_, _) => { if (open != null) { page.Children.Remove(open); open = null; return; } var p = new ColorPicker(((SolidColorBrush)b.Background).Color, 130) { Width = 280, HorizontalAlignment = HorizontalAlignment.Right }; p.Changed += c => { b.Background = Col.Brush(c); set(Col.Hex(c)); Core.SaveSoon(); after(); }; open = new Border { Child = p, Margin = new Thickness(0, 4, 0, 14) }; page.Children.Insert(page.Children.IndexOf((UIElement)b.Parent) + 1, open); };
        }

        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        void General()
        {
            Action bar = () => Core.Bar.Reload();
            Choice("Toolbar layout", null, S.Horizontal ? "h" : "v", v => S.Horizontal = v == "h", bar, ("v", "Vertical"), ("h", "Horizontal"));
            Num("Toolbar size", null, .7, 1.8, S.BarScale, .05, "%", v => S.BarScale = v, bar);
            Flag("Hide toolbar from screen sharing", "Viewers on Zoom, Teams and recordings see your ink but not the toolbar.", S.HideFromCapture, v => S.HideFromCapture = v, () => Core.Bar.Affinity());
            Flag("Show messages", "Small confirmations when you switch tools by hotkey.", S.ShowToasts, v => S.ShowToasts = v);
            bool boot = false; try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run); boot = k?.GetValue("SpectraPen") != null; } catch { }
            Flag("Start with Windows", null, boot, v => { try { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Run); if (v) k.SetValue("SpectraPen", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("SpectraPen", false); } catch (Exception ex) { Core.Toast("Couldn't change startup: " + ex.Message, 4); } });
            Row("Drawings", "Save every mark to a file and carry on later, or export a transparent image.", new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Btn("Open…", Core.OpenDrawing), new Border { Width = 8 }, Ui.Btn("Save…", Core.SaveDrawing) } });
            Row("Quick colors", "Right-click any swatch on the toolbar to store the current color.", Ui.Btn("Reset to defaults", () => { S.Quick = Settings.DefaultQuick.ToList(); Core.SaveSoon(); Core.Bar.Reload(); }));
        }
        void Drawing()
        {
            Flag("Pen pressure", "Press harder for thicker lines with a stylus or graphics tablet.", S.Pressure, v => S.Pressure = v);
            Row("Drawing with three or more fingers", "Windows 11 keeps three- and four-finger touches for its own gestures. Turn those off in Windows to draw with more fingers.", Ui.Btn("Touch settings", () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:devices-touch") { UseShellExecute = true }); } catch { } }));
            Flag("Remember a color for each tool", "Otherwise all tools share the current color.", S.ColorPerTool, v => S.ColorPerTool = v);
            Flag("Scroll wheel changes stroke size", "Works while a drawing tool is active.", S.WheelSize, v => S.WheelSize = v);
            Num("Fading ink stays for", null, .5, 15, S.FadeDelay, .5, "s", v => S.FadeDelay = v); Num("Fade-out takes", null, .1, 4, S.FadeTime, .1, "s", v => S.FadeTime = v); Num("Laser trail length", null, .2, 4, S.LaserTime, .1, "s", v => S.LaserTime = v);
        }
        void CursorPage()
        {
            Flag("Highlighted cursor", null, S.Halo, v => { if (v != S.Halo) Core.ToggleHalo(); }); Action re = () => Core.HaloWin?.Restyle();
            Tint("Halo color", S.HaloColor, v => S.HaloColor = v, re); Choice("Halo shape", null, S.HaloRing ? "r" : "d", v => S.HaloRing = v == "r", re, ("d", "Filled"), ("r", "Ring"));
            Num("Halo size", null, 30, 300, S.HaloSize, 5, "px", v => S.HaloSize = v, re); Num("Halo strength", null, .1, 1, S.HaloOpacity, .05, "%", v => S.HaloOpacity = v, re);
            Flag("Show clicks", "A ring pulses out on every click.", S.HaloClicks, v => S.HaloClicks = v); Tint("Left-click color", S.ClickColor, v => S.ClickColor = v, re); Tint("Right-click color", S.RightClickColor, v => S.RightClickColor = v, re);
            Num("Spotlight size", null, 100, 1000, S.SpotSize, 10, "px", v => S.SpotSize = v); Num("Spotlight darkness", null, .2, .95, S.SpotDim, .05, "%", v => S.SpotDim = v);
        }
        void Boards()
        {
            Action re = Core.Modes; Tint("Whiteboard color", S.WhiteColor, v => S.WhiteColor = v, re); Tint("Blackboard color", S.BlackColor, v => S.BlackColor = v, re);
            Choice("Pattern", null, S.Pattern, v => S.Pattern = v, re, ("none", "Plain"), ("dots", "Dots"), ("lines", "Lines"), ("grid", "Grid")); Flag("Cover every monitor", "Otherwise the board opens on the monitor your cursor is on.", S.BoardAllMonitors, v => S.BoardAllMonitors = v);
        }
        void Shots()
        {
            Choice("After selecting an area", null, S.AfterShot, v => S.AfterShot = v, null, ("ask", "Ask me"), ("copy", "Copy"), ("save", "Save"));
            var l = Ui.Btn("Change…", null); l = Ui.Btn("Change…", () => { using var d = new Forms.FolderBrowserDialog { SelectedPath = S.ShotFolder }; if (d.ShowDialog(new Wrap(this)) == Forms.DialogResult.OK) { S.ShotFolder = d.SelectedPath; Core.SaveSoon(); page.Children.Clear(); Head("Screenshots"); Shots(); } }); Row("Save folder", S.ShotFolder, l);
        }
        class Wrap : Forms.IWin32Window { public IntPtr Handle { get; } public Wrap(Window w) { Handle = Native.Handle(w); } }
        void Keys()
        {
            string group = null; var paints = new List<Action>(); Button active = null; void Paint() { foreach (var p in paints) p(); } void Done() { active = null; Hotkeys.Apply(); Core.SaveSoon(); Paint(); Core.Bar.Reload(); }
            Flag("Use hotkeys", "Work in every app, even when the toolbar is hidden.", S.HotkeysOn, v => { S.HotkeysOn = v; Hotkeys.Apply(); });
            Row("", "Click a hotkey, then press the new keys. Backspace clears it, Esc cancels.", Ui.Btn("Reset all", () => { foreach (var a in Actions.All) S.Hotkeys[a.Id] = a.Default; Done(); page.Children.Clear(); Head("Hotkeys"); Keys(); }));
            rebind = () => { if (active != null) Done(); };
            foreach (var a in Actions.All)
            {
                if (a.Group != group) { group = a.Group; var h = Ui.Label(group, 12, true, true); h.Margin = new Thickness(0, 16, 0, 4); page.Children.Add(h); }
                var b = new Button { Style = Ui.Res<Style>("Btn"), MinWidth = 150 }; var warn = Ui.Label("In use by another app", 12); warn.Foreground = Col.Brush("#FFB340"); warn.Margin = new Thickness(0, 0, 10, 0);
                paints.Add(() => { var k = Actions.Key(a.Id); b.Content = b == active ? "Press keys…" : k == "" ? "None" : k; b.Foreground = Ui.Res<Brush>(k == "" && b != active ? "Dim" : "Fg"); warn.Visibility = Hotkeys.Failed(a.Id) ? Visibility.Visible : Visibility.Collapsed; });
                b.Click += (_, _) => { active = b; Hotkeys.Suspend(); Paint(); b.Focus(); };
                b.LostKeyboardFocus += (_, _) => { if (active == b) Done(); };
                b.PreviewKeyDown += (_, e) =>
                {
                    if (active != b) return; e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.Escape) { Done(); return; } if (k is Key.Back) { S.Hotkeys[a.Id] = ""; Done(); return; }
                    if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.ImeProcessed or Key.DeadCharProcessed) return;
                    var m = Keyboard.Modifiers; bool alone = k is >= Key.F1 and <= Key.F24 or Key.Pause or Key.Scroll or Key.Insert or Key.Home or Key.End; if (!alone && (m & ~ModifierKeys.Shift) == 0) { b.Content = "Add Ctrl or Alt"; return; }
                    var s = (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (m.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + k;
                    // One combination drives one action; the newest assignment wins.
                    foreach (var o in Actions.All) if (o.Id != a.Id && Actions.Key(o.Id) == Hotkeys.Pretty(s)) S.Hotkeys[o.Id] = ""; S.Hotkeys[a.Id] = s; Done();
                };
                Row(a.Label, null, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { warn, b } });
            }
            Paint();
        }
    }
}
