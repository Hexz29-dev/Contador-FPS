using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using FpsCounter.Settings;

namespace FpsCounter.Overlay;

/// <summary>
/// Janela do mostrador: sem borda, transparente, sempre no topo, nunca recebe foco nem cliques.
/// Posicionada em pixels físicos no canto escolhido do monitor do jogo.
/// </summary>
public partial class OverlayWindow : Window
{
    private const int MarginPx = 16;
    private const long TopmostReassertMs = 2000;

    private Corner _corner = Corner.TopLeft;
    private IntPtr _target;
    private IntPtr _hwnd;
    private long _lastTopmostTick;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        // Mudou de tamanho (opções/escala/DPI): recalcula já, pois cantos direito/inferior dependem dele.
        SizeChanged += (_, _) => PlaceOnMonitorOf(_target);
        Closed += (_, _) => _hwnd = IntPtr.Zero;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = _hwnd = new WindowInteropHelper(this).Handle;
        int ex = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
        ex |= Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
        Win32.SetWindowLong(hwnd, Win32.GWL_EXSTYLE, ex);
    }

    public void ApplySettings(AppSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        Card.ApplySettings(s);
        _corner = s.Position;
        PlaceOnMonitorOf(_target);
    }

    public void ShowData(OverlayData d) => Card.ShowData(d);

    /// <summary>
    /// Coloca o mostrador no canto configurado do monitor de <paramref name="hwnd"/>
    /// (monitor principal se <c>hwnd</c> for zero ou inválido). Barato o bastante para 4x/s:
    /// só chama <c>SetWindowPos</c> se a posição mudou, e reafirma o "sempre no topo" a cada ~2 s.
    /// </summary>
    public void PlaceOnMonitorOf(IntPtr hwnd)
    {
        _target = hwnd;
        IntPtr self = _hwnd;
        if (self == IntPtr.Zero) return; // ainda não mostrada

        Win32.RECT mon = MonitorRectOf(hwnd);

        int w, h;
        if (Win32.GetWindowRect(self, out Win32.RECT cur))
        {
            w = cur.Width;
            h = cur.Height;
        }
        else
        {
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            w = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
            h = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
            cur = default;
            cur.Left = int.MinValue; // força o SetWindowPos
        }

        int left = mon.Left + MarginPx, top = mon.Top + MarginPx;
        int right = mon.Right - MarginPx - w, bottom = mon.Bottom - MarginPx - h;
        (int x, int y) = _corner switch
        {
            Corner.TopRight => (right, top),
            Corner.BottomLeft => (left, bottom),
            Corner.BottomRight => (right, bottom),
            _ => (left, top), // TopLeft e valores indefinidos
        };

        long now = Environment.TickCount64;
        // Compara com a posição real da janela (não só a última aplicada): cobre movimentos
        // feitos pelo Windows/WPF, ex.: troca de DPI ao mudar de monitor.
        if (x != cur.Left || y != cur.Top)
        {
            Win32.SetWindowPos(self, Win32.HWND_TOPMOST, x, y, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            _lastTopmostTick = now;
        }
        else if (now - _lastTopmostTick >= TopmostReassertMs)
        {
            Win32.SetWindowPos(self, Win32.HWND_TOPMOST, 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            _lastTopmostTick = now;
        }
    }

    private static Win32.RECT MonitorRectOf(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero && TryGetMonitorRect(Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONULL), out var r))
            return r;
        if (TryGetMonitorRect(Win32.MonitorFromPoint(default, Win32.MONITOR_DEFAULTTOPRIMARY), out r))
            return r;
        // Último recurso: tela principal (pixels físicos, pois o app é PerMonitorV2).
        return new Win32.RECT
        {
            Left = 0,
            Top = 0,
            Right = Win32.GetSystemMetrics(Win32.SM_CXSCREEN),
            Bottom = Win32.GetSystemMetrics(Win32.SM_CYSCREEN),
        };
    }

    private static bool TryGetMonitorRect(IntPtr monitor, out Win32.RECT rect)
    {
        rect = default;
        if (monitor == IntPtr.Zero) return false;
        var info = new Win32.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Win32.MONITORINFO>() };
        if (!Win32.GetMonitorInfo(monitor, ref info) || info.rcMonitor.Width <= 0 || info.rcMonitor.Height <= 0)
            return false;
        rect = info.rcMonitor;
        return true;
    }
}
