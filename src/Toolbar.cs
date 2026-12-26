using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace SpectraPen
{
    class Toolbar : Window
    {
        readonly List<Action> syncs = new(); bool syncing;
        public Toolbar()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight; Title = "Spectra Pen"; Focusable = false; FontFamily = Ui.Font; UseLayoutRounding = true;
            Core.Refreshed += Sync; Build();
            SourceInitialized += (_, _) => { Native.NoActivate(this); Affinity(); };
            // Windows creates the window at its minimum track width; measure again once it exists.
            ContentRendered += (_, _) => { SizeToContent = SizeToContent.Manual; Width = 1; SizeToContent = SizeToContent.WidthAndHeight; KeepOnScreen(); };
        }
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { e.Cancel = true; }
        public void Affinity() => Native.SetWindowDisplayAffinity(Native.Handle(this), Core.S.HideFromCapture ? 0x11u : 0u);

        public void KeepOnScreen()
        {
            if (!IsLoaded) return; UpdateLayout(); var b = Native.Bounds(this); var S = Core.S;
            if (double.IsNaN(S.BarX)) { var p = Forms.Screen.PrimaryScreen.WorkingArea; S.BarX = p.X + 24; S.BarY = p.Y + Math.Max(12, (p.Height - b.Height) / 2); }
            var a = Forms.Screen.FromPoint(new System.Drawing.Point((int)S.BarX + 20, (int)S.BarY + 10)).WorkingArea;
            double x = Math.Clamp(S.BarX, a.X, Math.Max(a.X, a.Right - b.Width)), y = Math.Clamp(S.BarY, a.Y, Math.Max(a.Y, a.Bottom - b.Height));
            Native.Move(this, (int)x, (int)y);
        }
        public void Build()
        {
            syncs.Clear(); var S = Core.S; bool H = S.Horizontal;
            var outer = new StackPanel { Orientation = H ? Orientation.Horizontal : Orientation.Vertical, Margin = new Thickness(6) };
            void Add(FrameworkElement e, double gap = 6) { e.Margin = H ? new Thickness(outer.Children.Count == 0 ? 0 : gap, 0, 0, 0) : new Thickness(0, outer.Children.Count == 0 ? 0 : gap, 0, 0); outer.Children.Add(e); }
            void Rule() => Add(new Rectangle { Fill = Ui.Res<Brush>("Line"), Width = H ? 1 : double.NaN, Height = H ? double.NaN : 1 });
            UniformGrid Pack(params FrameworkElement[] e) { var g = H ? new UniformGrid { Rows = 2 } : new UniformGrid { Columns = 2 }; if (H) g.Columns = (e.Length + 1) / 2; foreach (var x in e) g.Children.Add(x); return g; }

            // Header: drag to move, chevron to shrink
            var grip = new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeAll, ToolTip = "Drag to move" };
            var dots = new UniformGrid { Rows = H ? 4 : 2, Columns = H ? 2 : 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 8; i++) dots.Children.Add(new Ellipse { Width = 3, Height = 3, Fill = Ui.Res<Brush>("Dim"), Margin = new Thickness(1.5) });
            grip.Children.Add(dots); grip.MouseLeftButtonDown += (_, e) => { e.Handled = true; DragMove(); var b = Native.Bounds(this); S.BarX = b.X; S.BarY = b.Y; KeepOnScreen(); Core.SaveSoon(); };
            var fold = Tile(S.Collapsed ? (H ? "right" : "down") : (H ? "left" : "up"), S.Collapsed ? "Expand toolbar" : "Shrink toolbar", null, () => { S.Collapsed = !S.Collapsed; Rebuild(); }); fold.Width = fold.Height = 26;
            var head = new DockPanel { LastChildFill = true }; DockPanel.SetDock(fold, H ? Dock.Bottom : Dock.Right); head.Children.Add(fold); head.Children.Add(grip); Add(head);

            FrameworkElement ToolBtn(Tool t)
            {
                var a = Actions.All.First(x => x.Id == "tool." + t); var b = Tile(t.ToString(), a.Label, a.Id, null); var ic = (Path)b.Content;
                b.Click += (_, _) => { if (Core.Tool == t && t is not (Tool.Cursor or Tool.Move)) Core.ToggleStyle(); else Core.SetTool(t); };
                b.MouseRightButtonUp += (_, e) => { e.Handled = true; if (Core.Tool != t) Core.SetTool(t); if (t is not (Tool.Cursor or Tool.Move) && Core.Panel == null) Core.ToggleStyle(); };
                syncs.Add(() =>
                {
                    bool on = Core.Tool == t; var c = Core.UsesColor(t) ? Col.Parse(Core.S.Color) : Col.Parse("#F1F2F4"); if ((c.R + c.G + c.B) < 150) c = Col.Parse("#0A0B0D");
                    b.Background = on ? Col.Brush(c) : Brushes.Transparent; Ui.Paint(ic, on ? Col.Brush(Col.Contrast(c)) : Ui.Res<Brush>("Fg"));
                });
                return b;
            }
            FrameworkElement Toggle(string icon, string act, Func<bool> on)
            {
                var a = Actions.All.First(x => x.Id == act); var b = Tile(icon, a.Label, act, a.Run); var ic = (Path)b.Content;
                syncs.Add(() => { b.Background = on() ? Col.Brush("#F1F2F4") : Brushes.Transparent; Ui.Paint(ic, on() ? Col.Brush("#1C1E22") : Ui.Res<Brush>("Fg")); }); return b;
            }
            FrameworkElement Do(string icon, string act, Func<bool> can = null) { var a = Actions.All.First(x => x.Id == act); var b = Tile(icon, a.Label, act, a.Run); if (can != null) syncs.Add(() => b.IsEnabled = can()); return b; }

            if (S.Collapsed)
            {
                Add(Pack(ToolBtn(Tool.Cursor), ToolBtn(Tool.Pen), ToolBtn(Tool.Highlighter), ToolBtn(Tool.Eraser), Do("undo", "undo", () => Core.CanUndo), Do("clear", "clear")));
            }
            else
            {
                Add(Pack(new[] { Tool.Cursor, Tool.Pen, Tool.Highlighter, Tool.Eraser, Tool.Line, Tool.Arrow, Tool.Rect, Tool.Ellipse, Tool.Text, Tool.Step, Tool.Laser, Tool.Move }.Select(ToolBtn).ToArray()));
                Rule();
                Add(Pack(Toggle("fade", "fade", () => Core.S.Fading), Toggle("halo", "halo", () => Core.S.Halo), Toggle("spot", "spot", () => Core.Spot), Do("shot", "shot"),
                    Toggle("white", "white", () => Core.Overlays.Any(o => o.Board == "white")), Toggle("black", "black", () => Core.Overlays.Any(o => o.Board == "black"))));
                // Board pages appear only while a board is up
                var pages = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch }; var pp = Tile("left", "Previous page", "pagePrev", () => Core.Page(-1)); var pn = Tile("right", "Next page", "pageNext", () => Core.Page(1)); pp.Width = pn.Width = 24; pp.Height = pn.Height = 24;
                var num = Ui.Label("1", 12); num.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(pp, Dock.Left); DockPanel.SetDock(pn, Dock.Right); pages.Children.Add(pp); pages.Children.Add(pn); pages.Children.Add(num); Add(pages, 2);
                syncs.Add(() => { var o = Core.Overlays.FirstOrDefault(x => x.Board != null); pages.Visibility = o == null ? Visibility.Collapsed : Visibility.Visible; if (o != null) { num.Text = "Page " + o.PageNo; pp.IsEnabled = o.PageNo > 1; } });
                num.FontSize = 11; Rule();

                // Color: current, every color on the pad, 24 quick ones
                var now = new Button { Style = Ui.Res<Style>("Swatch"), Height = H ? double.NaN : 26, Width = H ? 34 : double.NaN, ToolTip = Tip("Color and style panel", "style") }; now.Click += (_, _) => Core.ToggleStyle();
                syncs.Add(() => now.Background = Col.Brush(Col.Parse(Core.S.Color))); Add(now);
                var pad = new SpectrumPad { Height = H ? 72 : 46, Width = H ? 90 : double.NaN, ToolTip = "Drag to pick any color" }; pad.Picked += Core.SetColor; pad.Done += () => Core.Remember(Core.S.Color); Add(pad);
                var quick = new UniformGrid { Columns = H ? 8 : 4, Rows = H ? 3 : 6 };
                for (int i = 0; i < 24; i++)
                {
                    int k = i; var b = new Button { Style = Ui.Res<Style>("Swatch"), Width = H ? 22 : 17, Height = H ? 22 : 17, Margin = new Thickness(1), Background = Col.Brush(S.Quick[i]), ToolTip = S.Quick[i] + "\nRight-click to store the current color here" };
                    b.Click += (_, _) => Core.SetColor(Col.Parse(S.Quick[k]));
                    b.MouseRightButtonUp += (_, e) => { e.Handled = true; S.Quick[k] = S.Color; b.Background = Col.Brush(S.Color); b.ToolTip = S.Color + "\nRight-click to store the current color here"; Core.SaveSoon(); };
                    quick.Children.Add(b);
                }
                Add(quick); Rule();

                // Stroke size with a true-size preview
                var dot = new Ellipse { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var px = Ui.Label("", 11, true); px.HorizontalAlignment = HorizontalAlignment.Center;
                var slide = new Slider { Minimum = 0, Maximum = 1, Width = H ? 90 : double.NaN, Focusable = false, ToolTip = "Stroke size for this tool" };
                slide.ValueChanged += (_, e) => { if (syncing) return; Core.Style.Size = Ui.ToSize(Core.StyleTool, e.NewValue); Core.Styled(); };
                var prev = new Grid { Height = 26, ClipToBounds = true, Children = { dot } }; var size = new StackPanel { Children = { prev, slide, px }, VerticalAlignment = VerticalAlignment.Center }; Add(size);
                syncs.Add(() => { var st = Core.Style; double z = Math.Clamp(st.Size, 1.5, 26); dot.Width = dot.Height = z; dot.Fill = Core.StyleTool == Tool.Eraser ? Ui.Res<Brush>("Dim") : Col.Brush(Col.Alpha(Col.Parse(Core.S.Color), st.Opacity)); if (Math.Abs(Ui.ToSize(Core.StyleTool, slide.Value) - st.Size) > .5) slide.Value = Ui.FromSize(Core.StyleTool, st.Size); px.Text = st.Size + " px"; });
                Rule();
                Add(Pack(Do("undo", "undo", () => Core.CanUndo), Do("redo", "redo", () => Core.CanRedo), Do("clear", "clear"), Do("settings", "settings"), Do("ghost", "ghost"), Do("close", "quit")));
            }
            var card = Ui.Card(outer); card.LayoutTransform = new ScaleTransform(S.BarScale, S.BarScale); Content = card; Sync();
        }
        void Rebuild() { Build(); Core.SaveSoon(); Dispatcher.BeginInvoke(KeepOnScreen, System.Windows.Threading.DispatcherPriority.Loaded); }
        public void Reload() => Rebuild();
        static string Tip(string label, string act) { var k = act == null || !Hotkeys.Works(act) ? "" : Actions.Key(act); return k == "" ? label : label + "   " + k; }
        static Button Tile(string icon, string label, string act, Action a)
        {
            var b = new Button { Style = Ui.Res<Style>("Tile"), Width = 36, Height = 34, Content = Ui.Icon(icon), ToolTip = Tip(label, act) }; System.Windows.Automation.AutomationProperties.SetName(b, label);
            if (a != null) b.Click += (_, _) => a(); return b;
        }
        void Sync() { if (syncing) return; syncing = true; foreach (var s in syncs) s(); syncing = false; }
    }

    class StylePanel : Window
    {
        readonly StackPanel body = new() { Width = 268, Margin = new Thickness(14) }; readonly StackPanel options = new(); readonly UniformGrid recents = new() { Columns = 12 }; ColorPicker picker; Tool shown = (Tool)(-1); IntPtr before; bool closing;
        public StylePanel()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; FontFamily = Ui.Font; UseLayoutRounding = true; Title = "Color and style"; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -20000;
            picker = new ColorPicker(Col.Parse(Core.S.Color)); picker.Changed += Core.SetColor; picker.Committed += c => { if (!closing) { Core.Remember(Col.Hex(c)); Recents(); } };
            body.Children.Add(picker);
            var pick = Ui.Btn("Pick from screen", () => Capture.PickColor()); pick.Margin = new Thickness(0, 10, 0, 10); body.Children.Add(pick); body.Children.Add(recents); body.Children.Add(options);
            Content = Ui.Card(body); Core.Refreshed += Sync; Closed += (_, _) => Core.Refreshed -= Sync; Closing += (_, _) => closing = true;
            Deactivated += (_, _) => { if (!closing && !Core.Capturing) Dispatcher.BeginInvoke(() => { if (Core.Panel == this && !IsActive && !Core.Capturing) Core.CloseStyle(); }); };
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Core.CloseStyle(); };
            Closed += (_, _) => { if (Core.Overlays.Any(o => o.FocusText())) return; if (before != IntPtr.Zero) Native.SetForegroundWindow(before); };
            SourceInitialized += (_, _) => { Native.Ex(this, Native.WS_EX_TOOLWINDOW, true); if (Core.S.HideFromCapture) Native.SetWindowDisplayAffinity(Native.Handle(this), 0x11); };
            Recents(); Sync();
        }
        public void Open()
        {
            before = Native.GetForegroundWindow(); Show(); UpdateLayout(); Place(); Activate(); Core.Raise();
        }
        void Place()
        {
            var me = Native.Bounds(this); var bar = Core.Bar.IsVisible ? Native.Bounds(Core.Bar) : new Rect(Native.Cursor, new Size(1, 1));
            var a = Forms.Screen.FromPoint(new System.Drawing.Point((int)(bar.X + bar.Width / 2), (int)(bar.Y + bar.Height / 2))).WorkingArea; double x, y;
            if (Core.S.Horizontal && Core.Bar.IsVisible) { x = bar.X + 40; y = bar.Bottom + 8 + me.Height < a.Bottom ? bar.Bottom + 8 : bar.Y - 8 - me.Height; }
            else { x = bar.Right + 8 + me.Width < a.Right ? bar.Right + 8 : bar.X - 8 - me.Width; y = bar.Y + 60; }
            Native.Move(this, (int)Math.Clamp(x, a.X, Math.Max(a.X, a.Right - me.Width)), (int)Math.Clamp(y, a.Y, Math.Max(a.Y, a.Bottom - me.Height)));
        }
        void Recents()
        {
            recents.Children.Clear(); foreach (var c in Core.S.Recent) { var b = new Button { Style = Ui.Res<Style>("Swatch"), Height = 18, Margin = new Thickness(1.5), Background = Col.Brush(c), ToolTip = c }; b.Click += (_, _) => Core.SetColor(Col.Parse(c)); recents.Children.Add(b); }
        }
        void Sync()
        {
            picker.Set(Col.Parse(Core.S.Color)); if (shown == Core.StyleTool) { foreach (var u in updates) u(); return; }
            shown = Core.StyleTool; Options(); if (IsLoaded) Dispatcher.BeginInvoke(Place, System.Windows.Threading.DispatcherPriority.Loaded);
        }
        readonly List<Action> updates = new();
        void Options()
        {
            options.Children.Clear(); updates.Clear(); var S = Core.S; var t = shown; var st = S.Style(t);
            void Row(string label, FrameworkElement e) { var l = Ui.Label(label, 12, true); l.Margin = new Thickness(0, 11, 0, 4); options.Children.Add(l); options.Children.Add(e); }
            void Meter(string label, double mn, double mx, Func<double> get, Action<double> set, Func<double, string> show)
            {
                var l = Ui.Label(label, 12, true); var n = Ui.Label(show(get()), 12); n.HorizontalAlignment = HorizontalAlignment.Right; bool lk = false; var s = Ui.Slider(mn, mx, get(), v => { if (lk) return; set(v); n.Text = show(get()); Core.Styled(); });
                options.Children.Add(new Grid { Margin = new Thickness(0, 11, 0, 2), Children = { l, n } }); options.Children.Add(s); updates.Add(() => { n.Text = show(get()); if (Math.Abs(s.Value - get()) > .02) { lk = true; s.Value = get(); lk = false; } });
            }
            Meter(t switch { Tool.Text => "Text size", Tool.Step => "Marker size", Tool.Eraser => "Eraser size", _ => "Stroke size" }, 0, 1, () => Ui.FromSize(t, st.Size), u => st.Size = Ui.ToSize(t, u), _ => st.Size + " px");
            if (t is not (Tool.Eraser or Tool.Laser)) Meter("Opacity", .05, 1, () => st.Opacity, v => st.Opacity = Math.Round(v, 2), v => Math.Round(v * 100) + "%");
            if (t == Tool.Highlighter) Row("Tip", Ui.Segments(S.ChiselTip ? "c" : "r", v => { S.ChiselTip = v == "c"; Core.Styled(); }, ("c", "Chisel"), ("r", "Round")));
            if (t == Tool.Eraser) Row("Erases", Ui.Segments(S.PartialErase ? "p" : "w", v => { S.PartialErase = v == "p"; Core.Styled(); }, ("p", "Under cursor"), ("w", "Whole mark")));
            if (t is Tool.Rect or Tool.Ellipse) Row("Fill", Ui.Segments(S.Fill, v => { S.Fill = v; Core.Styled(); }, ("none", "None"), ("tint", "Tint"), ("solid", "Solid")));
            if (t is Tool.Line or Tool.Arrow or Tool.Rect or Tool.Ellipse) Row("Line style", Ui.Segments(S.Dash, v => { S.Dash = v; Core.Styled(); }, ("solid", "Solid"), ("dash", "Dashed"), ("dot", "Dotted")));
            if (t == Tool.Rect) Row("Corners", Ui.Segments(S.Rounded ? "r" : "s", v => { S.Rounded = v == "r"; Core.Styled(); }, ("s", "Square"), ("r", "Rounded")));
            if (t == Tool.Arrow) Row("Arrowheads", Ui.Segments(S.Heads, v => { S.Heads = v; Core.Styled(); }, ("one", "One end"), ("both", "Both ends")));
            if (t == Tool.Text)
            {
                var f = new ComboBox { MaxDropDownHeight = 280 }; foreach (var n in Fonts.SystemFontFamilies.Select(x => x.Source).Distinct().OrderBy(x => x)) f.Items.Add(n); f.SelectedItem = S.Font; f.SelectionChanged += (_, _) => { if (f.SelectedItem is string n) { S.Font = n; Core.Styled(); } }; Row("Font", f);
                var w = new WrapPanel { Margin = new Thickness(0, 11, 0, 0) }; CheckBox C(string n, bool v, Action<bool> set) { var c = Ui.Switch(v, x => { set(x); Core.Styled(); }, n); c.Margin = new Thickness(0, 0, 12, 6); w.Children.Add(c); return c; }
                C("Bold", S.Bold, v => S.Bold = v); C("Italic", S.Italic, v => S.Italic = v); C("Backing plate", S.TextPlate, v => S.TextPlate = v); options.Children.Add(w);
            }
        }
    }
}
