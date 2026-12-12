using System.Windows.Input;
using System.Windows.Interop;

namespace FpsCounter.Overlay;

/// <summary>Atalho global via RegisterHotKey numa janela só de mensagens.</summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int HotkeyId = 0x4650;
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly HwndSource _source;
    private bool _registered;
    private bool _suspended;
    private ModifierKeys _modifiers;
    private Key _key = Key.None;

    public event Action? Pressed;

    public GlobalHotkey()
    {
        _source = new HwndSource(new HwndSourceParameters("FpsCounterHotkey") { ParentWindow = HwndMessage });
        _source.AddHook(WndProc);
    }

    /// <summary>Se está suspenso (ex.: a janela de configurações está capturando um novo atalho).</summary>
    public bool IsSuspended => _suspended;

    /// <summary>
    /// Registra (substituindo o anterior). <c>false</c> se o atalho já está em uso.
    /// Enquanto suspenso, só testa se o atalho está livre e o guarda para <see cref="Resume"/>.
    /// </summary>
    public bool Register(ModifierKeys modifiers, Key key)
    {
        Unregister();
        _modifiers = modifiers;
        _key = key;
        bool ok = RegisterCore();
        if (ok && _suspended) Unregister();
        return ok;
    }

    /// <summary>Libera o atalho temporariamente, para que as teclas cheguem à janela.</summary>
    public void Suspend()
    {
        _suspended = true;
        Unregister();
    }

    /// <summary>Volta a registrar o último atalho pedido. Retorna se registrou.</summary>
    public bool Resume()
    {
        if (!_suspended) return _registered;
        _suspended = false;
        return _key != Key.None && RegisterCore();
    }

    private bool RegisterCore()
    {
        uint mods = MOD_NOREPEAT;
        if (_modifiers.HasFlag(ModifierKeys.Alt)) mods |= MOD_ALT;
        if (_modifiers.HasFlag(ModifierKeys.Control)) mods |= MOD_CONTROL;
        if (_modifiers.HasFlag(ModifierKeys.Shift)) mods |= MOD_SHIFT;
        if (_modifiers.HasFlag(ModifierKeys.Windows)) mods |= MOD_WIN;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(_key);
        if (vk == 0) return false;
        _registered = Win32.RegisterHotKey(_source.Handle, HotkeyId, mods, vk);
        return _registered;
    }

    private void Unregister()
    {
        if (!_registered) return;
        Win32.UnregisterHotKey(_source.Handle, HotkeyId);
        _registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    /// <summary>Texto para exibir, ex.: "Ctrl+Shift+F".</summary>
    public static string Describe(ModifierKeys modifiers, Key key)
        => string.Join("+", Parts(modifiers, key));

    /// <summary>Partes do atalho na ordem de exibição, ex.: ["Ctrl", "Shift", "F"].</summary>
    public static List<string> Parts(ModifierKeys modifiers, Key? key)
    {
        var parts = new List<string>(5);
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        if (key is { } k) parts.Add(KeyLabel(k));
        return parts;
    }

    /// <summary>Nome curto e legível da tecla ("1" em vez de "D1", "PgDn" em vez de "Next").</summary>
    public static string KeyLabel(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (key - Key.NumPad0),
        Key.Multiply => "Num *",
        Key.Add => "Num +",
        Key.Subtract => "Num -",
        Key.Divide => "Num /",
        Key.Decimal => "Num .",
        Key.Return => "Enter",
        Key.Escape => "Esc",
        Key.Space => "Espaço",
        Key.Back => "Backspace",
        Key.Delete => "Del",
        Key.Insert => "Ins",
        Key.PageUp => "PgUp",
        Key.PageDown => "PgDn",
        Key.Left => "←",
        Key.Right => "→",
        Key.Up => "↑",
        Key.Down => "↓",
        Key.Capital => "Caps Lock",
        Key.Scroll => "Scroll Lock",
        Key.Pause => "Pause",
        Key.Snapshot => "PrtSc",
        Key.OemMinus => "-",
        Key.OemPlus => "=",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        _ => key.ToString(),
    };

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
