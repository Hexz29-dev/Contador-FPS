using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Text;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace FpsCounter.Capture;

/// <summary>Modo sonda: conta eventos por (processo, provedor, ID) e grava uma tabela em texto.</summary>
public static class Probe
{
    private readonly record struct Key(int Pid, Guid Provider, int Id);

    /// <summary>Sessão própria: a sonda não pode derrubar a sessão do contador em execução.</summary>
    internal static readonly string SessionName = CaptureRestart.SessionNameFor("FpsCounterProbeSession");

    public static void Run(string outputPath, int seconds = 10)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        if (TraceEventSession.IsElevated() != true)
        {
            File.WriteAllText(outputPath, PresentCapture.NotElevatedMessage + Environment.NewLine);
            return;
        }

        var counts = new Dictionary<Key, long>();
        var started = DateTime.Now;
        try
        {
            using (var old = TraceEventSession.GetActiveSession(SessionName)) old?.Stop();
            using var session = new TraceEventSession(SessionName) { StopOnDispose = true };
            session.EnableProvider(EtwProviders.Dxgi, TraceEventLevel.Informational, ulong.MaxValue);
            session.EnableProvider(EtwProviders.D3D9, TraceEventLevel.Informational, ulong.MaxValue);
            session.EnableProvider(EtwProviders.DxgKrnl, TraceEventLevel.Informational, EtwProviders.DxgKrnlKeywords);

            session.Source.AllEvents += data =>
            {
                var g = data.ProviderGuid;
                if (g != EtwProviders.Dxgi && g != EtwProviders.D3D9 && g != EtwProviders.DxgKrnl) return;
                var key = new Key(data.ProcessID, g, (int)data.ID);
                counts[key] = counts.GetValueOrDefault(key) + 1; // so a thread do Process() toca o dicionario
            };

            var thread = new Thread(() => session.Source.Process()) { IsBackground = true };
            thread.Start();
            Thread.Sleep(TimeSpan.FromSeconds(seconds));
            session.Stop();
            if (!thread.Join(5000))
            {
                // A thread ainda pode estar escrevendo no dicionário: não dá para enumerá-lo com segurança.
                File.WriteAllText(outputPath,
                    "A sonda não terminou de processar os eventos a tempo; as contagens foram descartadas." + Environment.NewLine);
                return;
            }
        }
        catch (Exception ex)
        {
            File.WriteAllText(outputPath, "Falha na sonda: " + ex.Message + Environment.NewLine);
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("Sonda ETW do Contador de FPS");
        sb.AppendLine("Inicio:  " + started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine("Duracao: " + seconds + " s");
        sb.AppendLine();
        sb.AppendLine($"{"Processo",-28} {"PID",7} {"Provedor",-9} {"ID",5} {"Contagem",10} {"Eventos/s",10}");

        foreach (var (key, count) in counts.OrderByDescending(kv => kv.Value))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-28} {1,7} {2,-9} {3,5} {4,10} {5,10:F1}",
                ProcessName(key.Pid), key.Pid, EtwProviders.Name(key.Provider), key.Id, count, count / (double)seconds));
        }
        if (counts.Count == 0) sb.AppendLine("(nenhum evento recebido)");

        File.WriteAllText(outputPath, sb.ToString());
    }

    private static string ProcessName(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName; }
        catch { return "?"; }
    }
}
