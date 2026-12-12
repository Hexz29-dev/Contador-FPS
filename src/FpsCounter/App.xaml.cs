using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using FpsCounter.Capture;
using FpsCounter.Overlay;
using FpsCounter.Settings;
using FpsCounter.Stats;
using FpsCounter.Tray;

namespace FpsCounter;

public partial class App : Application
{
    // "Local\": por sessão do Windows (cada usuário da troca rápida tem o seu).
    private const string SingleInstanceName = @"Local\FpsCounter.SingleInstance";
    private const string ActivateEventName = @"Local\FpsCounter.Activate";
    private const string CaptureStoppedMessage = "A captura de quadros parou. Tentando reiniciar automaticamente…";
    private const string CaptureResumedMessage = "Captura retomada.";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWait;
    private DispatcherTimer? _restartTimer;
    private int _restartAttempt;
    private bool _fatalErrorShown;
    private FrameTracker? _tracker;
    private PresentCapture? _capture;
    private OverlayWindow? _overlay;
    private TrayIcon? _tray;
    private GlobalHotkey? _hotkey;
    private SettingsWindow? _settingsWindow;
    private bool _hotkeyRegistered;
    private DispatcherTimer? _timer;
    private DateTime _lastPrune = DateTime.UtcNow;
    private bool _overlayPlaced;
    private bool _cleanedUp;
    private int _tickFailures;
    private int _lastPid;

    public AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) => OnFatalUiException(args);
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Cleanup();

        try { StartApp(e); }
        catch (Exception ex)
        {
            Cleanup();
            MessageBox.Show("Falha ao iniciar o Contador de FPS: " + ex.Message,
                "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private void StartApp(StartupEventArgs e)
    {
        if (e.Args.Contains("--probe"))
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FpsCounter", "probe.txt");
            // Sessão ETW própria da sonda: pode rodar com o contador aberto sem derrubá-lo.
            Probe.Run(path);
            MessageBox.Show("Diagnóstico concluído. Resultado salvo em: " + path,
                "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _mutex = new Mutex(true, SingleInstanceName, out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            // Segunda execução: pede à primeira para reexibir o ícone e abrir as configurações.
            if (!SignalFirstInstance())
                MessageBox.Show("O Contador de FPS já está aberto (veja o ícone perto do relógio).",
                    "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }
        ListenForSecondInstance();
        AllowTaskbarCreatedMessage();

        Settings = SettingsStore.Load(SettingsStore.DefaultPath);

        _tracker = new FrameTracker();
        _capture = new PresentCapture(_tracker);
        _capture.Stopped += OnCaptureStopped; // antes do Start: uma parada imediata não se perde
        try
        {
            _capture.Start();
        }
        catch (PresentCaptureException ex)
        {
            MessageBox.Show(ex.Message, "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Error);
            Cleanup();
            Shutdown();
            return;
        }

        _overlay = new OverlayWindow();
        _overlay.ApplySettings(Settings);

        _tray = new TrayIcon();
        _tray.ToggleRequested += ToggleOverlay;
        _tray.SettingsRequested += OnSettingsRequested;
        _tray.RestartCaptureRequested += () => Dispatcher.BeginInvoke(TryRestartCapture);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(ExitApp);

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += ToggleOverlay;
        _hotkeyRegistered = _hotkey.Register(Settings.HotkeyModifiers, Settings.HotkeyKey);
        if (!_hotkeyRegistered) WarnHotkeyInUse();

        _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
    }

    private void WarnHotkeyInUse()
    {
        var text = GlobalHotkey.Describe(Settings.HotkeyModifiers, Settings.HotkeyKey);
        _tray?.ShowWarning($"O atalho {text} já está em uso por outro programa. Escolha outro em Configurações.");
    }

    /// <summary>Erro não tratado na UI: encerra a captura, avisa o usuário e fecha.</summary>
    private void OnFatalUiException(DispatcherUnhandledExceptionEventArgs args)
    {
        Debug.WriteLine(args.Exception);
        args.Handled = true;
        Cleanup();
        if (_fatalErrorShown) return; // outro erro enquanto a mensagem está aberta
        _fatalErrorShown = true;
        try
        {
            MessageBox.Show("O Contador de FPS encontrou um erro e será fechado: " + args.Exception.Message,
                "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        Shutdown();
    }

    // ─────────────────────────────── instância única ───────────────────────────────

    /// <summary>Sinaliza a instância já aberta. <c>false</c> se não conseguiu (aí mostra a mensagem).</summary>
    private static bool SignalFirstInstance()
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(ActivateEventName, out var ev)) return false;
            using (ev)
            {
                // Esta execução veio do usuário (tem o primeiro plano): deixa a outra trazer a janela à frente.
                Win32.AllowSetForegroundWindow(Win32.ASFW_ANY);
                return ev.Set();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return false;
        }
    }

    private void ListenForSecondInstance()
    {
        try
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _activateWait = ThreadPool.RegisterWaitForSingleObject(_activateEvent, (_, _) =>
            {
                try { Dispatcher.BeginInvoke(OnSecondInstance); }
                catch (Exception) { /* app encerrando */ }
            }, null, Timeout.Infinite, executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            // Sem o sinal, a segunda execução só mostra a mensagem de "já está aberto".
            Debug.WriteLine(ex);
        }
    }

    private void OnSecondInstance()
    {
        if (_cleanedUp) return;
        Try(() => _tray?.Reshow()); // o ícone pode ter sumido (Explorer reiniciado)
        OnSettingsRequested();
    }

    /// <summary>
    /// Processo elevado: sem isto o UIPI bloqueia "TaskbarCreated" e o ícone some para sempre
    /// quando o Explorer reinicia (o NotifyIcon se recoloca ao receber a mensagem).
    /// </summary>
    private static void AllowTaskbarCreatedMessage()
    {
        try
        {
            var msg = Win32.RegisterWindowMessage("TaskbarCreated");
            if (msg != 0) Win32.ChangeWindowMessageFilter(msg, Win32.MSGFLT_ADD);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>Aplica uma cópia das configurações, salva e re-registra o atalho. Retorna se o atalho registrou.</summary>
    public bool ApplySettings(AppSettings s)
    {
        Settings = s.Clone();
        Settings.Normalize();
        _overlay?.ApplySettings(Settings);
        SaveSettings();
        var ok = _hotkeyRegistered = _hotkey?.Register(Settings.HotkeyModifiers, Settings.HotkeyKey) ?? false;
        Tick();
        return ok;
    }

    private void SaveSettings()
    {
        try
        {
            SettingsStore.Save(Settings, SettingsStore.DefaultPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _tray?.ShowWarning("Não foi possível salvar as configurações: " + ex.Message);
        }
    }

    private void ToggleOverlay()
    {
        Settings.OverlayVisible = !Settings.OverlayVisible;
        SaveSettings();
        Tick();
    }

    private void OnSettingsRequested()
    {
        if (_cleanedUp) return;
        if (_settingsWindow != null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
                _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Activate();
            return;
        }

        // A janela trabalha numa cópia. "Mostrar/ocultar" é do atalho/bandeja, não da janela:
        // preserva o estado atual para uma alteração na janela não reexibir o mostrador.
        // Enquanto a caixa de atalho captura teclas, o atalho global fica suspenso (senão o
        // Windows o entrega ao app e a caixa nunca recebe a combinação atual).
        _settingsWindow = new SettingsWindow(
            Settings.Clone(),
            s =>
            {
                s.OverlayVisible = Settings.OverlayVisible;
                return ApplySettings(s);
            },
            suspendHotkey: () => _hotkey?.Suspend(),
            resumeHotkey: () =>
            {
                _hotkeyRegistered = _hotkey?.Resume() ?? false;
                if (_hotkey != null && !_hotkeyRegistered && !_cleanedUp) WarnHotkeyInUse();
            },
            initialHotkeyInUse: _hotkey != null && !_hotkeyRegistered);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    // ─────────────────────────────── captura: parada e reinício ───────────────────────────────

    private void OnCaptureStopped(string reason)
    {
        // Chamado na thread ETW: só repassa para a UI; nunca lança nem descarta a captura aqui.
        try
        {
            Dispatcher.BeginInvoke(() => HandleCaptureStopped(reason));
        }
        catch (Exception) { /* app encerrando */ }
    }

    /// <summary>Thread da UI: descarta a captura parada, avisa e agenda o reinício automático.</summary>
    private void HandleCaptureStopped(string reason)
    {
        if (_cleanedUp || _capture == null) return; // encerrando, ou já tratada
        Debug.WriteLine(reason);
        DisposeCapture();
        _restartAttempt = 0;
        _tray?.SetCaptureStopped(true);
        _tray?.ShowWarning(CaptureStoppedMessage);
        ScheduleCaptureRestart();
        Tick();
    }

    private void DisposeCapture()
    {
        var capture = _capture;
        _capture = null;
        if (capture == null) return;
        capture.Stopped -= OnCaptureStopped;
        Try(capture.Dispose);
    }

    /// <summary>Próxima tentativa em 1 s, 2 s, 5 s, 10 s e depois a cada 30 s.</summary>
    private void ScheduleCaptureRestart()
    {
        if (_cleanedUp) return;
        if (_restartTimer == null)
        {
            _restartTimer = new DispatcherTimer(DispatcherPriority.Normal);
            _restartTimer.Tick += (_, _) => TryRestartCapture();
        }
        _restartTimer.Stop();
        _restartTimer.Interval = CaptureRestart.DelayFor(_restartAttempt);
        _restartAttempt = Math.Min(_restartAttempt + 1, 100);
        _restartTimer.Start();
    }

    /// <summary>Tenta criar uma nova captura (timer ou "Reiniciar captura" na bandeja).</summary>
    private void TryRestartCapture()
    {
        _restartTimer?.Stop();
        if (_cleanedUp || _capture != null || _tracker == null) return;

        // A sessão nova recomeça os timestamps do zero: quadros da anterior seriam "do futuro".
        _tracker.Clear();
        var capture = new PresentCapture(_tracker);
        capture.Stopped += OnCaptureStopped;
        try
        {
            capture.Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            capture.Stopped -= OnCaptureStopped;
            Try(capture.Dispose);
            ScheduleCaptureRestart();
            return;
        }

        _capture = capture;
        _restartAttempt = 0;
        _tray?.SetCaptureStopped(false);
        _tray?.ShowInfo(CaptureResumedMessage);
        Tick();
    }

    // ─────────────────────────────── tick ───────────────────────────────

    private void Tick()
    {
        var overlay = _overlay;
        if (_cleanedUp || overlay == null || _tracker == null) return;

        try
        {
            var capture = _capture;
            var captureStopped = capture == null;
            var nowMs = capture?.NowMs ?? 0;
            if (!captureStopped && DateTime.UtcNow - _lastPrune > TimeSpan.FromSeconds(5))
            {
                _lastPrune = DateTime.UtcNow;
                _tracker.Prune(nowMs);
            }

            if (!Settings.OverlayVisible)
            {
                if (overlay.IsVisible) overlay.Hide();
                return;
            }

            var (pid, hwnd) = ForegroundWatcher.Current();
            if (pid != _lastPid)
            {
                _lastPid = pid;
                ForegroundWatcher.ClearCache();
            }
            var own = pid == Environment.ProcessId;
            StatsSnapshot? snap = null;
            string? name = null;
            if (!captureStopped)
            {
                (snap, _) = ForegroundWatcher.ChooseSnapshot(pid, Environment.ProcessId, _tracker, nowMs, ForegroundWatcher.ParentPid);
                name = snap == null ? null : ForegroundWatcher.ProcessName(pid);
            }

            if (OverlayVisibility.ShouldHide(snap, Settings.HideWhenNoGame, captureStopped))
            {
                if (overlay.IsVisible) overlay.Hide();
                return;
            }

            var first = !overlay.IsVisible;
            if (first) overlay.Show();
            overlay.ShowData(new OverlayData(snap, name, captureStopped));
            if (hwnd != IntPtr.Zero && !own)
            {
                overlay.PlaceOnMonitorOf(hwnd);
                _overlayPlaced = true;
            }
            else if (first && !_overlayPlaced)
            {
                overlay.PlaceOnMonitorOf(IntPtr.Zero);
                _overlayPlaced = true;
            }
        }
        catch (Exception ex)
        {
            // Um tick com falha não pode derrubar o aplicativo.
            Debug.WriteLine(ex);
            if (++_tickFailures == 20)
                _tray?.ShowWarning("O contador está com falhas repetidas ao atualizar.");
        }
    }

    private void ExitApp()
    {
        Cleanup();
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        Cleanup();
        base.OnSessionEnding(e);
        // Se o logoff for cancelado, o app não pode ficar vivo sem captura, bandeja nem atalho.
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    private void Cleanup()
    {
        if (_cleanedUp) return;
        _cleanedUp = true;
        // Captura primeiro: a sessão ETW precisa terminar mesmo se outro passo falhar.
        Try(() => { if (_capture != null) _capture.Stopped -= OnCaptureStopped; });
        Try(() => _capture?.Dispose());
        Try(() => _restartTimer?.Stop());
        Try(() => _activateWait?.Unregister(null));
        Try(() => _activateEvent?.Dispose());
        // Antes do atalho: fechar a janela pode entregar uma última alteração (opacidade pendente).
        Try(() => _settingsWindow?.Close());
        Try(() => _timer?.Stop());
        Try(() => _hotkey?.Dispose());
        Try(() => _tray?.Dispose());
        Try(() => _overlay?.Close());
        Try(() => _mutex?.Dispose());
    }

    private static void Try(Action a)
    {
        try { a(); }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }
}
