using System.IO;
using System.Windows.Input;
using FpsCounter.Settings;
using Xunit;

namespace FpsCounter.Tests;

public class SettingsStoreTests
{
    private static string TempPath()
        => Path.Combine(Path.GetTempPath(), "FpsCounterTests", Guid.NewGuid().ToString("N"), "settings.json");

    private static string TempPathWithFolder()
    {
        var p = TempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        return p;
    }

    [Fact] public void Missing_file_gives_defaults()
        => Assert.Equal(Corner.TopLeft, SettingsStore.Load(TempPath()).Position);

    [Fact] public void Roundtrip_preserves_values()
    {
        var p = TempPath();
        var s = new AppSettings { Position = Corner.BottomRight, HotkeyKey = Key.F9, GoodFpsMin = 144 };
        SettingsStore.Save(s, p);
        var l = SettingsStore.Load(p);
        Assert.Equal(Corner.BottomRight, l.Position);
        Assert.Equal(Key.F9, l.HotkeyKey);
        Assert.Equal(144, l.GoodFpsMin);
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Shift, l.HotkeyModifiers);
        Assert.False(File.Exists(p + ".tmp"));
    }

    [Theory] [InlineData("")] [InlineData("{ isto não é json")] [InlineData("null")]
    public void Corrupt_file_gives_defaults(string content)
    {
        var p = TempPathWithFolder();
        File.WriteAllText(p, content);
        Assert.Equal(0.55, SettingsStore.Load(p).BackgroundOpacity);
    }

    [Fact] public void Missing_fields_keep_defaults()
    {
        var p = TempPathWithFolder();
        File.WriteAllText(p, "{\"Position\":\"TopRight\"}");
        var l = SettingsStore.Load(p);
        Assert.Equal(Corner.TopRight, l.Position);
        Assert.True(l.ShowGraph);
    }

    [Fact] public void Absurd_values_are_normalized()
    {
        var p = TempPathWithFolder();
        File.WriteAllText(p, "{\"BackgroundOpacity\":7,\"GoodFpsMin\":20,\"OkFpsMin\":90}");
        var l = SettingsStore.Load(p);
        Assert.Equal(1.0, l.BackgroundOpacity);
        Assert.Equal(60, l.GoodFpsMin);
        Assert.Equal(30, l.OkFpsMin);
    }

    [Fact] public void Clone_is_independent_and_scale_matches()
    {
        var a = new AppSettings { Size = OverlaySize.Large };
        var b = a.Clone();
        b.Size = OverlaySize.Small;
        Assert.Equal(OverlaySize.Large, a.Size);
        Assert.Equal(0.8, AppSettings.ScaleFor(OverlaySize.Small));
        Assert.Equal(1.0, AppSettings.ScaleFor(OverlaySize.Medium));
        Assert.Equal(1.3, AppSettings.ScaleFor(OverlaySize.Large));
    }

    [Fact] public void None_hotkey_resets_to_default()
    {
        var s = new AppSettings { HotkeyKey = Key.None };
        s.Normalize();
        Assert.Equal(Key.F, s.HotkeyKey);
    }
}
