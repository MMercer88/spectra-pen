using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;

namespace SpectraPen
{
    public enum Tool { Cursor, Pen, Highlighter, Eraser, Line, Arrow, Rect, Ellipse, Text, Step, Laser, Move }

    public class ToolStyle { public double Size = 6, Opacity = 1; public string Color = "#FF2D55"; }

    public class Settings
    {
        public Dictionary<string, ToolStyle> Styles = new();
        public string Color = "#FF2D55";
        public bool ColorPerTool = false;
        public List<string> Quick = new();
        public List<string> Recent = new();

        public bool Pressure = true, RightClickCursor = true, WheelSize = true, ShowToasts = true;
        // What each stylus part and mouse button does: "none", or any action id such as "tool.Eraser" or "undo".
        // "tip" ignores the eraser signal, because some drivers get stuck sending it for the drawing tip.
        public string EraserSignal = "tip", StylusButton = "tool.Pen", RightClick = "tool.Cursor", MiddleClick = "eraserToggle";
        public int Version = 0;
        public bool ButtonsHold = false;
        public bool PartialErase = true, ChiselTip = true;
        public string Fill = "none", Dash = "solid", Heads = "one";
        public bool Rounded = false;
        public string Font = "Segoe UI"; public bool Bold = true, Italic = false, TextPlate = false;

        public bool Fading = false; public double FadeDelay = 2.5, FadeTime = 0.8, LaserTime = 0.9;

        public bool Halo = false, HaloClicks = true, HaloRing = false;
        public string HaloColor = "#FFD60A", ClickColor = "#FF3B30", RightClickColor = "#0A84FF";
        public double HaloSize = 90, HaloOpacity = 0.45;
        public double SpotSize = 320, SpotDim = 0.65;

        public string WhiteColor = "#FFFFFF", BlackColor = "#15181B", Pattern = "none";
        public bool BoardAllMonitors = false;

        public string ShotFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Spectra Pen");
        public string AfterShot = "ask";

        public bool Horizontal = false, Collapsed = false, HideFromCapture = false;
        public double BarScale = 1, BarX = double.NaN, BarY = double.NaN;
        public bool HotkeysOn = true;
        public Dictionary<string, string> Hotkeys = new();

        public static readonly string[] DefaultQuick =
        {
            "#FFFFFF","#C7C7CC","#6E6E73","#000000",
            "#FF2D55","#FF3B30","#FF6B22","#FF9500",
            "#FFCC00","#FFF04D","#C6F432","#7ED321",
            "#34C759","#00A86B","#00C7BE","#32D7F0",
            "#0A84FF","#1D4ED8","#5E5CE6","#8E44FF",
            "#BF5AF2","#FF4FD8","#FFA6C9","#A2673B",
        };
        static readonly JsonSerializerOptions J = new() { IncludeFields = true, WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
        public static string Dir => Environment.GetEnvironmentVariable("SPECTRAPEN_DATA")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpectraPen");
        static string FilePath => Path.Combine(Dir, "settings.json");

        public static Settings Load()
        {
            Settings s = null;
            try { if (File.Exists(FilePath)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), J); }
            catch { try { File.Copy(FilePath, FilePath + ".bad", true); } catch { } }
            s ??= new Settings();
            void D(Tool t, double size, double op = 1) { if (!s.Styles.ContainsKey(t.ToString())) s.Styles[t.ToString()] = new ToolStyle { Size = size, Opacity = op }; }
            D(Tool.Cursor, 6); D(Tool.Pen, 6); D(Tool.Highlighter, 32, .4); D(Tool.Eraser, 40); D(Tool.Line, 6); D(Tool.Arrow, 8);
            D(Tool.Rect, 6); D(Tool.Ellipse, 6); D(Tool.Text, 36); D(Tool.Step, 24); D(Tool.Laser, 10); D(Tool.Move, 6);
            for (int i = s.Quick.Count; i < 24; i++) s.Quick.Add(DefaultQuick[i]);
            if (s.Version < 1) { s.Version = 1; if (s.MiddleClick == "tool.Eraser") s.MiddleClick = "eraserToggle"; }
            if (s.Version < 2) { s.Version = 2; s.PartialErase = true; }
            if (!s.RightClickCursor) { s.RightClickCursor = true; s.RightClick = "none"; }
            foreach (var a in Actions.All) if (!s.Hotkeys.ContainsKey(a.Id)) s.Hotkeys[a.Id] = a.Default;
            return s;
        }
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(this, J));
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }
        public ToolStyle Style(Tool t) => Styles[t.ToString()];
        public static (double min, double max) Range(Tool t) => t switch
        {
            Tool.Highlighter => (4, 160), Tool.Eraser => (6, 250), Tool.Text => (10, 300), Tool.Step => (12, 120), _ => (1, 100)
        };
    }

    static class Col
    {
        public static Color Parse(string s, Color? fallback = null)
        {
            try { return (Color)ColorConverter.ConvertFromString(s); } catch { return fallback ?? Colors.Red; }
        }
        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        public static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static SolidColorBrush Brush(string s) => Brush(Parse(s));
        public static Color Alpha(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);
        public static Color Contrast(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 150 ? Color.FromRgb(16, 17, 20) : Colors.White;
        public static Color FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
            switch ((int)(h / 60)) { case 0: r = c; g = x; break; case 1: r = x; g = c; break; case 2: g = c; b = x; break; case 3: g = x; b = c; break; case 4: r = x; b = c; break; default: r = c; b = x; break; }
            byte B(double z) => (byte)Math.Round((z + m) * 255);
            return Color.FromRgb(B(r), B(g), B(b));
        }
        public static (double h, double s, double v) ToHsv(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn, h = 0;
            if (d > 0) h = mx == r ? 60 * ((g - b) / d) : mx == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
            return (h < 0 ? h + 360 : h, mx == 0 ? 0 : d / mx, mx);
        }
    }
}
