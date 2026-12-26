using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SpectraPen
{
    public class Act
    {
        public string Id, Label, Group, Default; public Action Run;
        public Act(string g, string id, string label, string def, Action run) { Group = g; Id = id; Label = label; Default = def; Run = run; }
    }

    static class Actions
    {
        public static readonly List<Act> All = Build();
        static List<Act> Build()
        {
            var l = new List<Act>();
            void T(Tool t, string label, string key) => l.Add(new Act("Tools", "tool." + t, label, key, () => { Core.SetTool(t); Core.Toast(label); }));
            l.Add(new Act("Tools", "toggle", "Switch between cursor and last tool", "Ctrl+Shift+Oem3", () => Core.ToggleCursor()));
            l.Add(new Act("Tools", "eraserToggle", "Eraser / last tool", "", () => Core.ToggleEraser()));
            T(Tool.Cursor, "Cursor", "Ctrl+Shift+D1"); T(Tool.Pen, "Pen", "Ctrl+Shift+D2"); T(Tool.Highlighter, "Highlighter", "Ctrl+Shift+D3");
            T(Tool.Eraser, "Eraser", "Ctrl+Shift+D4"); T(Tool.Line, "Line", "Ctrl+Shift+D5"); T(Tool.Arrow, "Arrow", "Ctrl+Shift+D6");
            T(Tool.Rect, "Box", "Ctrl+Shift+D7"); T(Tool.Ellipse, "Ellipse", "Ctrl+Shift+D8"); T(Tool.Text, "Text", "Ctrl+Shift+D9");
            T(Tool.Step, "Numbered marker", "Ctrl+Shift+D0"); T(Tool.Laser, "Laser pointer", "Ctrl+Alt+L"); T(Tool.Move, "Move marks", "Ctrl+Alt+V");
            void A(string g, string id, string label, string key, Action r) => l.Add(new Act(g, id, label, key, r));
            A("Actions", "undo", "Undo", "Ctrl+Alt+Z", () => Core.Undo());
            A("Actions", "redo", "Redo", "Ctrl+Alt+Y", () => Core.Redo());
            A("Actions", "clear", "Clear screen", "Ctrl+Alt+X", () => { Core.Clear(); Core.Toast("Cleared"); });
            A("Actions", "hide", "Hide or show ink", "Ctrl+Alt+H", () => Core.ToggleInk());
            A("Actions", "white", "Whiteboard", "Ctrl+Alt+W", () => Core.ToggleBoard("white"));
            A("Actions", "black", "Blackboard", "Ctrl+Alt+B", () => Core.ToggleBoard("black"));
            A("Actions", "pageNext", "Next board page", "Ctrl+Alt+PageDown", () => Core.Page(1));
            A("Actions", "pagePrev", "Previous board page", "Ctrl+Alt+PageUp", () => Core.Page(-1));
            A("Actions", "fade", "Fading ink", "Ctrl+Alt+F", () => Core.ToggleFade());
            A("Actions", "halo", "Highlighted cursor", "Ctrl+Alt+C", () => Core.ToggleHalo());
            A("Actions", "spot", "Spotlight", "Ctrl+Alt+O", () => Core.ToggleSpot());
            A("Actions", "shot", "Screenshot an area", "Ctrl+Alt+S", () => Capture.Region());
            A("Actions", "shotFull", "Screenshot this monitor", "Ctrl+Alt+D", () => Capture.Full());
            A("Actions", "ghost", "Ghost mode", "Ctrl+Alt+G", () => Core.ToggleGhost());
            A("Actions", "style", "Color and style panel", "Ctrl+Alt+P", () => Core.ToggleStyle());
            A("Actions", "pick", "Pick a color from the screen", "Ctrl+Alt+I", () => Capture.PickColor());
            A("Actions", "bigger", "Larger stroke", "Ctrl+Alt+OemPlus", () => Core.Nudge(1));
            A("Actions", "smaller", "Smaller stroke", "Ctrl+Alt+OemMinus", () => Core.Nudge(-1));
            A("Actions", "save", "Save drawing", "", () => Core.SaveDrawing());
            A("Actions", "open", "Open drawing", "", () => Core.OpenDrawing());
            A("Actions", "settings", "Settings", "", () => Core.OpenSettings());
            A("Actions", "quit", "Quit", "", () => Core.Quit());
            for (int i = 0; i < 24; i++) { int k = i; A("Quick colors", "color" + (i + 1), "Quick color " + (i + 1), "", () => { Core.SetColor(Col.Parse(Core.S.Quick[k])); Core.Toast("Color " + (k + 1)); }); }
            return l;
        }
        public static string Key(string id) => Hotkeys.Pretty(Core.S.Hotkeys.TryGetValue(id, out var k) ? k : "");
    }

    static class Core
    {
        public static Settings S;
        public static Doc Doc = new();
        public static List<Overlay> Overlays = new();
        public static Toolbar Bar;
        public static StylePanel Panel;
        public static SettingsWindow Prefs;
        public static Halo HaloWin;
        public static Tool Tool = Tool.Cursor;
        static Tool lastTool = Tool.Pen, beforeEraser = Tool.Pen;
        public static bool Ghost, Spot, InkHidden, Capturing;
        public static event Action Refreshed;
        static Forms.NotifyIcon tray;
        static Native.WinEventProc fgProc;
        static DispatcherTimer saver;
        static bool ticking;
        public static readonly HashSet<Ink> Dirty = new();
        static readonly JsonSerializerOptions J = new() { IncludeFields = true };

        public static void Start()
        {
            S = Settings.Load();
            saver = new DispatcherTimer(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, (_, _) => { saver.Stop(); S.Save(); }, Application.Current.Dispatcher); saver.Stop();
            Doc.Shown += i => { foreach (var o in Overlays) o.Layer.Put(i); Modes(); };
            Doc.Hidden += i => { foreach (var o in Overlays) o.Layer.Remove(i); Modes(); };
            Doc.Changed += () => Refresh();
            BuildOverlays();
            Hotkeys.Init();
            Bar = new Toolbar(); Bar.Show();
            BuildTray();
            Raise();
            if (S.Halo) ApplyHalo();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(() => { BuildOverlays(); Bar.KeepOnScreen(); Raise(); });
            fgProc = (_, _, _, _, _, _, _) => Application.Current?.Dispatcher.BeginInvoke(Raise);
            Native.SetWinEventHook(3, 3, IntPtr.Zero, fgProc, 0, 0, 0);
            Refresh();
            if (Hotkeys.Conflicts.Count > 0) Toast((Hotkeys.Conflicts.Count == 1 ? "Another app is using the hotkey for " : "Other apps are using the hotkeys for ") + string.Join(", ", Hotkeys.Conflicts) + ". Change them in Settings.", 5);
        }

        static void BuildOverlays()
        {
            var old = Overlays; Overlays = new();
            foreach (var s in Forms.Screen.AllScreens)
            {
                var o = new Overlay(s.Bounds); var was = old.FirstOrDefault(x => x.Area == o.Area);
                if (was != null) { o.Board = was.Board; o.PageNo = was.PageNo; }
                Overlays.Add(o); o.Init();
            }
            foreach (var o in old) o.Close();
            Modes();
        }

        public static void Raise()
        {
            if (Capturing) return;
            foreach (var o in Overlays) Native.Top(o);
            Native.Top(Bar); Native.Top(Panel); Native.Top(Prefs); Native.Top(HaloWin);
        }
        public static void Refresh() => Refreshed?.Invoke();
        public static void SaveSoon() { saver.Stop(); saver.Start(); }
        public static void Modes() { foreach (var o in Overlays) o.UpdateMode(); }
        public static Overlay At(Point p) => Overlays.FirstOrDefault(o => o.Area.Contains(p)) ?? Overlays[0];
        public static Overlay Here => At(Native.Cursor);
        static List<string> Pages => Overlays.Select(o => o.Page).Distinct().ToList();

        // ---- tools and style
        public static void SetTool(Tool t)
        {
            foreach (var o in Overlays) o.EndAll();
            if (t is not (Tool.Cursor or Tool.Eraser)) beforeEraser = t;
            if (t != Tool.Cursor) { lastTool = t; if (InkHidden) InkHidden = false; }
            Tool = t;
            if (S.ColorPerTool && UsesColor(t)) S.Color = S.Style(t).Color;
            Modes(); Refresh(); Raise();
        }
        public static bool UsesColor(Tool t) => t is not (Tool.Cursor or Tool.Eraser or Tool.Move);
        // Eraser on the first press, back to whatever drawing tool was in use on the next.
        public static void ToggleEraser() { SetTool(Tool == Tool.Eraser ? beforeEraser : Tool.Eraser); Toast(Actions.All.First(a => a.Id == "tool." + Tool).Label); }
        public static void ToggleCursor() { SetTool(Tool == Tool.Cursor ? lastTool : Tool.Cursor); Toast(Tool == Tool.Cursor ? "Cursor" : Actions.All.First(a => a.Id == "tool." + Tool).Label); }
        // The tool whose size and opacity the sliders edit.
        public static Tool StyleTool => Tool is Tool.Cursor or Tool.Move ? lastTool == Tool.Move ? Tool.Pen : lastTool : Tool;
        public static ToolStyle Style => S.Style(StyleTool);
        public static void SetColor(Color c)
        {
            S.Color = Col.Hex(c); if (UsesColor(StyleTool)) Style.Color = S.Color;
            if (Tool == Tool.Eraser) SetTool(Tool.Pen);
            Styled();
        }
        public static void Remember(string hex) { S.Recent.Remove(hex); S.Recent.Insert(0, hex); if (S.Recent.Count > 12) S.Recent.RemoveAt(12); SaveSoon(); }
        public static void Styled() { foreach (var o in Overlays) { o.UpdateCursor(); o.RestyleText(); } SaveSoon(); Refresh(); }
        public static void Nudge(int dir)
        {
            var (mn, mx) = Settings.Range(StyleTool); var s = Style;
            s.Size = Math.Round(Math.Clamp(s.Size + dir * Math.Max(1, s.Size * .12), mn, mx)); Styled(); Toast(s.Size + " px");
        }
        public static string InkColor(Tool t) { var c = Col.Parse(S.Color); return Col.Alpha(c, S.Style(t).Opacity).ToString(); }

        // ---- actions
        public static void Undo() { foreach (var o in Overlays) o.EndAll(); Doc.Undo(Pages); }
        public static void Redo() { foreach (var o in Overlays) o.EndAll(); Doc.Redo(Pages); }
        public static bool CanUndo => Doc.CanUndo(Pages); public static bool CanRedo => Doc.CanRedo(Pages);
        public static void Clear() { foreach (var o in Overlays) o.EndAll(); foreach (var p in Pages) Doc.Clear(p); }
        public static void ToggleInk() { InkHidden = !InkHidden; if (InkHidden && Tool != Tool.Cursor) SetTool(Tool.Cursor); Modes(); Refresh(); Toast(InkHidden ? "Ink hidden" : "Ink shown"); }

        static Tool? beforeBoard;
        public static void ToggleBoard(string kind)
        {
            foreach (var o in Overlays) o.EndAll();
            var here = Here; bool on = here.Board != kind;
            foreach (var o in S.BoardAllMonitors ? Overlays : new List<Overlay> { here }) { o.Board = on ? kind : null; o.Repage(); }
            if (on) { if (beforeBoard == null) beforeBoard = Tool; if (Tool == Tool.Cursor) SetTool(lastTool); }
            else if (Overlays.All(o => o.Board == null) && beforeBoard is Tool b) { beforeBoard = null; if (b == Tool.Cursor) SetTool(b); }
            Modes(); Refresh(); Raise();
        }
        public static void Page(int d)
        {
            var o = Here.Board != null ? Here : Overlays.FirstOrDefault(x => x.Board != null); if (o == null) return;
            foreach (var x in Overlays) x.EndAll();
            int n = Math.Max(1, o.PageNo + d);
            foreach (var x in Overlays) if (x == o || S.BoardAllMonitors && x.Board != null) { x.PageNo = n; x.Repage(); }
            Modes(); Refresh(); Toast("Page " + n);
        }
        public static void ToggleFade() { S.Fading = !S.Fading; SaveSoon(); Refresh(); Toast(S.Fading ? "Fading ink on" : "Fading ink off"); }
        public static void ToggleHalo() { S.Halo = !S.Halo; ApplyHalo(); SaveSoon(); Refresh(); }
        public static void ApplyHalo()
        {
            if (S.Halo) { HaloWin ??= new Halo(); HaloWin.Show(); HaloWin.Restyle(); Raise(); Tick(); } else HaloWin?.Hide();
        }
        public static void ToggleSpot() { Spot = !Spot; Modes(); foreach (var o in Overlays) o.DrawSpot(); Refresh(); Raise(); Tick(); }
        public static void ToggleGhost()
        {
            Ghost = !Ghost; CloseStyle();
            if (Ghost) { Bar.Hide(); var k = Actions.Key("ghost"); Toast(k == "" || !Hotkeys.Works("ghost") ? "Ghost mode — bring the toolbar back from the tray icon" : $"Ghost mode — {k} brings the toolbar back", 3); }
            else { Bar.Show(); Raise(); }
            Refresh();
        }
        public static void ToggleStyle() { if (Panel != null) CloseStyle(); else { Panel = new StylePanel(); Panel.Open(); } Refresh(); }
        public static void CloseStyle() { var p = Panel; Panel = null; p?.Close(); if (p != null) Refresh(); }
        public static void OpenSettings()
        {
            if (Prefs != null) { Prefs.Activate(); return; }
            CloseStyle(); if (Tool != Tool.Cursor) SetTool(Tool.Cursor);
            Prefs = new SettingsWindow(); Prefs.Closed += (_, _) => { Prefs = null; Hotkeys.Apply(); S.Save(); }; Prefs.Show(); Prefs.Activate(); Raise();
        }
        public static bool Quit()
        {
            if (Doc.Items.Any(i => !i.Fades && i.Kind != Tool.Laser))
            {
                SetTool(Tool.Cursor); const string q = "Quit Spectra Pen? Your drawing will be lost unless you save it first."; const string t = "Spectra Pen";
                var r = Bar.IsVisible ? MessageBox.Show(Bar, q, t, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) : MessageBox.Show(q, t, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel, MessageBoxOptions.DefaultDesktopOnly);
                if (r != MessageBoxResult.OK) return false;
            }
            S.Save(); if (tray != null) tray.Visible = false; Application.Current.Shutdown(); return true;
        }
        public static void Toast(string text, double secs = 1.1) { if (S.ShowToasts) SpectraPen.Toast.Pop(text, secs); }

        // ---- drawings on disk
        class DrawingFile { public int Version = 1; public List<Ink> Marks; }
        public static void SaveDrawing()
        {
            SetTool(Tool.Cursor); var pages = Pages; var marks = Doc.Items.Where(i => i.Kind != Tool.Laser).ToList();
            if (marks.Count == 0) { Toast("Nothing to save yet"); return; }
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "Spectra Pen drawing (*.spectra)|*.spectra|Transparent image of this monitor (*.png)|*.png", FileName = "Drawing " + DateTime.Now.ToString("yyyy-MM-dd HH.mm") };
            if (Dialog(d) != true) return;
            try
            {
                if (d.FilterIndex == 2) Capture.WritePng(Here.RenderInk(), d.FileName); else File.WriteAllText(d.FileName, JsonSerializer.Serialize(new DrawingFile { Marks = marks }, J));
                Toast("Drawing saved");
            }
            catch (Exception ex) { Toast("Couldn't save: " + ex.Message, 4); }
        }
        public static void OpenDrawing()
        {
            SetTool(Tool.Cursor); var d = new Microsoft.Win32.OpenFileDialog { Filter = "Spectra Pen drawing (*.spectra)|*.spectra" };
            if (Dialog(d) != true) return;
            try { Load(File.ReadAllText(d.FileName)); Toast("Drawing opened"); } catch { Toast("That file isn't a Spectra Pen drawing", 4); }
        }
        static bool? Dialog(Microsoft.Win32.FileDialog d) => Prefs != null ? d.ShowDialog(Prefs) : Bar.IsVisible ? d.ShowDialog(Bar) : d.ShowDialog();
        public static void Load(string json)
        {
            var f = JsonSerializer.Deserialize<DrawingFile>(json, J); if (f?.Marks == null) throw new InvalidDataException();
            foreach (var g in f.Marks.Where(m => m.Pts?.Count > 0).GroupBy(m => m.Page)) Doc.Apply(new Edit { Page = g.Key, Added = g.ToList() });
            // Bring back the board the drawing was made on, or its marks would load out of sight.
            var first = Doc.Items.LastOrDefault(); if (first == null || Pages.Contains(first.Page) || !first.Page.Contains(':')) return;
            var o = At(first.Pts[0].Pt); var b = first.Page.Split(':'); o.Board = b[0]; o.PageNo = int.TryParse(b[1], out var n) ? n : 1; o.Repage(); Modes(); Refresh(); Raise();
        }

        // ---- per-frame work, only running while something is moving
        public static void Tick() { if (!ticking) { ticking = true; CompositionTarget.Rendering += Frame; } }
        static void Frame(object _, EventArgs __)
        {
            bool more = false; var now = DateTime.Now;
            foreach (var i in Doc.Items.Where(i => i.Kind == Tool.Laser).ToList())
            {
                more = true; int n = 0; while (n < i.Times.Count && (now - i.Times[n]).TotalSeconds > S.LaserTime) n++;
                if (i.Done == DateTime.MaxValue) n = Math.Min(n, i.Pts.Count - 1);
                if (n == 0) continue;
                i.Pts.RemoveRange(0, n); i.Times.RemoveRange(0, n); i.Touch();
                if (i.Pts.Count == 0) Doc.Forget(i); else Dirty.Add(i);
            }
            foreach (var i in Doc.Items.Where(i => i.Fades && i.Done != DateTime.MaxValue).ToList())
            {
                more = true; double t = (now - i.Done).TotalSeconds - S.FadeDelay;
                if (t >= S.FadeTime) Doc.Forget(i); else if (t > 0) foreach (var o in Overlays) o.Layer.Fade(i, 1 - t / S.FadeTime);
            }
            foreach (var o in Overlays) o.Rub();
            foreach (var i in Dirty) foreach (var o in Overlays) o.Layer.Put(i);
            Dirty.Clear();
            if (S.Halo) { more = true; HaloWin?.Follow(); }
            if (Spot) { more = true; foreach (var o in Overlays) o.DrawSpot(); }
            if (Overlays.Any(o => o.Busy)) more = true;
            if (!more) { ticking = false; CompositionTarget.Rendering -= Frame; }
        }

        static void BuildTray()
        {
            var menu = new Forms.ContextMenuStrip();
            void M(string t, Action a) => menu.Items.Add(t, null, (_, _) => a());
            M("Show or hide toolbar", ToggleGhost); M("Cursor (stop drawing)", () => SetTool(Tool.Cursor)); M("Clear screen", Clear);
            menu.Items.Add(new Forms.ToolStripSeparator());
            M("Open drawing…", OpenDrawing); M("Save drawing…", SaveDrawing); M("Settings", OpenSettings);
            menu.Items.Add(new Forms.ToolStripSeparator()); M("Quit Spectra Pen", () => Quit());
            using var st = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
            tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(st), Text = "Spectra Pen", Visible = true, ContextMenuStrip = menu };
            tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) { if (Ghost) ToggleGhost(); else { Bar.KeepOnScreen(); Raise(); } } };
        }
    }

    static class Hotkeys
    {
        static HwndSource src; static readonly Dictionary<int, Act> map = new(); static readonly HashSet<string> failed = new();
        public static void Init()
        {
            src = new HwndSource(new HwndSourceParameters("SpectraPenHotkeys") { Width = 0, Height = 0, ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            src.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (m == 0x312 && map.TryGetValue(w.ToInt32(), out var a)) { handled = true; if (!Core.Capturing) Application.Current.Dispatcher.BeginInvoke(a.Run); }
                return IntPtr.Zero;
            });
            Apply();
        }
        public static void Suspend() { foreach (var id in map.Keys) Native.UnregisterHotKey(src.Handle, id); map.Clear(); }
        public static void Apply()
        {
            Suspend(); failed.Clear(); if (!Core.S.HotkeysOn) return; int n = 1;
            foreach (var a in Actions.All)
            {
                if (!Core.S.Hotkeys.TryGetValue(a.Id, out var k) || !Parse(k, out uint mods, out uint vk)) continue;
                bool repeat = a.Id is "bigger" or "smaller" or "undo" or "redo";
                if (Native.RegisterHotKey(src.Handle, n, mods | (repeat ? 0u : 0x4000u), vk)) map[n++] = a; else failed.Add(a.Id);
            }
        }
        public static bool Works(string id) => Core.S.HotkeysOn && !failed.Contains(id);
        public static List<string> Conflicts => Actions.All.Where(a => failed.Contains(a.Id)).Select(a => a.Label).ToList();
        public static bool Failed(string id) => failed.Contains(id);
        static bool Parse(string s, out uint mods, out uint vk)
        {
            mods = vk = 0; if (string.IsNullOrWhiteSpace(s)) return false;
            var p = s.Split('+');
            foreach (var m in p.Take(p.Length - 1)) mods |= m switch { "Alt" => 1u, "Ctrl" => 2u, "Shift" => 4u, "Win" => 8u, _ => 0u };
            if (!Enum.TryParse<System.Windows.Input.Key>(p[^1], out var k)) return false;
            vk = (uint)System.Windows.Input.KeyInterop.VirtualKeyFromKey(k); return vk != 0;
        }
        public static string Pretty(string s)
        {
            if (string.IsNullOrEmpty(s)) return ""; var p = s.Split('+'); var k = p[^1];
            if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) k = k[1..];
            k = k switch { "Oem3" => "`", "OemPlus" => "=", "OemMinus" => "-", "OemComma" => ",", "OemPeriod" => ".", "Next" or "PageDown" => "PgDn", "Prior" or "PageUp" => "PgUp", "Oem1" => ";", "OemQuestion" => "/", "OemOpenBrackets" => "[", "Oem6" => "]", "Oem5" => "\\", "OemQuotes" => "'", "Return" => "Enter", _ => k };
            p[^1] = k; return string.Join("+", p);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // The uninstaller calls this so no "start with Windows" entry is left pointing at a missing file.
            if (args.Contains("/uninstall-cleanup")) { try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true); if (k?.GetValue("SpectraPen") is string v && v.Trim('"').Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) k.DeleteValue("SpectraPen", false); } catch { } return; }
            using var mx = new Mutex(true, "SpectraPen.SingleInstance", out bool first);
            using var show = new EventWaitHandle(false, EventResetMode.AutoReset, "SpectraPen.Show");
            if (!first) { show.Set(); return; }
            using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "SpectraPen.Quit"); using var stay = new EventWaitHandle(false, EventResetMode.AutoReset, "SpectraPen.Stay");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Theme.xaml") });
            app.DispatcherUnhandledException += (_, e) =>
            {
                try { Directory.CreateDirectory(Settings.Dir); File.AppendAllText(Path.Combine(Settings.Dir, "errors.log"), DateTime.Now + "\n" + e.Exception + "\n\n"); } catch { }
                e.Handled = true;
            };
            // Launching a second copy brings the first one's toolbar back.
            ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.BeginInvoke(() => { if (Core.Ghost) Core.ToggleGhost(); Core.Bar?.KeepOnScreen(); Core.Raise(); }), null, -1, false);
            // Setup asks before replacing files. Quit still checks about an unsaved drawing.
            ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(() => { if (!Core.Quit()) stay.Set(); }), null, -1, false);
            app.Startup += (_, _) => { try { Core.Start(); } catch (Exception ex) { MessageBox.Show(ex.ToString(), "Spectra Pen couldn't start"); app.Shutdown(1); } };
            app.Run();
        }
    }
}
