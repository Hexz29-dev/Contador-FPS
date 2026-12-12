namespace FpsCounter.Stats;

/// <summary>
/// Estatísticas de quadros sobre um buffer circular de timestamps (ms).
/// AddFrame não aloca; GetSnapshot pode alocar (chamado poucas vezes por segundo).
/// Não é thread-safe: o chamador deve sincronizar o acesso.
/// </summary>
public sealed class FrameStats
{
    private const double FpsWindowMs = 1000;
    private const double LowWindowMs = 10000;
    private const int HistoryLength = 120;

    private readonly double[] _ts;
    private readonly double[] _scratch; // reutilizado para ordenação dos intervalos
    private int _head;  // próxima posição de escrita
    private int _count;

    public FrameStats(int capacity = 32768)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        _ts = new double[capacity];
        _scratch = new double[capacity];
    }

    /// <summary>Timestamp do último quadro, ou <see cref="double.NegativeInfinity"/> sem quadros.</summary>
    public double LastFrameMs => _count == 0 ? double.NegativeInfinity : _ts[Index(_count - 1)];

    public void AddFrame(double timestampMs)
    {
        _ts[_head] = timestampMs;
        _head = (_head + 1) % _ts.Length;
        if (_count < _ts.Length) _count++;
    }

    public StatsSnapshot GetSnapshot(double nowMs)
    {
        // Quadros na janela de 1 s (sem limite superior).
        double fpsCutoff = nowMs - FpsWindowMs;
        int fpsCount = 0;
        for (int i = _count - 1; i >= 0 && _ts[Index(i)] > fpsCutoff; i--) fpsCount++;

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
            _scratch[n++] = end - _ts[Index(i - 1)];
        }

        double low = 0;
        if (n > 0)
        {
            Array.Sort(_scratch, 0, n);
            int k = (int)Math.Ceiling(n * 0.01);
            double sum = 0;
            for (int i = n - k; i < n; i++) sum += _scratch[i];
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

    // Índice físico do i-ésimo quadro mais antigo (0 = mais antigo).
    private int Index(int i) => (_head - _count + i + _ts.Length) % _ts.Length;
}
