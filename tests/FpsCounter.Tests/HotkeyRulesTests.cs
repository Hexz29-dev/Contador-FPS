using System.IO;
using System.Windows.Input;
using FpsCounter.Settings;

namespace FpsCounter.Tests;

public class HotkeyRulesTests
{
    [Theory]
    [InlineData(ModifierKeys.Shift, Key.A, HotkeyRules.NeedsModifierMessage)]
    [InlineData(ModifierKeys.Windows, Key.F8, HotkeyRules.NeedsModifierMessage)]
    [InlineData(ModifierKeys.None, Key.F9, HotkeyRules.NeedsModifierMessage)]
    [InlineData(ModifierKeys.Alt, Key.F4, HotkeyRules.ReservedMessage)]
    [InlineData(ModifierKeys.Alt | ModifierKeys.Shift, Key.Tab, HotkeyRules.ReservedMessage)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt, Key.Delete, HotkeyRules.ReservedMessage)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Shift, Key.F, null)]
    [InlineData(ModifierKeys.Alt, Key.F9, null)]
    public void Problem_explains_unsafe_combinations(ModifierKeys mods, Key key, string? expected)
        => Assert.Equal(expected, HotkeyRules.Problem(mods, key));

    [Theory]
    [InlineData(ModifierKeys.Control | ModifierKeys.Shift, Key.F, true)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt, Key.D1, true)]
    [InlineData(ModifierKeys.Control, Key.None, false)]
    [InlineData(ModifierKeys.Control, Key.LeftShift, false)]   // só modificadores
    [InlineData(ModifierKeys.Control, (Key)9999, false)]       // valor fora do enum
    [InlineData((ModifierKeys)64 | ModifierKeys.Control, Key.F, false)] // bit desconhecido
    [InlineData(ModifierKeys.Shift, Key.A, false)]
    [InlineData(ModifierKeys.Alt, Key.Tab, false)]
    public void IsValid_accepts_only_usable_global_hotkeys(ModifierKeys mods, Key key, bool expected)
        => Assert.Equal(expected, HotkeyRules.IsValid(mods, key));

    [Theory]
    [InlineData(ModifierKeys.Shift, Key.A)]
    [InlineData(ModifierKeys.Alt, Key.F4)]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt, Key.Delete)]
    [InlineData(ModifierKeys.Control, Key.LeftCtrl)]
    public void Normalize_resets_invalid_hotkey_to_default(ModifierKeys mods, Key key)
    {
        var s = new AppSettings { HotkeyModifiers = mods, HotkeyKey = key };
        s.Normalize();
        Assert.Equal(AppSettings.DefaultHotkeyModifiers, s.HotkeyModifiers);
        Assert.Equal(AppSettings.DefaultHotkeyKey, s.HotkeyKey);
    }

    [Fact]
    public void Normalize_keeps_valid_custom_hotkey()
    {
        var s = new AppSettings { HotkeyModifiers = ModifierKeys.Alt, HotkeyKey = Key.F9 };
        s.Normalize();
        Assert.Equal(ModifierKeys.Alt, s.HotkeyModifiers);
        Assert.Equal(Key.F9, s.HotkeyKey);
    }

    [Fact]
    public void Hand_edited_file_with_unsafe_hotkey_loads_default()
    {
        var p = Path.Combine(Path.GetTempPath(), "FpsCounterTests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "{\"HotkeyModifiers\":\"Shift\",\"HotkeyKey\":\"A\",\"GoodFpsMin\":90}");
        var l = SettingsStore.Load(p);
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Shift, l.HotkeyModifiers);
        Assert.Equal(Key.F, l.HotkeyKey);
        Assert.Equal(90, l.GoodFpsMin); // o resto do arquivo continua valendo
    }
}
