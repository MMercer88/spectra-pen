using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace SpectraPen
{
    public struct P { public double X, Y; public float F; public P(double x, double y, float f = .5f) { X = x; Y = y; F = f; } [System.Text.Json.Serialization.JsonIgnore] public Point Pt => new(X, Y); }

    // One sweep of the eraser: a round tip of diameter D dragged from A to B.
    public struct Cut
    {
        public double X1, Y1, X2, Y2, D;
        public Cut(Point a, Point b, double d) { X1 = a.X; Y1 = a.Y; X2 = b.X; Y2 = b.Y; D = d; }
        public Cut Moved(Vector v) => new(new Point(X1 + v.X, Y1 + v.Y), new Point(X2 + v.X, Y2 + v.Y), D);
        public Geometry Area()
        {
            var a = new Point(X1, Y1); var b = new Point(X2, Y2); Geometry g = (b - a).Length < .5 ? new EllipseGeometry(b, D / 2, D / 2)
                : new LineGeometry(a, b).GetWidenedPathGeometry(new Pen(Brushes.Black, D) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
            g.Freeze(); return g;
        }
        // Joins in pairs, so many sweeps stay quick.
        public static Geometry Join(IEnumerable<Cut> cuts)
        {
            var a = cuts.Select(x => x.Area()).ToList();
            while (a.Count > 1) { var n = new List<Geometry>(); for (int k = 0; k < a.Count; k += 2) n.Add(k + 1 < a.Count ? Geometry.Combine(a[k], a[k + 1], GeometryCombineMode.Union, null, .1, ToleranceType.Absolute) : a[k]); a = n; }
            return a[0];
        }
    }

    // One mark on screen. Coordinates are physical pixels across the whole desktop, so marks line up on every monitor.
    public class Ink
    {
        public Tool Kind;
        public List<P> Pts = new();
        public List<Cut> Cuts = new();
        public string Color = "#FFFF0000", Page = "screen", Fill = "none", Dash = "solid", Heads = "one", Text, Font = "Segoe UI";
        public double Size = 6;
        public bool Chisel, Rounded, Bold, Italic, Plate, Pressure = true;
        public int Number;

        internal bool Fades; internal DateTime Done = DateTime.MaxValue;
        internal List<DateTime> Times;
        Geometry body, hit; List<(Brush Fill, Geometry Shape)> parts;

        public void Touch() { body = null; hit = null; parts = null; }
        public Ink Clone() { var i = (Ink)MemberwiseClone(); i.Pts = new List<P>(Pts); i.Cuts = new List<Cut>(Cuts ?? new()); i.Touch(); return i; }
        // Takes another mark's shape, shifted by v. Finished cuts are shifted too instead of being worked out again.
        public void Follow(Ink from, Vector v)
        {
            Pts = from.Pts.Select(p => new P(p.X + v.X, p.Y + v.Y, p.F)).ToList(); Touch(); if (!from.HasCuts) return;
            Cuts = from.Cuts.Select(c => c.Moved(v)).ToList(); var by = new TranslateTransform(v.X, v.Y); by.Freeze();
            parts = from.Parts.Select(p => (p.Fill, Shifted(p.Shape, by))).ToList();
        }
        static Geometry Shifted(Geometry g, Transform by) { var s = new GeometryGroup { FillRule = FillRule.Nonzero, Children = { g }, Transform = by }; s.Freeze(); return s; }

        internal bool HasCuts => Cuts is { Count: > 0 };
        // Everything this mark paints, as plain filled shapes with the erased areas taken out.
        List<(Brush Fill, Geometry Shape)> Parts
        {
            get
            {
                if (parts != null) return parts;
                var l = new List<(Brush, Geometry)>(); var c = Col.Parse(Color); var br = Col.Brush(c);
                if (Kind is Tool.Rect or Tool.Ellipse && Fill != "none") l.Add((Fill == "solid" ? br : Col.Brush(Col.Alpha(c, c.A / 255.0 * .25)), Geometry.Combine(ShapeGeo(), Body, GeometryCombineMode.Exclude, null)));
                if (Kind == Tool.Text && Plate) { var r = TextRect; r.Inflate(Size * .3, Size * .12); l.Add((Col.Brush(Col.Contrast(c)), new RectangleGeometry(r, Size * .2, Size * .2))); }
                l.Add((br, Body));
                if (Kind == Tool.Step) { var ft = NumberText(); l.Add((Col.Brush(Col.Contrast(c)), ft.BuildGeometry(NumberAt(ft)))); }
                parts = l;
                if (HasCuts) Remove(Cut.Join(Cuts));
                return parts;
            }
        }
        void Remove(Geometry area)
        {
            for (int k = 0; k < parts.Count; k++) if (parts[k].Shape.Bounds.IntersectsWith(area.Bounds)) { var g = Geometry.Combine(parts[k].Shape, area, GeometryCombineMode.Exclude, null, .1, ToleranceType.Absolute); g.Freeze(); parts[k] = (parts[k].Fill, g); }
        }
        static bool Meets(Geometry g, Geometry probe) => g.Bounds.IntersectsWith(probe.Bounds) && g.FillContainsWithDetail(probe) is not (IntersectionDetail.Empty or IntersectionDetail.NotCalculated);
        public bool Paints(Geometry probe) => Parts.Any(p => Meets(p.Shape, probe));
        // Rubs out one sweep. Returns false once nothing visible is left.
        public bool Rub(List<Cut> c, Geometry area) { _ = Parts; Cuts.AddRange(c); Remove(area); return parts.Any(p => !p.Shape.IsEmpty() && p.Shape.GetArea() > 2); }
        FormattedText NumberText() { var ft = Ft(Number.ToString(), Size * (Number > 99 ? .8 : 1.15), true, false, "Segoe UI"); ft.SetForegroundBrush(Col.Brush(Col.Contrast(Col.Parse(Color)))); return ft; }
        Point NumberAt(FormattedText ft) => new(Pts[0].X - ft.Width / 2, Pts[0].Y - ft.Height / 2);

        public Stroke ToStroke(double scale = 1)
        {
            var da = new DrawingAttributes
            {
                Width = Math.Max(.5, Size * scale * (Chisel && Kind == Tool.Highlighter ? .35 : 1)), Height = Math.Max(.5, Size * scale),
                StylusTip = Chisel && Kind == Tool.Highlighter ? StylusTip.Rectangle : StylusTip.Ellipse,
                FitToCurve = true, IgnorePressure = !Pressure || Kind != Tool.Pen
            };
            return new Stroke(new StylusPointCollection(Pts.Select(p => new StylusPoint(p.X, p.Y, Math.Clamp(p.F, 0f, 1f)))), da);
        }

        FormattedText Ft(string s, double size, bool bold, bool italic, string font)
        {
            var tf = new Typeface(new FontFamily(font), italic ? FontStyles.Italic : FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, Brushes.Black, 1);
        }
        Rect ShapeRect => new(Pts[0].Pt, Pts[^1].Pt);
        Geometry ShapeGeo()
        {
            var r = ShapeRect;
            if (Kind == Tool.Ellipse) return new EllipseGeometry(r);
            double c = Rounded ? Math.Min(Math.Min(r.Width, r.Height) * .2, 40) : 0;
            return new RectangleGeometry(r, c, c);
        }
        Pen MakePen()
        {
            var p = new Pen(Brushes.Black, Size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = Rounded || Kind != Tool.Rect ? PenLineJoin.Round : PenLineJoin.Miter, DashCap = PenLineCap.Round };
            if (Dash == "dash") p.DashStyle = new DashStyle(new double[] { 2.5, 2.5 }, 0);
            if (Dash == "dot") p.DashStyle = new DashStyle(new double[] { 0.01, 2.2 }, 0);
            return p;
        }
        static Geometry Head(Point tip, Vector dir, double len)
        {
            var n = new Vector(-dir.Y, dir.X) * len * .52; var b = tip - dir * len;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var c = g.Open()) { c.BeginFigure(tip, true, true); c.LineTo(b + n, false, false); c.LineTo(b - n, false, false); }
            return g;
        }
        [System.Text.Json.Serialization.JsonIgnore] public Geometry Body
        {
            get
            {
                if (body != null) return body;
                Geometry g = Geometry.Empty;
                if (Pts.Count > 0) switch (Kind)
                {
                    case Tool.Pen: case Tool.Highlighter: case Tool.Laser: g = ToStroke().GetGeometry(); break;
                    case Tool.Line: g = new LineGeometry(Pts[0].Pt, Pts[^1].Pt).GetWidenedPathGeometry(MakePen()); break;
                    case Tool.Arrow:
                        {
                            Point a = Pts[0].Pt, b = Pts[^1].Pt; var d = b - a; double L = d.Length; if (L < 1) break; d /= L;
                            double h = Math.Min(Math.Max(14, Size * 3.6), L * (Heads == "both" ? .5 : 1));
                            var parts = new List<Geometry> { Head(b, d, h) };
                            var s = a; if (Heads == "both") { parts.Add(Head(a, -d, h)); s = a + d * h * .8; }
                            if (L > h) parts.Add(new LineGeometry(s, b - d * h * .8).GetWidenedPathGeometry(MakePen()));
                            // A true union keeps translucent arrows one even tone.
                            g = parts.Aggregate((x, y) => Geometry.Combine(x, y, GeometryCombineMode.Union, null));
                            break;
                        }
                    case Tool.Rect: case Tool.Ellipse: g = ShapeGeo().GetWidenedPathGeometry(MakePen()); break;
                    case Tool.Text: g = Ft(Text ?? "", Size, Bold, Italic, Font).BuildGeometry(Pts[0].Pt); break;
                    case Tool.Step: g = new EllipseGeometry(Pts[0].Pt, Size, Size); break;
                }
                if (g.CanFreeze) g.Freeze();
                return body = g;
            }
        }
        [System.Text.Json.Serialization.JsonIgnore] public Rect TextRect { get { var f = Ft(string.IsNullOrEmpty(Text) ? " " : Text, Size, Bold, Italic, Font); return new Rect(Pts[0].X, Pts[0].Y, f.WidthIncludingTrailingWhitespace, f.Height); } }
        [System.Text.Json.Serialization.JsonIgnore] public Geometry Hit
        {
            get
            {
                if (hit != null) return hit;
                var g = Kind == Tool.Text ? new RectangleGeometry(TextRect) : Fill != "none" && Kind is Tool.Rect or Tool.Ellipse && Fill != "none" ? Geometry.Combine(Body, ShapeGeo(), GeometryCombineMode.Union, null) : Body;
                if (g.CanFreeze) g.Freeze();
                return hit = g;
            }
        }
        public bool Hits(Geometry probe) => HasCuts ? Paints(probe) : Meets(Hit, probe);

        [System.Text.Json.Serialization.JsonIgnore] public Rect Bounds
        {
            get
            {
                var b = Body.Bounds; if (Kind == Tool.Text) b.Union(TextRect);
                if (!b.IsEmpty) b.Inflate(Size * .5 + 4, Size * .5 + 4);
                return b;
            }
        }
        public void Draw(DrawingContext dc)
        {
            var c = Col.Parse(Color); var br = Col.Brush(c);
            if (Kind == Tool.Laser)
            {
                var glow = new Pen(Col.Brush(Col.Alpha(c, .28)), Size * .9) { LineJoin = PenLineJoin.Round }; glow.Freeze();
                dc.DrawGeometry(br, glow, Body);
                var core = Clone(); core.Size = Size * .35; dc.DrawGeometry(Brushes.White, null, core.Body); return;
            }
            if (HasCuts) { foreach (var p in Parts) dc.DrawGeometry(p.Fill, null, p.Shape); return; }
            if (Kind is Tool.Rect or Tool.Ellipse && Fill != "none")
            {
                if (Fill == "solid" && Dash == "solid") { dc.DrawGeometry(br, null, Hit); return; }
                // Fill only inside the outline so translucent colors don't double up.
                var inside = Dash == "solid" ? Geometry.Combine(ShapeGeo(), Body, GeometryCombineMode.Exclude, null) : ShapeGeo();
                dc.DrawGeometry(Fill == "solid" ? br : Col.Brush(Col.Alpha(c, c.A / 255.0 * .25)), null, inside);
            }
            if (Kind == Tool.Text && Plate)
            {
                var r = TextRect; r.Inflate(Size * .3, Size * .12);
                dc.DrawRoundedRectangle(Col.Brush(Col.Contrast(c)), null, r, Size * .2, Size * .2);
            }
            dc.DrawGeometry(br, null, Body);
            if (Kind == Tool.Step)
            {
                var ft = NumberText(); dc.DrawText(ft, NumberAt(ft));
            }
        }
    }

    public class Edit { public string Page; public List<Ink> Removed = new(), Added = new(); }

    public class Doc
    {
        public readonly List<Ink> Items = new();
        readonly List<Edit> undo = new(), redo = new();
        public event Action<Ink> Shown, Hidden;
        public event Action Changed;

        public void Show(Ink i, int at = -1) { if (Items.Contains(i)) return; if (at < 0 || at > Items.Count) Items.Add(i); else Items.Insert(at, i); Shown?.Invoke(i); }
        public void Hide(Ink i) { if (Items.Remove(i)) Hidden?.Invoke(i); }
        public void Forget(Ink i) { Hide(i); foreach (var e in undo.Concat(redo)) { e.Added.Remove(i); e.Removed.Remove(i); } Prune(); Changed?.Invoke(); }
        void Prune() { undo.RemoveAll(e => e.Added.Count + e.Removed.Count == 0); redo.RemoveAll(e => e.Added.Count + e.Removed.Count == 0); }
        // Records an edit whose result is already on screen.
        public void Record(Edit e)
        {
            if (e.Added.Count + e.Removed.Count == 0) return;
            redo.RemoveAll(r => r.Page == e.Page); undo.Add(e); if (undo.Count > 500) undo.RemoveAt(0);
            Changed?.Invoke();
        }
        public void Apply(Edit e) { foreach (var i in e.Removed) Hide(i); foreach (var i in e.Added) Show(i); Record(e); }
        public bool CanUndo(ICollection<string> pages) => undo.Any(e => pages.Contains(e.Page));
        public bool CanRedo(ICollection<string> pages) => redo.Any(e => pages.Contains(e.Page));
        public void Undo(ICollection<string> pages)
        {
            var e = undo.LastOrDefault(x => pages.Contains(x.Page)); if (e == null) return;
            undo.Remove(e); foreach (var i in e.Added) Hide(i); foreach (var i in e.Removed) { Restart(i); Show(i); }
            redo.Add(e); Changed?.Invoke();
        }
        public void Redo(ICollection<string> pages)
        {
            var e = redo.LastOrDefault(x => pages.Contains(x.Page)); if (e == null) return;
            redo.Remove(e); foreach (var i in e.Removed) Hide(i); foreach (var i in e.Added) { Restart(i); Show(i); }
            undo.Add(e); Changed?.Invoke();
        }
        static void Restart(Ink i) { if (i.Fades) i.Done = DateTime.Now; }
        public void Clear(string page)
        {
            var e = new Edit { Page = page, Removed = Items.Where(i => i.Page == page && i.Kind != Tool.Laser).ToList() };
            Apply(e);
        }
    }
}
