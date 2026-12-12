using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using FpsCounter.Overlay;
using FpsCounter.Settings;

namespace FpsCounter.Tests;

/// <summary>Abre o mostrador de verdade (sem dados) e confere estilos e posição em pixels físicos.</summary>
public class OverlayWindowTests
{
    [Theory]
    [InlineData(Corner.TopLeft)]
    [InlineData(Corner.TopRight)]
    [InlineData(Corner.BottomLeft)]
    [InlineData(Corner.BottomRight)]
    [InlineData((Corner)99)] // valor indefinido → TopLeft
    public void Places_window_in_corner_of_primary_monitor_and_never_takes_focus(Corner corner)
    {
        RunSta(() =>
        {
            var w = new OverlayWindow();
            try
            {
                w.ApplySettings(new AppSettings { Position = corner });
                w.Show();
                w.PlaceOnMonitorOf(IntPtr.Zero);

                IntPtr hwnd = new WindowInteropHelper(w).Handle;
                int ex = GetWindowLong(hwnd, -20);
                const int required = 0x20 | 0x80000 | 0x80 | 0x08000000; // TRANSPARENT|LAYERED|TOOLWINDOW|NOACTIVATE
                Assert.Equal(required, ex & required);
                Assert.False(w.IsActive);

                IntPtr mon = MonitorFromPoint(default, 1);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                Assert.True(GetMonitorInfo(mon, ref mi));
                Assert.True(GetWindowRect(hwnd, out RECT r));
                RECT m = mi.rcMonitor;

                (int x, int y) = corner switch
                {
                    Corner.TopRight => (m.Right - 16 - (r.Right - r.Left), m.Top + 16),
                    Corner.BottomLeft => (m.Left + 16, m.Bottom - 16 - (r.Bottom - r.Top)),
                    Corner.BottomRight => (m.Right - 16 - (r.Right - r.Left), m.Bottom - 16 - (r.Bottom - r.Top)),
                    _ => (m.Left + 16, m.Top + 16),
                };
                Assert.Equal((x, y), (r.Left, r.Top));
            }
            finally
            {
                w.Close();
            }
        });
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        error?.Throw();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO mi);
}
