// Asks an open Spectra Pen to close before its files are replaced or removed. Exit code 1 means the person chose to keep it open.
using System; using System.Diagnostics; using System.Threading; using System.Windows.Forms;
static class CloseApp
{
    static bool Open() { Mutex m; if (!Mutex.TryOpenExisting("SpectraPen.SingleInstance", out m)) return false; m.Dispose(); return true; }
    [STAThread] static int Main()
    {
        while (Open())
        {
            EventWaitHandle quit, stay;
            if (!EventWaitHandle.TryOpenExisting("SpectraPen.Quit", out quit)) return 0; // a copy too old to ask
            stay = new EventWaitHandle(false, EventResetMode.AutoReset, "SpectraPen.Stay"); stay.Reset(); quit.Set(); quit.Dispose();
            var t = Stopwatch.StartNew(); bool no = false;
            while (Open() && !(no = stay.WaitOne(100)) && t.Elapsed.TotalMinutes < 5) { }
            if (!Open()) { foreach (var p in Process.GetProcessesByName("SpectraPen")) try { p.WaitForExit(3000); } catch { } Thread.Sleep(300); return 0; }
            if (MessageBox.Show("Spectra Pen is still open. Save your drawing if you want to keep it, then try again.", "Spectra Pen Setup", MessageBoxButtons.RetryCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly) != DialogResult.Retry) return 1;
        }
        return 0;
    }
}
