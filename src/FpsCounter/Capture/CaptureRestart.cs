using System.Diagnostics;

namespace FpsCounter.Capture;

/// <summary>Nomes das sessões ETW e espera entre tentativas de reiniciar a captura.</summary>
public static class CaptureRestart
{
    private static readonly TimeSpan[] Schedule =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
    ];

    private static readonly TimeSpan Steady = TimeSpan.FromSeconds(30);

    /// <summary>Espera antes da tentativa <paramref name="attempt"/> (0 = primeira): 1 s, 2 s, 5 s, 10 s, depois 30 s.</summary>
    public static TimeSpan DelayFor(int attempt)
        => attempt < 0 ? Schedule[0] : attempt < Schedule.Length ? Schedule[attempt] : Steady;

    /// <summary>
    /// Nome de sessão ETW com o ID da sessão do Windows: com troca rápida de usuário, cada usuário
    /// tem a sua e um não encerra a do outro.
    /// </summary>
    internal static string SessionNameFor(string baseName)
    {
        using var self = Process.GetCurrentProcess();
        return baseName + "-" + self.SessionId;
    }
}
