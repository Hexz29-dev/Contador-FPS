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
    private Mutex? _mutex;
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

        DispatcherUnhandledException += (_, args) =>
        {
            Cleanup();
            Debug.WriteLine(args.Exception);
        };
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
            Probe.Run(path);
            Shutdown();
            return;
        }

        _mutex = new Mutex(true, @"Local\FpsCounter.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            MessageBox.Show("O Contador de FPS já está aberto (veja o ícone perto do relógio).",
                "Contador de FPS", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        Settings = SettingsStore.Load(SettingsStore.DefaultPath);

        _tracker = new FrameTracker();
        _capture = new PresentCapture(_tracker);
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
        _capture.Stopped += OnCaptureStopped;

        _overlay = new OverlayWindow();
        _overlay.ApplySettings(Settings);

        _tray = new TrayIcon();
        _tray.ToggleRequested += ToggleOverlay;
        _tray.SettingsRequested += OnSettingsRequested;
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(ExitApp);

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += ToggleOverlay;
        _hotkeyRegistered = _hotkey.Register(Settings.HotkeyModifiers, Settings.HotkeyKey);
        if (!_hotkeyRegistered)
        {
            var text = GlobalHotkey.Describe(Settings.HotkeyModifiers, Settings.HotkeyKey);
            _tray.ShowWarning($"O atalho {text} já está em uso por outro programa. Escolha outro em Configurações.");
        }

        _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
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
            resumeHotkey: () => _hotkeyRegistered = _hotkey?.Resume() ?? false,
            initialHotkeyInUse: _hotkey != null && !_hotkeyRegistered);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void OnCaptureStopped(string message)
    {
        // Chamado na thread ETW: só repassa para a UI; nunca lança nem descarta a captura aqui.
        try
        {
            Dispatcher.BeginInvoke(() => _tray?.ShowWarning(message));
        }
        catch (Exception) { /* app encerrando */ }
    }

    private void Tick()
    {
        var overlay = _overlay;
        if (overlay == null || _tracker == null || _capture == null) return;

        try
        {
            var nowMs = _capture.NowMs;
            if (DateTime.UtcNow - _lastPrune > TimeSpan.FromSeconds(5))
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
            var (snap, _) = ForegroundWatcher.ChooseSnapshot(pid, Environment.ProcessId, _tracker, nowMs, ForegroundWatcher.ParentPid);
            var name = snap == null ? null : ForegroundWatcher.ProcessName(pid);

            if (snap == null && Settings.HideWhenNoGame)
            {
                if (overlay.IsVisible) overlay.Hide();
                return;
            }

            var first = !overlay.IsVisible;
            if (first) overlay.Show();
            overlay.ShowData(new OverlayData(snap, name));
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
