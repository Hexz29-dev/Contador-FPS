using System.Diagnostics;
using FpsCounter.Overlay;

namespace FpsCounter;

/// <summary>Descobre a janela em primeiro plano e o nome do processo dela.</summary>
public static class ForegroundWatcher
{
    private static readonly Dictionary<int, string> NameCache = new();

    /// <summary>Descarta nomes em cache (chamar ao trocar de PID, por causa de reuso de PID).</summary>
    public static void ClearCache()
    {
        NameCache.Clear();
        ParentCache.Clear();
    }

    private static readonly Dictionary<int, int> ParentCache = new();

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

    /// <summary>PID do processo pai (0 se desconhecido), em cache limitado.</summary>
    public static int ParentPid(int pid)
    {
        if (ParentCache.TryGetValue(pid, out var cached)) return cached;
        var parent = 0;
        var h = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                var info = new Win32.PROCESS_BASIC_INFORMATION();
                if (Win32.NtQueryInformationProcess(h, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf<Win32.PROCESS_BASIC_INFORMATION>(), out _) == 0)
                    parent = (int)info.InheritedFromUniqueProcessId;
            }
            finally { Win32.CloseHandle(h); }
        }
        if (ParentCache.Count > 256) ParentCache.Clear();
        ParentCache[pid] = parent;
        return parent;
    }

    /// <summary>
    /// Se o PID em primeiro plano tem dados, ele mesmo; senao o filho ativo dele com maior Fps
    /// (navegadores Chromium e Electron apresentam pelo processo de GPU); senao o proprio.
    /// </summary>
    internal static int ResolvePresentingPid(int foregroundPid, ReadOnlySpan<(int Pid, double Fps)> active, Func<int, int> parentOf)
    {
        foreach (var a in active)
            if (a.Pid == foregroundPid) return foregroundPid;
        var best = foregroundPid;
        var bestFps = double.NegativeInfinity;
        foreach (var a in active)
            if (a.Fps > bestFps && parentOf(a.Pid) == foregroundPid)
            {
                best = a.Pid;
                bestFps = a.Fps;
            }
        return best;
    }
}
