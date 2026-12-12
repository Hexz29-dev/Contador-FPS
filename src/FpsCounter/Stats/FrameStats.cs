namespace FpsCounter.Stats;

/// <summary>
/// Estatísticas de quadros sobre um buffer circular de timestamps (ms).
/// O buffer começa pequeno e dobra (até <c>capacity</c>) quando enche: AddFrame só aloca nessas
/// poucas trocas de tamanho. GetSnapshot pode alocar (chamado poucas vezes por segundo).
/// Não é thread-safe: o chamador deve sincronizar o acesso.
/// </summary>
public sealed class FrameStats
{
    public const int DefaultMaxCapacity = 32768;
    public const int DefaultInitialCapacity = 1024;

    private const double FpsWindowMs = 1000;
    private const double LowWindowMs = 10000;
    private const int HistoryLength = 120;

    private readonly int _maxCapacity;
    private double[] _ts;
    private double[]? _ownScratch; // só quando o chamador não fornece um buffer de ordenação
    private int _head;  // próxima posição de escrita
    private int _count;

    /// <param name="capacity">Máximo de timestamps guardados.</param>
    /// <param name="initialCapacity">Tamanho inicial do buffer (limitado a <paramref name="capacity"/>).</param>
    public FrameStats(int capacity = DefaultMaxCapacity, int initialCapacity = DefaultInitialCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        _maxCapacity = capacity;
        _ts = new double[Math.Clamp(initialCapacity, 2, capacity)];
    }

    /// <summary>Tamanho atual do buffer (para testes).</summary>
    internal int Capacity => _ts.Length;

    /// <summary>Timestamp do último quadro, ou <see cref="double.NegativeInfinity"/> sem quadros.</summary>
    public double LastFrameMs => _count == 0 ? double.NegativeInfinity : _ts[Index(_count - 1)];

    public void AddFrame(double timestampMs)
    {
        if (_count == _ts.Length && _ts.Length < _maxCapacity) Grow();
        _ts[_head] = timestampMs;
        _head = (_head + 1) % _ts.Length;
        if (_count < _ts.Length) _count++;
    }

    /// <summary>Esquece todos os quadros, mantendo o buffer já alocado.</summary>
    public void Clear()
    {
        _head = 0;
        _count = 0;
    }

    /// <summary>Quadros na janela de 1 s até <paramref name="nowMs"/> (o FPS); barato, sem alocação.</summary>
    public int FramesInLastSecond(double nowMs)
    {
        double cutoff = nowMs - FpsWindowMs;
        int n = 0;
        for (int i = _count - 1; i >= 0 && _ts[Index(i)] > cutoff; i--) n++;
        return n;
    }

    /// <summary>Snapshot usando um buffer de ordenação próprio (criado sob demanda).</summary>
    public StatsSnapshot GetSnapshot(double nowMs)
    {
        if (_ownScratch == null || _ownScratch.Length < _ts.Length) _ownScratch = new double[_ts.Length];
        return GetSnapshot(nowMs, _ownScratch);
    }

    /// <summary>
    /// Snapshot usando <paramref name="scratch"/> para ordenar intervalos (compartilhável entre
    /// instâncias sob o mesmo lock). Precisa ter pelo menos tantas posições quanto quadros guardados.
    /// </summary>
    public StatsSnapshot GetSnapshot(double nowMs, double[] scratch)
    {
        ArgumentNullException.ThrowIfNull(scratch);
        if (scratch.Length < _count)
            throw new ArgumentException("Buffer de ordenação menor que o número de quadros.", nameof(scratch));

        // Quadros na janela de 1 s (sem limite superior).
        int fpsCount = FramesInLastSecond(nowMs);

        double frameTime = 0;
        if (fpsCount >= 2)
        {
            double first = _ts[Index(_count - fpsCount)];
            double last = _ts[Index(_count - 1)];
            frameTime = (last - first) / (fpsCount - 1);
        }

        // 1% low: intervalos com fim em (now - 10 s, now].
        double lowCutoff = nowMs - LowWindowMs;
        int n = 0;
        for (int i = _count - 1; i >= 1; i--)
        {
            double end = _ts[Index(i)];
            if (end > nowMs) continue;
            if (end <= lowCutoff) break;
            scratch[n++] = end - _ts[Index(i - 1)];
        }

        double low = 0;
        if (n > 0)
        {
            Array.Sort(scratch, 0, n);
            int k = (int)Math.Ceiling(n * 0.01);
            double sum = 0;
            for (int i = n - k; i < n; i++) sum += scratch[i];
            double avg = sum / k;
            low = avg > 0 ? 1000 / avg : 0;
        }

        int histLen = Math.Min(HistoryLength, Math.Max(0, _count - 1));
        var history = new float[histLen];
        for (int j = 0; j < histLen; j++)
        {
            int idx = _count - histLen + j;
            history[j] = (float)(_ts[Index(idx)] - _ts[Index(idx - 1)]);
        }

        return new StatsSnapshot(fpsCount, frameTime, low, history, fpsCount > 0);
    }

    private void Grow()
    {
        var next = new double[Math.Min(_ts.Length * 2, _maxCapacity)];
        for (int i = 0; i < _count; i++) next[i] = _ts[Index(i)];
        _ts = next;
        _head = _count; // _count < next.Length
    }

    // Índice físico do i-ésimo quadro mais antigo (0 = mais antigo).
    private int Index(int i) => (_head - _count + i + _ts.Length) % _ts.Length;
}
