using System.Windows.Input;
using FpsCounter.Overlay;
using FpsCounter.Tray;

namespace FpsCounter.Tests;

public class TrayTests
{
    [Fact]
    public void IconFactory_creates_32x32_icon()
    {
        using var icon = IconFactory.Create();
        Assert.Equal(32, icon.Width);
        Assert.Equal(32, icon.Height);
    }

    [Theory]
    [InlineData(ModifierKeys.Control | ModifierKeys.Shift, Key.F, "Ctrl+Shift+F")]
    [InlineData(ModifierKeys.Alt, Key.F9, "Alt+F9")]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows, Key.A, "Ctrl+Alt+Win+A")]
    public void Describe_formats_hotkey(ModifierKeys m, Key k, string expected)
        => Assert.Equal(expected, GlobalHotkey.Describe(m, k));
}
