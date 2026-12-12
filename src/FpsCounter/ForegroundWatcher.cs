using System.Diagnostics;
using FpsCounter.Overlay;

namespace FpsCounter;

/// <summary>Descobre a janela em primeiro plano e o nome do processo dela.</summary>
public static class ForegroundWatcher
{
    private static readonly Dictionary<int, string> NameCache = new();

    /// <summary>Descarta nomes em cache (chamar ao trocar de PID, por causa de reuso de PID).</summary>
    public static void ClearCache() => NameCache.Clear();

    public static (int Pid, IntPtr Hwnd) Current()
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return (0, IntPtr.Zero);
        Win32.GetWindowThreadProcessId(hwnd, out var pid);
        return ((int)pid, hwnd);
    }

    /// <summary>Nome do processo sem ".exe", em cache por PID; <c>null</c> se o processo já saiu.</summary>
    public static string? ProcessName(int pid)
    {
        if (NameCache.TryGetValue(pid, out var cached)) return cached;
        try
        {
            using var p = Process.GetProcessById(pid);
            var name = p.ProcessName;
            if (NameCache.Count > 256) NameCache.Clear();
            NameCache[pid] = name;
            return name;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }
}
