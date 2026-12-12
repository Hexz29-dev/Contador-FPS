using FpsCounter.Stats;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace FpsCounter.Capture;

public sealed class PresentCaptureException : Exception
{
    public PresentCaptureException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Captura eventos ETW de Present e os repassa ao <see cref="FrameTracker"/>.</summary>
public sealed class PresentCapture : IDisposable
{
    internal const string SessionName = "FpsCounterSession";
    internal const string NotElevatedMessage =
        "O Contador de FPS precisa ser executado como administrador para ler os quadros dos jogos.";

    private readonly FrameTracker _tracker;
    private TraceEventSession? _session;
    private Thread? _thread;

    public PresentCapture(FrameTracker tracker) => _tracker = tracker;

    /// <summary>Tempo atual na mesma escala de TimeStampRelativeMSec.</summary>
    public double NowMs
    {
        get
        {
            var s = _session?.Source;
            return s == null ? 0 : (DateTime.Now - s.SessionStartTime).TotalMilliseconds;
        }
    }

    public void Start()
    {
        if (_session != null) throw new InvalidOperationException("Captura ja iniciada.");
        if (TraceEventSession.IsElevated() != true) throw new PresentCaptureException(NotElevatedMessage);

        try
        {
            TraceEventSession.GetActiveSession(SessionName)?.Stop();
            var session = new TraceEventSession(SessionName) { StopOnDispose = true };
            _session = session;

            session.EnableProvider(EtwProviders.Dxgi, TraceEventLevel.Informational, ulong.MaxValue,
                new TraceEventProviderOptions { EventIDsToEnable = EtwProviders.DxgiEventIds });
            session.EnableProvider(EtwProviders.D3D9, TraceEventLevel.Informational, ulong.MaxValue,
                new TraceEventProviderOptions { EventIDsToEnable = EtwProviders.D3D9EventIds });
            session.EnableProvider(EtwProviders.DxgKrnl, TraceEventLevel.Informational, EtwProviders.DxgKrnlKeywords,
                new TraceEventProviderOptions { EventIDsToEnable = EtwProviders.DxgKrnlEventIds });

            // AllEvents dispara para todo evento (com ou sem parser registrado); sem parse de payload.
            session.Source.AllEvents += OnEvent;

            _thread = new Thread(() => session.Source.Process()) { IsBackground = true, Name = "FpsCounter ETW" };
            _thread.Start();
        }
        catch (Exception ex) when (ex is not PresentCaptureException)
        {
            Dispose();
            throw new PresentCaptureException("Falha ao iniciar a captura de eventos ETW: " + ex.Message, ex);
        }
    }

    // Caminho quente: sem alocacao.
    private void OnEvent(TraceEvent data)
    {
        if (EtwProviders.TryMap(data.ProviderGuid, (int)data.ID, out var source))
            _tracker.OnPresent(data.ProcessID, source, data.TimeStampRelativeMSec);
    }

    public void Dispose()
    {
        var session = _session;
        _session = null;
        if (session == null) return;
        try { session.Dispose(); } catch { /* ja encerrada */ }
        _thread?.Join(2000);
        _thread = null;
    }
}
