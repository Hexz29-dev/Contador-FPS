namespace FpsCounter.Stats;

/// <summary>Resultado imutável de <see cref="FrameStats.GetSnapshot"/>.</summary>
/// <param name="History">Últimos até 120 tempos de quadro (ms), do mais antigo ao mais novo.</param>
public readonly record struct StatsSnapshot(
    double Fps,
    double FrameTimeMs,
    double OnePercentLowFps,
    float[] History,
    bool HasData);
