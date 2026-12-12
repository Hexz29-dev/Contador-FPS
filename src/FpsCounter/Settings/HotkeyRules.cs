using System.Windows.Input;

namespace FpsCounter.Settings;

/// <summary>
/// Regras de um atalho global aceitável. Usadas pela janela de configurações (ao gravar) e por
/// <see cref="AppSettings.Normalize"/> (arquivo editado à mão).
/// </summary>
public static class HotkeyRules
{
    public const string NeedsModifierMessage = "Inclua Ctrl ou Alt na combinação.";
    public const string ReservedMessage = "Essa combinação é reservada pelo Windows.";

    private const ModifierKeys KnownModifiers =
        ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Windows;

    public static bool IsModifierKey(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    /// <summary>Por que a combinação não serve como atalho global, ou <c>null</c> se serve.</summary>
    public static string? Problem(ModifierKeys mods, Key key)
    {
        // Sem Ctrl/Alt (ex.: Shift+A), o atalho roubaria a digitação normal em todo o sistema.
        if ((mods & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return NeedsModifierMessage;
        bool reserved = (mods, key) is
            (ModifierKeys.Alt, Key.F4) or (ModifierKeys.Alt, Key.Tab) or (ModifierKeys.Alt | ModifierKeys.Shift, Key.Tab)
            or (ModifierKeys.Alt, Key.Escape) or (ModifierKeys.Alt, Key.Space)
            or (ModifierKeys.Control, Key.Escape) or (ModifierKeys.Control | ModifierKeys.Shift, Key.Escape)
            or (ModifierKeys.Control | ModifierKeys.Alt, Key.Delete);
        return reserved ? ReservedMessage : null;
    }

    /// <summary>Tecla real (não modificador, valor conhecido), modificadores conhecidos e sem <see cref="Problem"/>.</summary>
    public static bool IsValid(ModifierKeys mods, Key key)
        => key != Key.None
           && !IsModifierKey(key)
           && Enum.IsDefined(key)
           && (mods & ~KnownModifiers) == 0
           && Problem(mods, key) is null;
}
