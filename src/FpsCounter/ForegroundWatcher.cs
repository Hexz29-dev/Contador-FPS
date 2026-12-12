using System.Diagnostics;
using FpsCounter.Overlay;
using FpsCounter.Stats;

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
        var parent = QueryParent(pid);
        if (ParentCache.Count > 256) ParentCache.Clear();
        ParentCache[pid] = parent;
        return parent;
    }

    private static int QueryParent(int pid)
    {
        var h = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (h == IntPtr.Zero) return 0;
        try
        {
            var info = new Win32.PROCESS_BASIC_INFORMATION();
            if (Win32.NtQueryInformationProcess(h, 0, ref info,
                    System.Runtime.InteropServices.Marshal.SizeOf<Win32.PROCESS_BASIC_INFORMATION>(), out _) != 0)
                return 0;
            var parent = (int)info.InheritedFromUniqueProcessId;
            if (parent <= 0) return 0;
            // Protecao contra reuso de PID: o pai tem de ter sido criado antes do filho.
            var ph = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)parent);
            if (ph == IntPtr.Zero) return 0;
            try
            {
                if (!Win32.GetProcessTimes(h, out var childCreated, out _, out _, out _)
                    || !Win32.GetProcessTimes(ph, out var parentCreated, out _, out _, out _))
                    return 0;
                return parentCreated <= childCreated ? parent : 0;
            }
            finally { Win32.CloseHandle(ph); }
        }
        finally { Win32.CloseHandle(h); }
    }

    /// <summary>
    /// Escolhe o snapshot a exibir: o do PID em primeiro plano; se ele nao tem dados, o do filho ativo
    /// que apresenta (Chromium/Electron). Retorna tambem o PID que apresenta.
    /// </summary>
    internal static (StatsSnapshot? Snap, int PresentingPid) ChooseSnapshot(
        int foregroundPid, int ownPid, FrameTracker tracker, double nowMs, Func<int, int> parentOf)
    {
        if (foregroundPid <= 0 || foregroundPid == ownPid) return (null, foregroundPid);
        // Só um snapshot completo por chamada (o do PID escolhido); a escolha usa só o FPS.
        if (tracker.GetFps(foregroundPid, nowMs) > 0)
            return (tracker.GetSnapshot(foregroundPid, nowMs), foregroundPid);

        Span<int> pids = stackalloc int[64];
        var n = tracker.CopyActivePids(pids);
        Span<(int Pid, double Fps)> active = stackalloc (int, double)[n];
        var count = 0;
        for (var i = 0; i < n; i++)
            if (tracker.GetFps(pids[i], nowMs) is var fps and > 0)
                active[count++] = (pids[i], fps);
        var presenting = ResolvePresentingPid(foregroundPid, active[..count], parentOf);
        return (tracker.GetSnapshot(presenting, nowMs), presenting);
    }

    /// <summary>
    /// Se o PID em primeiro plano tem dados, ele mesmo; senao o filho ativo dele com maior Fps
    /// (navegadores Chromium e Electron apresentam pelo processo de GPU); senao o proprio.
    /// </summary>
    internal static int ResolvePresentingPid(int foregroundPid, ReadOnlySpan<(int Pid, double Fps)> active, Func<int, int> parentOf)
    {
        if (foregroundPid <= 0) return foregroundPid;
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
