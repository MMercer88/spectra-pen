using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SpectraPen
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool fIcon; public int xHot, yHot; public IntPtr mask, color; }

        [StructLayout(LayoutKind.Sequential)] struct POINTER_INFO { public uint type, id, frame, flags; public IntPtr dev, hwnd; public POINT px, hm, pxRaw, hmRaw; public uint time, history; public int input; public uint keys; public ulong perf; public int change; }
        [StructLayout(LayoutKind.Sequential)] struct POINTER_PEN_INFO { public POINTER_INFO p; public uint penFlags, penMask, pressure, rotation; public int tiltX, tiltY; }
        [DllImport("user32.dll")] static extern bool GetPointerType(uint id, out uint type);
        [DllImport("user32.dll")] static extern bool GetPointerInfoHistory(uint id, ref uint n, [In, Out] POINTER_INFO[] a);
        [DllImport("user32.dll")] static extern bool GetPointerPenInfoHistory(uint id, ref uint n, [In, Out] POINTER_PEN_INFO[] a);
        public struct PointerSample { public Point At; public float Pressure; public bool Contact, Eraser, Barrel; }
        // Every sample since the last message, oldest first.
        public static System.Collections.Generic.List<PointerSample> PointerHistory(uint id, out bool pen)
        {
            var l = new System.Collections.Generic.List<PointerSample>(); GetPointerType(id, out var t); pen = t == 3; uint n = 128;
            if (pen)
            {
                var a = new POINTER_PEN_INFO[n]; if (!GetPointerPenInfoHistory(id, ref n, a)) return l;
                for (int i = (int)Math.Min(n, 128) - 1; i >= 0; i--) { var q = a[i]; l.Add(new PointerSample { At = new Point(q.p.px.X, q.p.px.Y), Pressure = (q.penMask & 1) != 0 ? q.pressure / 1024f : .5f, Contact = (q.p.flags & 4) != 0, Eraser = (q.penFlags & 6) != 0, Barrel = (q.penFlags & 1) != 0 }); }
            }
            else
            {
                var a = new POINTER_INFO[n]; if (!GetPointerInfoHistory(id, ref n, a)) return l;
                for (int i = (int)Math.Min(n, 128) - 1; i >= 0; i--) l.Add(new PointerSample { At = new Point(a[i].px.X, a[i].px.Y), Pressure = .5f, Contact = (a[i].flags & 4) != 0 });
            }
            return l;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc p, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const uint NOSIZE = 1, NOMOVE = 2, NOACTIVATE = 0x10, NOOWNERZ = 0x200;

        public static IntPtr Handle(Window w) => new WindowInteropHelper(w).Handle;
        public static void Ex(Window w, int bits, bool on)
        {
            var h = Handle(w); if (h == IntPtr.Zero) return;
            long v = GetLong(h, -20).ToInt64(), n = on ? v | (uint)bits : v & ~(long)(uint)bits;
            if (n != v) SetLong(h, -20, new IntPtr(n));
        }
        // Clicking the window never takes keyboard focus away from the app underneath.
        public static void NoActivate(Window w)
        {
            Ex(w, WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, true);
            HwndSource.FromHwnd(Handle(w)).AddHook((IntPtr h, int m, IntPtr wp, IntPtr lp, ref bool handled) =>
            {
                if (m == 0x21) { handled = true; return new IntPtr(3); }
                return IntPtr.Zero;
            });
        }
        public static void Place(Window w, int x, int y, int cx, int cy) => SetWindowPos(Handle(w), IntPtr.Zero, x, y, cx, cy, NOACTIVATE | 4);
        public static void Move(Window w, int x, int y) => SetWindowPos(Handle(w), IntPtr.Zero, x, y, 0, 0, NOACTIVATE | NOSIZE | 4);
        public static void Top(Window w)
        {
            if (w == null || !w.IsVisible) return;
            SetWindowPos(Handle(w), new IntPtr(-1), 0, 0, 0, 0, NOACTIVATE | NOSIZE | NOMOVE);
        }
        public static Point Cursor { get { GetCursorPos(out var p); return new Point(p.X, p.Y); } }
        public static Rect Bounds(Window w) { GetWindowRect(Handle(w), out var r); return new Rect(r.L, r.T, Math.Max(0, r.R - r.L), Math.Max(0, r.B - r.T)); }
        public static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
        public static bool Shift => Down(0x10);
        public static bool Ctrl => Down(0x11);

        class CursorHandle : SafeHandle
        {
            public CursorHandle(IntPtr h) : base(IntPtr.Zero, true) { SetHandle(h); }
            public override bool IsInvalid => handle == IntPtr.Zero;
            protected override bool ReleaseHandle() => DestroyCursor(handle);
        }
        public static System.Windows.Input.Cursor MakeCursor(System.Drawing.Bitmap b, int hx, int hy)
        {
            var i = new ICONINFO { fIcon = false, xHot = hx, yHot = hy };
            using var mask = new System.Drawing.Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format1bppIndexed);
            i.color = b.GetHbitmap(System.Drawing.Color.FromArgb(0)); i.mask = mask.GetHbitmap();
            var h = CreateIconIndirect(ref i);
            DeleteObject(i.color); DeleteObject(i.mask);
            return h == IntPtr.Zero ? System.Windows.Input.Cursors.Cross : CursorInteropHelper.Create(new CursorHandle(h));
        }
    }
}
