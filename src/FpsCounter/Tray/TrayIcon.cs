namespace FpsCounter.Tray;

public sealed class TrayIcon : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _icon;
    private readonly System.Drawing.Icon _image;
    private readonly System.Windows.Forms.ContextMenuStrip _menu;

    public event Action? ToggleRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        _image = IconFactory.Create();
        _menu = new System.Windows.Forms.ContextMenuStrip();
        _menu.Items.Add("Mostrar/ocultar contador", null, (_, _) => ToggleRequested?.Invoke());
        _menu.Items.Add("Configurações…", null, (_, _) => SettingsRequested?.Invoke());
        _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());

        _icon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _image,
            Text = "Contador de FPS",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
    }

    public void ShowWarning(string message)
    {
        try { _icon.ShowBalloonTip(5000, "Contador de FPS", message, System.Windows.Forms.ToolTipIcon.Warning); }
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
