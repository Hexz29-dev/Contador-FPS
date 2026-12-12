using System.Diagnostics;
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
    internal static readonly string SessionName = CaptureRestart.SessionNameFor("FpsCounterSession");
    internal const string NotElevatedMessage =
        "O Contador de FPS precisa ser executado como administrador para ler os quadros dos jogos.";

    private readonly FrameTracker _tracker;
    private readonly StreamClock _clock = new();
    private TraceEventSession? _session;
    private Thread? _thread;
    private volatile bool _disposing;

    /// <summary>Disparado na thread de processamento quando a captura para sem Dispose.</summary>
    public event Action<string>? Stopped;

    public PresentCapture(FrameTracker tracker) => _tracker = tracker;

    /// <summary>Tempo do fluxo de eventos, na mesma escala de TimeStampRelativeMSec.</summary>
    public double NowMs => _clock.Now(Stopwatch.GetTimestamp());

    public void Start()
    {
        if (_session != null) throw new InvalidOperationException("Captura ja iniciada.");
        if (TraceEventSession.IsElevated() != true) throw new PresentCaptureException(NotElevatedMessage);

        try
        {
            using (var old = TraceEventSession.GetActiveSession(SessionName)) old?.Stop();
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

            _thread = new Thread(() => RunProcess(session)) { IsBackground = true, Name = "FpsCounter ETW" };
            _thread.Start();
        }
        catch (Exception ex)
        {
            Dispose();
            throw new PresentCaptureException("Falha ao iniciar a captura de eventos ETW: " + ex.Message, ex);
        }
    }

    private void RunProcess(TraceEventSession session)
    {
        string? reason = null;
        try
        {
            session.Source.Process();
            reason = "a sessao ETW foi encerrada.";
        }
        catch (Exception ex) { reason = ex.Message; }
        if (!_disposing)
            Stopped?.Invoke("A captura de quadros parou inesperadamente: " + reason);
    }

    // Caminho quente: sem alocacao.
    private void OnEvent(TraceEvent data)
    {
        if (EtwProviders.TryMap(data.ProviderGuid, (int)data.ID, out var source))
        {
            var ms = data.TimeStampRelativeMSec;
            _tracker.OnPresent(data.ProcessID, source, ms);
            _clock.OnEvent(ms, Stopwatch.GetTimestamp());
        }
    }

    public void Dispose()
    {
        _disposing = true;
        var session = _session;
        _session = null;
        if (session == null) return;
        try { session.Dispose(); } catch { /* ja encerrada */ }
        _thread?.Join(2000);
        _thread = null;
    }
}
