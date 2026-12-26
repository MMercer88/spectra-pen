using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace SpectraPen
{
    // Draws every mark on this overlay's page, one retained visual each.
    class InkLayer : FrameworkElement
    {
        readonly VisualCollection kids; readonly Dictionary<Ink, DrawingVisual> map = new(); readonly Overlay own;
        public InkLayer(Overlay o) { own = o; kids = new VisualCollection(this); IsHitTestVisible = false; }
        protected override int VisualChildrenCount => kids.Count;
        protected override Visual GetVisualChild(int i) => kids[i];
        public void Put(Ink i)
        {
            if (i.Page != own.Page || !i.Bounds.IntersectsWith(own.Area)) { Remove(i); return; }
            if (!map.TryGetValue(i, out var v)) { map[i] = v = new DrawingVisual(); kids.Add(v); }
            v.Opacity = 1; v.Offset = default;
            using var dc = v.RenderOpen(); i.Draw(dc);
        }
        public void Remove(Ink i) { if (map.Remove(i, out var v)) kids.Remove(v); }
        public void Fade(Ink i, double o) { if (map.TryGetValue(i, out var v)) v.Opacity = o; }
        public void Reload() { kids.Clear(); map.Clear(); foreach (var i in Core.Doc.Items) Put(i); }
    }

    class Overlay : Window
    {
        class Gesture { public Ink Live, From; public Point Start, Last; public Tool Tool; public Edit Edit; public List<Cut> Sweeps = new(); public double StartPressure = .5; }

        public readonly Rect Area; public string Board; public int PageNo = 1;
        public InkLayer Layer;
        readonly Grid root = new(); readonly Rectangle board = new() { IsHitTestVisible = false }; readonly System.Windows.Shapes.Path spot = new() { IsHitTestVisible = false };
        readonly Canvas texts = new();
        readonly Dictionary<int, Gesture> live = new();
        TextBox box; Border boxFrame; Ink editing; Point textAt; IntPtr focusBefore;
        double scale = 1;

        public string Page => Board == null ? "screen" : Board + ":" + PageNo;
        public bool Busy => live.Count > 0;

        public Overlay(System.Drawing.Rectangle r)
        {
            Area = new Rect(r.X, r.Y, r.Width, r.Height);
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual; Left = r.X; Top = r.Y; Width = 200; Height = 200; Title = "Spectra Pen ink"; Focusable = false;
            Layer = new InkLayer(this) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            root.Children.Add(board); root.Children.Add(Layer); root.Children.Add(texts); root.Children.Add(new Canvas { IsHitTestVisible = false, Children = { spot } }); Content = root; root.ClipToBounds = true;
            Stylus.SetIsPressAndHoldEnabled(root, false); Stylus.SetIsFlicksEnabled(root, false); Stylus.SetIsTapFeedbackEnabled(root, false); Stylus.SetIsTouchFeedbackEnabled(root, false);

            root.MouseLeftButtonDown += (_, e) => { if (e.StylusDevice != null || InText(e)) return; if (live.ContainsKey(0)) return; root.CaptureMouse(); Begin(0, At(e.GetPosition(root)), .5f); LetGo(); e.Handled = true; };
            root.MouseMove += (_, e) => { if (e.StylusDevice == null && live.ContainsKey(0)) MoveTo(0, At(e.GetPosition(root)), .5f); };
            root.MouseLeftButtonUp += (_, e) => { if (e.StylusDevice == null && live.ContainsKey(0)) { End(0); root.ReleaseMouseCapture(); } };
            root.LostMouseCapture += (_, e) => { if (live.ContainsKey(0)) End(0); };
            root.MouseRightButtonDown += (_, e) => { if (e.StylusDevice != null || InText(e)) return; e.Handled = true; RightClick(At(e.GetPosition(root))); };
            root.MouseDown += (_, e) => { if (e.ChangedButton != MouseButton.Middle || e.StylusDevice != null || InText(e)) return; e.Handled = true; MouseButtonPress(Core.S.MiddleClick, At(e.GetPosition(root))); };
            root.MouseUp += (_, e) => { if (e.ChangedButton is MouseButton.Middle or MouseButton.Right && e.StylusDevice == null && live.ContainsKey(0) && e.LeftButton == MouseButtonState.Released) { End(0); root.ReleaseMouseCapture(); } };
            root.MouseWheel += (_, e) => { if (Core.S.WheelSize && Core.Tool is not (Tool.Cursor or Tool.Move)) Core.Nudge(Math.Sign(e.Delta)); };
            KeyDown += (_, e) => { if (e.Key == Key.Escape && box != null) { CommitText(); e.Handled = true; } };
        }
        // Pen and touch come straight from Windows: exact pixels, full pressure, one id per finger.
        bool Pointer(int msg, IntPtr wp)
        {
            uint id = (uint)(wp.ToInt64() & 0xFFFF); int key = (int)id + 1;
            if (msg == 0x24C) { bool had = live.ContainsKey(key); End(key); return had; }
            if (msg == 0x24A && (sideWas || eraserWas)) { sideWas = eraserWas = false; UpdateCursor(); }
            if (msg is not (0x245 or 0x246 or 0x247)) return false;
            bool active = live.ContainsKey(key); if (msg == 0x247 && !active) return false;
            var pts = Native.PointerHistory(id, out bool pen); if (pts.Count == 0) return false; var last = pts[^1];
            if (pen && !active)
            {
                // A side button or eraser acts the moment it is pressed, touching the screen or just hovering above it.
                bool sidePress = last.Barrel && !sideWas, eraserPress = last.Eraser && !eraserWas; sideWas = last.Barrel; eraserWas = last.Eraser;
                if (sidePress && Press(Core.S.StylusButton, Core.S.ButtonsHold)) { if (msg == 0x246) return true; }
                if (eraserPress && Core.S.EraserSignal != "tip" && Press(Core.S.EraserSignal, true)) { if (msg == 0x246) return true; }
                if (msg == 0x245) UpdateCursor(StylusTool(last));
            }
            if (!active)
            {
                // Some drivers report a side-button press as a touch with no pressure. Wait for the tip to really land.
                bool landed = msg == 0x246 || pen && last.Contact && last.Barrel && last.Pressure > 0; if (!landed) return false;
                if (pen && last.Barrel && last.Pressure <= 0) return true;
                var use = pen ? StylusTool(last) : null; if (pen && use == null && (last.Eraser && Core.S.EraserSignal != "tip" || last.Barrel && Core.S.ButtonsHold)) return true;
                if (use == null && Core.Tool == Tool.Cursor || box != null && new Rect(boxFrame.RenderSize).Contains(TranslatePoint(Local(last.At), boxFrame))) return false;
                Begin(key, last.At, last.Pressure, use); return true;
            }
            foreach (var p in pts) if (p.Contact) MoveTo(key, p.At, p.Pressure);
            if (msg == 0x247) End(key); return true;
        }
        static bool sideWas, eraserWas;
        static Tool? ToolOf(string act) => act.StartsWith("tool.") && Enum.TryParse<Tool>(act[5..], out var t) && t != Tool.Cursor ? t : null;
        // The tool this pen contact should use instead of the toolbar's, if any.
        static Tool? StylusTool(Native.PointerSample p) => p.Eraser ? ToolOf(Core.S.EraserSignal) : p.Barrel && Core.S.ButtonsHold ? ToolOf(Core.S.StylusButton) : null;
        // Runs a one-off action. Returns false when the press only chooses the tool for the coming stroke.
        static bool Press(string act, bool hold)
        {
            if (act == "none") return false; if (ToolOf(act) is Tool t) { if (hold) return false; if (Core.Tool != t) { Core.SetTool(t); Core.Toast(Actions.All.First(a => a.Id == act).Label); } return false; }
            Actions.All.FirstOrDefault(a => a.Id == act)?.Run(); return true;
        }
        // Text boxes and misses start no drag. Keeping the mouse then would swallow the next toolbar click.
        void LetGo() { if (!live.ContainsKey(0) && Mouse.Captured == root) root.ReleaseMouseCapture(); }
        void MouseButtonPress(string act, Point p)
        {
            if (Core.S.ButtonsHold && ToolOf(act) is Tool t) { if (live.ContainsKey(0)) return; root.CaptureMouse(); Begin(0, p, .5f, t); LetGo(); return; }
            Press(act, false);
        }
        bool InText(RoutedEventArgs e) => box != null && e.OriginalSource is DependencyObject d && (d is Visual v && (v == boxFrame || boxFrame.IsAncestorOf(v)));

        public void Init() { new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle(); }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); Native.Ex(this, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW, true);
            System.Windows.Interop.HwndSource.FromHwnd(Native.Handle(this)).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool hd) => { if (m == 0x21 && box == null) { hd = true; return new IntPtr(3); } if (m >= 0x245 && m <= 0x24C && Pointer(m, w)) hd = true; return IntPtr.Zero; });
            Fit();
        }
        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Dispatcher.BeginInvoke(Fit); }
        public void Fit()
        {
            Native.Place(this, (int)Area.X, (int)Area.Y, (int)Area.Width, (int)Area.Height);
            scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Layer.RenderTransform = new MatrixTransform(1 / scale, 0, 0, 1 / scale, -Area.X / scale, -Area.Y / scale);
            spot.RenderTransform = Layer.RenderTransform;
        }
        Point At(Point p) => new(p.X * scale + Area.X, p.Y * scale + Area.Y);
        Point Local(Point p) => new((p.X - Area.X) / scale, (p.Y - Area.Y) / scale);

        public void UpdateMode()
        {
            bool draw = Core.Tool != Tool.Cursor && !Core.Capturing;
            root.Background = draw || Board != null ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : null;
            board.Fill = Board == null ? null : BoardBrush();
            Layer.Visibility = Core.InkHidden ? Visibility.Hidden : Visibility.Visible;
            Native.Ex(this, Native.WS_EX_TRANSPARENT, !draw && Board == null);
            bool need = draw || Board != null || Core.Spot || !Core.InkHidden && Core.Doc.Items.Any(i => i.Page == Page && i.Bounds.IntersectsWith(Area));
            if (need && !IsVisible) { Show(); Fit(); Core.Raise(); } else if (!need && IsVisible) Hide();
            UpdateCursor();
        }
        Brush BoardBrush()
        {
            var c = Col.Parse(Board == "white" ? Core.S.WhiteColor : Core.S.BlackColor); if (Core.S.Pattern == "none") return Col.Brush(c);
            var pen = new Pen(Col.Brush(Col.Alpha(Col.Contrast(c), .16)), 1); var g = new DrawingGroup(); const double n = 32;
            g.Children.Add(new GeometryDrawing(Col.Brush(c), null, new RectangleGeometry(new Rect(0, 0, n, n))));
            if (Core.S.Pattern is "grid" or "lines") g.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, .5), new Point(n, .5))));
            if (Core.S.Pattern == "grid") g.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(.5, 0), new Point(.5, n))));
            if (Core.S.Pattern == "dots") g.Children.Add(new GeometryDrawing(Col.Brush(Col.Alpha(Col.Contrast(c), .35)), null, new EllipseGeometry(new Point(n / 2, n / 2), 1.3, 1.3)));
            return new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, n, n), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, n, n), ViewboxUnits = BrushMappingMode.Absolute };
        }
        public void Repage() => Layer.Reload();

        // ---- cursor shows the real size and color of the mark you're about to make
        static readonly Dictionary<string, Cursor> cursors = new();
        public void UpdateCursor(Tool? use = null)
        {
            var t = use ?? Core.Tool;
            if (t == Tool.Cursor) { root.Cursor = Cursors.Arrow; return; }
            if (t == Tool.Move) { root.Cursor = Cursors.SizeAll; return; }
            if (t == Tool.Text) { root.Cursor = Cursors.IBeam; return; }
            double size = Core.S.Style(t).Size; if (t == Tool.Step) size *= 2;
            string key = t is Tool.Pen or Tool.Highlighter or Tool.Laser or Tool.Eraser or Tool.Step ? $"{(t == Tool.Eraser ? "e" : t == Tool.Highlighter && Core.S.ChiselTip ? "h" : "p")}|{Math.Round(size)}|{Core.S.Color}" : "x|" + Core.S.Color;
            if (!cursors.TryGetValue(key, out var c)) { if (cursors.Count > 60) cursors.Clear(); cursors[key] = c = Draw(key[0], (int)Math.Round(size)); }
            root.Cursor = c;
        }
        static Cursor Draw(char kind, int size)
        {
            int d = kind == 'x' ? 26 : Math.Clamp(size, 5, 250), w = d + 6; var cc = Col.Parse(Core.S.Color);
            using var b = new System.Drawing.Bitmap(w, w, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var col = System.Drawing.Color.FromArgb(255, cc.R, cc.G, cc.B);
                using var dark = new System.Drawing.Pen(System.Drawing.Color.FromArgb(190, 0, 0, 0), 3.2f); using var light = new System.Drawing.Pen(System.Drawing.Color.White, 1.4f); using var ink = new System.Drawing.Pen(col, 1.8f);
                float m = w / 2f;
                if (kind == 'x') { foreach (var p in new[] { new System.Drawing.Pen(System.Drawing.Color.FromArgb(190, 0, 0, 0), 4f), new System.Drawing.Pen(System.Drawing.Color.White, 2f) }) { g.DrawLine(p, m, 3, m, w - 3); g.DrawLine(p, 3, m, w - 3, m); p.Dispose(); } using var dot = new System.Drawing.SolidBrush(col); g.FillEllipse(dot, m - 3, m - 3, 6, 6); }
                else if (kind == 'h') { float hw = Math.Max(4, d * .35f); g.DrawRectangle(dark, m - hw / 2, 3, hw, d); g.DrawRectangle(ink, m - hw / 2, 3, hw, d); }
                else { g.DrawEllipse(dark, 3, 3, d, d); g.DrawEllipse(kind == 'e' ? light : ink, 3, 3, d, d); if (d > 14) { using var dot = new System.Drawing.SolidBrush(kind == 'e' ? System.Drawing.Color.White : col); g.FillEllipse(dot, m - 1.5f, m - 1.5f, 3, 3); } }
            }
            return Native.MakeCursor(b, w / 2, w / 2);
        }

        // ---- gestures. id 0 is the mouse; every finger and pen gets its own.
        Ink New(Tool t)
        {
            var s = Core.S;
            return new Ink
            {
                Kind = t, Page = Page, Color = Core.InkColor(t), Size = s.Style(t).Size, Chisel = s.ChiselTip, Fill = s.Fill, Dash = s.Dash, Heads = s.Heads, Rounded = s.Rounded,
                Font = s.Font, Bold = s.Bold, Italic = s.Italic, Plate = s.TextPlate, Pressure = s.Pressure, Fades = s.Fading && t != Tool.Laser
            };
        }
        public void Begin(int id, Point p, float f, Tool? use = null)
        {
            Core.CloseStyle(); bool wasText = box != null; CommitText();
            var t = use ?? Core.Tool; if (t == Tool.Cursor) return;
            End(id); var g = new Gesture { Tool = t, Start = p, Last = p };
            switch (t)
            {
                case Tool.Text: if (!wasText || Core.Doc.Items.Any(i => i.Kind == Tool.Text && i.Page == Page && i.TextRect.Contains(p))) StartText(p); return;
                case Tool.Eraser: g.Edit = new Edit { Page = Page }; live[id] = g; Erase(g, p); break;
                case Tool.Move:
                    var probe = new EllipseGeometry(p, 6, 6); g.From = Core.Doc.Items.LastOrDefault(i => i.Page == Page && i.Kind != Tool.Laser && i.Hits(probe)); if (g.From == null) return;
                    g.Live = g.From.Clone(); g.Live.Done = DateTime.MaxValue; int at = Core.Doc.Items.IndexOf(g.From); Core.Doc.Hide(g.From); Core.Doc.Show(g.Live, at); live[id] = g; break;
                default:
                    g.Live = New(t); g.Live.Pts.Add(new P(p.X, p.Y, f)); if (t == Tool.Laser) g.Live.Times = new() { DateTime.Now };
                    if (t == Tool.Step) g.Live.Number = Core.Doc.Items.Where(i => i.Kind == Tool.Step && i.Page == Page).Select(i => i.Number).DefaultIfEmpty(0).Max() + 1;
                    else if (t is Tool.Line or Tool.Arrow or Tool.Rect or Tool.Ellipse) g.Live.Pts.Add(new P(p.X, p.Y));
                    live[id] = g; Core.Doc.Show(g.Live); break;
            }
            Core.Tick();
        }
        public void MoveTo(int id, Point p, float f)
        {
            if (!live.TryGetValue(id, out var g) || p == g.Last) return; var i = g.Live;
            switch (g.Tool)
            {
                case Tool.Eraser: Erase(g, p); break;
                case Tool.Move:
                    {
                        i.Follow(g.From, p - g.Start); g.Last = p; Core.Dirty.Add(i); Core.Tick(); return;
                    }
                case Tool.Step: i.Pts[0] = new P(p.X, p.Y); break;
                case Tool.Pen: case Tool.Highlighter: case Tool.Laser:
                    if (Native.Shift && g.Tool != Tool.Laser) { i.Pts.RemoveRange(1, i.Pts.Count - 1); i.Pts.Add(new P(p.X, p.Y, i.Pts[0].F)); break; }
                    if ((p - i.Pts[^1].Pt).Length < 1.2) return;
                    i.Pts.Add(new P(p.X, p.Y, f)); i.Times?.Add(DateTime.Now); break;
                default:
                    var a = g.Start; var d = p - a;
                    if (Native.Shift)
                    {
                        if (g.Tool is Tool.Rect or Tool.Ellipse) { double m = Math.Max(Math.Abs(d.X), Math.Abs(d.Y)); d = new Vector(d.X < 0 ? -m : m, d.Y < 0 ? -m : m); }
                        else { double ang = Math.Round(Math.Atan2(d.Y, d.X) / (Math.PI / 12)) * Math.PI / 12; d = new Vector(Math.Cos(ang), Math.Sin(ang)) * d.Length; }
                    }
                    var s = Native.Ctrl && g.Tool is Tool.Rect or Tool.Ellipse && Native.Ctrl ? a - d : a; var e = a + d;
                    i.Pts[0] = new P(s.X, s.Y); i.Pts[1] = new P(e.X, e.Y); break;
            }
            g.Last = p; if (i != null) { i.Touch(); Core.Dirty.Add(i); Core.Tick(); }
        }
        public void End(int id)
        {
            if (!live.Remove(id, out var g)) return; var i = g.Live;
            if (g.Tool == Tool.Eraser) { Rub(g); Core.Doc.Record(g.Edit); return; }
            if (g.Tool == Tool.Move)
            {
                if (g.Last == g.Start) { int at = Core.Doc.Items.IndexOf(i); Core.Doc.Hide(i); Core.Doc.Show(g.From, at); return; }
                i.Done = i.Fades ? DateTime.Now : DateTime.MaxValue; foreach (var o in Core.Overlays) o.Layer.Put(i);
                Core.Doc.Record(new Edit { Page = i.Page, Removed = { g.From }, Added = { i } }); return;
            }
            i.Done = DateTime.Now; if (g.Tool == Tool.Laser) return;
            if (i.Pts.Count == 2 && g.Tool is Tool.Line or Tool.Arrow or Tool.Rect or Tool.Ellipse && (i.Pts[1].Pt - i.Pts[0].Pt).Length < 3) { Core.Doc.Hide(i); return; }
            foreach (var o in Core.Overlays) o.Layer.Put(i); Core.Dirty.Remove(i);
            Core.Doc.Record(new Edit { Page = i.Page, Added = { i } }); Core.Tick();
        }
        public void EndAll() { foreach (var id in live.Keys.ToList()) End(id); if (Mouse.Captured == root) root.ReleaseMouseCapture(); CommitText(); }

        void Erase(Gesture g, Point p)
        {
            g.Sweeps.Add(new Cut(g.Last, p, Core.S.Style(Tool.Eraser).Size)); Core.Tick();
        }
        // Applies the sweeps gathered since the last frame in one go, so the eraser keeps up with the hand on dense ink.
        public void Rub() { foreach (var g in live.Values) if (g.Sweeps.Count > 0) Rub(g); }
        void Rub(Gesture g)
        {
            if (g.Sweeps.Count == 0) return; var cuts = g.Sweeps; g.Sweeps = new(); var area = Cut.Join(cuts);
            foreach (var i in Core.Doc.Items.Where(i => i.Page == Page && i.Kind != Tool.Laser && i.Bounds.IntersectsWith(area.Bounds) && (Core.S.PartialErase ? i.Paints(area) : i.Hits(area))).ToList())
            {
                bool mine = g.Edit.Added.Contains(i); var k = i;
                if (!mine || !Core.S.PartialErase)
                {
                    int at = Core.Doc.Items.IndexOf(i); Core.Doc.Hide(i); if (!g.Edit.Added.Remove(i)) g.Edit.Removed.Add(i);
                    if (!Core.S.PartialErase) continue;
                    // Work on a copy, so undo can bring the untouched mark back.
                    k = i.Clone(); k.Follow(i, default); g.Edit.Added.Add(k); Core.Doc.Show(k, at);
                }
                if (k.Rub(cuts, area)) Core.Dirty.Add(k); else { g.Edit.Added.Remove(k); Core.Doc.Hide(k); Core.Dirty.Remove(k); }
            }
            if (Core.Dirty.Count > 0) Core.Tick();
        }
        void RightClick(Point p)
        {
            if (Core.Tool == Tool.Move)
            {
                var probe = new EllipseGeometry(p, 6, 6); var i = Core.Doc.Items.LastOrDefault(x => x.Page == Page && x.Hits(probe));
                if (i != null) { Core.Doc.Apply(new Edit { Page = Page, Removed = { i } }); return; }
            }
            MouseButtonPress(Core.S.RightClick, p);
        }

        // ---- typing on screen
        void StartText(Point p)
        {
            editing = Core.Doc.Items.LastOrDefault(i => i.Kind == Tool.Text && i.Page == Page && !i.HasCuts && i.TextRect.Contains(p));
            textAt = editing?.Pts[0].Pt ?? new Point(p.X, p.Y - Core.S.Style(Tool.Text).Size * .66);
            focusBefore = Native.GetForegroundWindow();
            box = new TextBox { AcceptsReturn = true, AcceptsTab = true, Style = (Style)FindResource("InkText"), MinWidth = 12, Text = editing?.Text ?? "" };
            boxFrame = new Border { Child = box, BorderThickness = new Thickness(1), Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Padding = new Thickness(6, 2, 6, 2), CornerRadius = new CornerRadius(3) };
            if (editing != null) { Core.S.Font = editing.Font; Core.S.Bold = editing.Bold; Core.S.Italic = editing.Italic; Core.S.TextPlate = editing.Plate; Core.S.Style(Tool.Text).Size = editing.Size; Core.S.Color = Col.Hex(Col.Parse(editing.Color)); Core.Doc.Hide(editing); }
            texts.Children.Add(boxFrame); Core.Styled();
            box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { CommitText(); e.Handled = true; } };
            FocusText(); box.CaretIndex = box.Text.Length;
        }
        public bool FocusText() { if (box == null) return false; Activate(); box.Focus(); Keyboard.Focus(box); Core.Raise(); return true; }
        public void RestyleText()
        {
            if (box == null) return; var s = Core.S; var c = Col.Parse(s.Color); var st = s.Style(Tool.Text);
            box.FontFamily = new FontFamily(s.Font); box.FontWeight = s.Bold ? FontWeights.Bold : FontWeights.Normal; box.FontStyle = s.Italic ? FontStyles.Italic : FontStyles.Normal;
            box.FontSize = st.Size / scale; box.Foreground = Col.Brush(Col.Alpha(c, st.Opacity)); box.CaretBrush = Col.Brush(c);
            boxFrame.BorderBrush = Col.Brush(Col.Alpha(c, .8)); if (s.TextPlate) boxFrame.Background = Col.Brush(Col.Contrast(c)); else boxFrame.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            var at = Local(textAt); Canvas.SetLeft(boxFrame, at.X - 9); Canvas.SetTop(boxFrame, at.Y - 3);
        }
        public void CommitText()
        {
            if (box == null) return; var text = box.Text; var old = editing; var b = box; box = null; editing = null;
            texts.Children.Remove(boxFrame); boxFrame = null;
            var e = new Edit { Page = Page }; if (old != null) e.Removed.Add(old);
            if (!string.IsNullOrWhiteSpace(text)) { var i = New(Tool.Text); i.Text = text.Replace("\r\n", "\n"); i.Pts.Add(new P(textAt.X, textAt.Y)); i.Done = DateTime.Now; e.Added.Add(i); Core.Doc.Show(i); }
            Core.Doc.Record(e); Core.Tick();
            if (focusBefore != IntPtr.Zero && Native.GetForegroundWindow() == Native.Handle(this)) Native.SetForegroundWindow(focusBefore);
        }

        public void DrawSpot()
        {
            if (!Core.Spot) { spot.Data = null; return; }
            var c = Native.Cursor; double r = Core.S.SpotSize / 2; if (spot.Data != null && spot.Tag is Point q && q == c && spot.StrokeThickness == r) return;
            spot.Tag = c; spot.StrokeThickness = r; spot.Fill = Col.Brush(Col.Alpha(Colors.Black, Core.S.SpotDim));
            var g = new GeometryGroup { FillRule = FillRule.EvenOdd }; g.Children.Add(new RectangleGeometry(Area)); if (Rect.Inflate(Area, r, r).Contains(c)) g.Children.Add(Geometry.Combine(new RectangleGeometry(Area), new EllipseGeometry(c, r, r), GeometryCombineMode.Intersect, null));
            g.Freeze(); spot.Data = g;
        }
        public BitmapSource RenderInk()
        {
            var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { dc.PushTransform(new TranslateTransform(-Area.X, -Area.Y)); foreach (var i in Core.Doc.Items.Where(i => i.Page == Page)) i.Draw(dc); }
            var b = new RenderTargetBitmap((int)Area.Width, (int)Area.Height, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
    }
}
