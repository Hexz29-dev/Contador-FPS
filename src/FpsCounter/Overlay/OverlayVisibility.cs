using FpsCounter.Stats;

namespace FpsCounter.Overlay;

/// <summary>Decisão do tick: esconder o mostrador quando não há jogo.</summary>
public static class OverlayVisibility
{
    /// <summary>
    /// Com "ocultar sem jogo" ligado, esconde quando não há quadros recentes (sem processo
    /// rastreado ou processo rastreado parado). Com a captura parada continua visível, para
    /// mostrar "captura parada".
    /// </summary>
    public static bool ShouldHide(StatsSnapshot? snap, bool hideWhenNoGame, bool captureStopped)
        => hideWhenNoGame && !captureStopped && snap is not { HasData: true };
}
