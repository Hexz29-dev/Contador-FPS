namespace FpsCounter.Tray;

public sealed class TrayIcon : IDisposable
{
    private const string NormalText = "Contador de FPS";
    private const string CaptureStoppedText = "Contador de FPS — captura parada";

    private readonly System.Windows.Forms.NotifyIcon _icon;
    private readonly System.Drawing.Icon _image;
    private readonly System.Windows.Forms.ContextMenuStrip _menu;
    private readonly System.Windows.Forms.ToolStripItem _restartItem;
    private readonly System.Windows.Forms.ToolStripSeparator _restartSeparator;

    public event Action? ToggleRequested;
    public event Action? SettingsRequested;
    public event Action? RestartCaptureRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        _image = IconFactory.Create();
        _menu = new System.Windows.Forms.ContextMenuStrip();
        // "Reiniciar captura" só aparece enquanto a captura está parada.
        _restartItem = _menu.Items.Add("Reiniciar captura", null, (_, _) => RestartCaptureRequested?.Invoke());
        _restartItem.Available = false;
        _restartSeparator = new System.Windows.Forms.ToolStripSeparator { Available = false };
        _menu.Items.Add(_restartSeparator);
        _menu.Items.Add("Mostrar/ocultar contador", null, (_, _) => ToggleRequested?.Invoke());
        _menu.Items.Add("Configurações…", null, (_, _) => SettingsRequested?.Invoke());
        _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());

        _icon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _image,
            Text = NormalText,
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
    }

    /// <summary>Dica do ícone e item "Reiniciar captura" conforme o estado da captura.</summary>
    public void SetCaptureStopped(bool stopped)
    {
        _icon.Text = stopped ? CaptureStoppedText : NormalText;
        _restartItem.Available = stopped;
        _restartSeparator.Available = stopped;
    }

    /// <summary>Recoloca o ícone na bandeja (ex.: o Explorer reiniciou e ele sumiu).</summary>
    public void Reshow()
    {
        _icon.Visible = false;
        _icon.Visible = true;
    }

    public void ShowWarning(string message) => ShowBalloon(message, System.Windows.Forms.ToolTipIcon.Warning);

    public void ShowInfo(string message) => ShowBalloon(message, System.Windows.Forms.ToolTipIcon.Info);

    private void ShowBalloon(string message, System.Windows.Forms.ToolTipIcon kind)
    {
        try { _icon.ShowBalloonTip(5000, "Contador de FPS", message, kind); }
        catch (Exception) { /* balão é só informativo */ }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _image.Dispose();
    }
}
