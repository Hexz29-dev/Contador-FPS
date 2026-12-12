namespace FpsCounter.Stats;

/// <summary>
/// Mantém um <see cref="FrameStats"/> por PID. Thread-safe (um lock): a thread ETW chama
/// OnPresent enquanto a UI chama GetSnapshot/Prune.
/// </summary>
public sealed class FrameTracker
{
    private const double IdleTimeoutMs = 5000;

    private sealed class Entry
    {
        public readonly FrameStats Stats = new();
        public bool UsesRuntimeEvents; // true após o primeiro evento DXGI/D3D9
    }

    private readonly object _lock = new();
    private readonly Dictionary<int, Entry> _entries = new();
    // Um único buffer de ordenação para todos os PIDs (GetSnapshot roda sob o lock).
    private readonly double[] _scratch = new double[FrameStats.DefaultMaxCapacity];

    public void OnPresent(int pid, PresentSource source, double timestampMs)
    {
        bool runtime = source != PresentSource.DxgKrnl;
        lock (_lock)
        {
            if (!_entries.TryGetValue(pid, out var e))
                _entries[pid] = e = new Entry();

            if (runtime && !e.UsesRuntimeEvents)
            {
                // Eventos de runtime passam a ser a fonte; descarta quadros do kernel já contados.
                e.UsesRuntimeEvents = true;
                e.Stats.Clear();
            }
            else if (!runtime && e.UsesRuntimeEvents)
            {
                return;
            }

            // ETW pode entregar levemente fora de ordem; FrameStats exige monotonia.
            if (timestampMs < e.Stats.LastFrameMs) return;
            e.Stats.AddFrame(timestampMs);
        }
    }

    public StatsSnapshot? GetSnapshot(int pid, double nowMs)
    {
        lock (_lock)
            return _entries.TryGetValue(pid, out var e) ? e.Stats.GetSnapshot(nowMs, _scratch) : null;
    }

    /// <summary>Só o FPS (quadros no último segundo) do PID; 0 se desconhecido. Barato, sem alocação.</summary>
    public int GetFps(int pid, double nowMs)
    {
        lock (_lock)
            return _entries.TryGetValue(pid, out var e) ? e.Stats.FramesInLastSecond(nowMs) : 0;
    }

    /// <summary>Esquece todos os PIDs (ex.: nova sessão ETW, cujos timestamps recomeçam do zero).</summary>
    public void Clear()
    {
        lock (_lock) _entries.Clear();
    }

    /// <summary>Copia os PIDs rastreados (ate o tamanho de <paramref name="destination"/>); retorna quantos.</summary>
    public int CopyActivePids(Span<int> destination)
    {
        var n = 0;
        lock (_lock)
            foreach (var pid in _entries.Keys)
            {
                if (n == destination.Length) break;
                destination[n++] = pid;
            }
        return n;
    }

    public void Prune(double nowMs)
    {
        lock (_lock)
        {
            List<int>? stale = null;
            foreach (var (pid, e) in _entries)
                if (nowMs - e.Stats.LastFrameMs > IdleTimeoutMs)
                    (stale ??= new()).Add(pid);
            if (stale != null)
                foreach (var pid in stale) _entries.Remove(pid);
        }
    }
}
