using FpsCounter.Stats;

namespace FpsCounter.Overlay;

/// <summary>O que o mostrador exibe a cada atualização.</summary>
/// <param name="Stats">Estatísticas do jogo em primeiro plano, ou <c>null</c> sem jogo.</param>
/// <param name="ProcessName">Nome do processo (sem ".exe"), ou <c>null</c>.</param>
public readonly record struct OverlayData(StatsSnapshot? Stats, string? ProcessName);
