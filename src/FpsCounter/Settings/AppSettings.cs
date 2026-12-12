using System.Windows.Input;

namespace FpsCounter.Settings;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

public enum OverlaySize { Small, Medium, Large }

public sealed class AppSettings
{
    public const ModifierKeys DefaultHotkeyModifiers = ModifierKeys.Control | ModifierKeys.Shift;
    public const Key DefaultHotkeyKey = Key.F;

    public Corner Position { get; set; } = Corner.TopLeft;
    public OverlaySize Size { get; set; } = OverlaySize.Medium;
    public double BackgroundOpacity { get; set; } = 0.55;
    public bool ShowFrameTime { get; set; } = true;
    public bool ShowOnePercentLow { get; set; } = true;
    public bool ShowGraph { get; set; } = true;
    public bool ShowProcessName { get; set; } = false;
    public bool ColorByFps { get; set; } = true;
    public int GoodFpsMin { get; set; } = 60;
    public int OkFpsMin { get; set; } = 30;
    public bool HideWhenNoGame { get; set; } = false;
    public bool OverlayVisible { get; set; } = true;
    public ModifierKeys HotkeyModifiers { get; set; } = DefaultHotkeyModifiers;
    public Key HotkeyKey { get; set; } = DefaultHotkeyKey;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void Normalize()
    {
        // NaN falha em todas as comparações, então tratamos explicitamente.
        if (double.IsNaN(BackgroundOpacity)) BackgroundOpacity = 0.55;
        BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0.1, 1.0);

        GoodFpsMin = Math.Clamp(GoodFpsMin, 1, 1000);
        if (OkFpsMin < 0 || OkFpsMin > GoodFpsMin - 1)
        {
            GoodFpsMin = 60;
            OkFpsMin = 30;
        }

        // Arquivo editado à mão: mesmas regras da janela (Ctrl/Alt, combinações reservadas).
        if (!HotkeyRules.IsValid(HotkeyModifiers, HotkeyKey))
        {
            HotkeyKey = DefaultHotkeyKey;
            HotkeyModifiers = DefaultHotkeyModifiers;
        }
    }

    public static double ScaleFor(OverlaySize s) => s switch
    {
        OverlaySize.Small => 0.8,
        OverlaySize.Large => 1.3,
        _ => 1.0,
    };
}
