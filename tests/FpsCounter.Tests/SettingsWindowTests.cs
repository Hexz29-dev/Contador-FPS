using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FpsCounter.Settings;

namespace FpsCounter.Tests;

/// <summary>
/// Lógica da janela de configurações (com um "apply" em memória, sem o App) e renderização
/// em PNG para inspeção visual em &lt;saída do teste&gt;/settings-previews/.
/// </summary>
public class SettingsWindowTests
{
    private static readonly string OutDir = Path.Combine(AppContext.BaseDirectory, "settings-previews");

    /// <summary>Largura da área cliente da janela (780 − bordas do Windows).</summary>
    private const double ClientWidth = 764;

    private sealed class FakeApp
    {
        public List<AppSettings> Calls { get; } = [];
        public Func<AppSettings, bool> Result { get; set; } = _ => true;

        public bool Apply(AppSettings s)
        {
            Calls.Add(s);
            return Result(s);
        }
    }

    [Fact]
    public void Toggling_a_switch_applies_a_changed_clone()
    {
        RunSta(() =>
        {
            var initial = new AppSettings { ShowFrameTime = true };
            var app = new FakeApp();
            var w = new SettingsWindow(initial, app.Apply);
            Assert.Empty(app.Calls); // abrir não aplica nada

            w.FrameTimeSwitch.IsChecked = false;

            var applied = Assert.Single(app.Calls);
            Assert.False(applied.ShowFrameTime);
            Assert.NotSame(initial, applied);
            Assert.True(initial.ShowFrameTime); // a cópia recebida não é a original
            var expected = initial.Clone();
            expected.ShowFrameTime = false;
            AssertSame(expected, applied);

            // Mexer depois no que a janela guarda não altera o que já foi entregue.
            w.GraphSwitch.IsChecked = false;
            Assert.Equal(2, app.Calls.Count);
            Assert.True(app.Calls[0].ShowGraph);
            Assert.False(app.Calls[1].ShowGraph);
            Assert.False(app.Calls[1].ShowFrameTime);
            Assert.NotSame(app.Calls[0], app.Calls[1]);
        });
    }

    [Fact]
    public void Corner_and_size_choices_apply()
    {
        RunSta(() =>
        {
            var app = new FakeApp();
            var w = new SettingsWindow(new AppSettings(), app.Apply);

            w.CornerBottomRight.IsChecked = true;
            w.SizeLarge.IsChecked = true;

            Assert.Equal(2, app.Calls.Count);
            Assert.Equal(Corner.BottomRight, app.Calls[1].Position);
            Assert.Equal(OverlaySize.Large, app.Calls[1].Size);
            Assert.Equal(HorizontalAlignment.Right, w.PreviewCard.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Bottom, w.PreviewCard.VerticalAlignment);
        });
    }

    [Fact]
    public void Restore_defaults_applies_defaults_and_resets_controls()
    {
        RunSta(() =>
        {
            var initial = new AppSettings
            {
                Position = Corner.BottomRight,
                Size = OverlaySize.Large,
                BackgroundOpacity = 0.9,
                ShowGraph = false,
                ShowProcessName = true,
                ColorByFps = false,
                GoodFpsMin = 120,
                OkFpsMin = 90,
                HideWhenNoGame = true,
                HotkeyModifiers = ModifierKeys.Alt,
                HotkeyKey = Key.F9,
            };
            var app = new FakeApp();
            var w = new SettingsWindow(initial, app.Apply);

            Click(w.RestoreButton);

            var applied = Assert.Single(app.Calls);
            AssertSame(new AppSettings(), applied);
            Assert.True(w.CornerTopLeft.IsChecked);
            Assert.True(w.SizeMedium.IsChecked);
            Assert.True(w.GraphSwitch.IsChecked);
            Assert.Equal("60", w.GoodBox.Text);
            Assert.Equal("30", w.OkBox.Text);
            Assert.Equal(0.55, w.OpacitySlider.Value, 3);
        });
    }

    [Fact]
    public void Invalid_thresholds_show_hint_and_do_not_apply()
    {
        RunSta(() =>
        {
            var app = new FakeApp();
            var w = new SettingsWindow(new AppSettings(), app.Apply); // verde 60, amarelo 30

            w.OkBox.Text = "60"; // amarelo ≥ verde
            Assert.Empty(app.Calls);
            Assert.Equal(Visibility.Visible, w.ThresholdHint.Visibility);
            Assert.Contains("amarelo", w.ThresholdHint.Text);

            w.OkBox.Text = ""; // vazio
            Assert.Empty(app.Calls);
            Assert.Equal(Visibility.Visible, w.ThresholdHint.Visibility);

            w.GoodBox.Text = "0";
            w.OkBox.Text = "0";
            Assert.Empty(app.Calls);

            // Ficou válido: aplica uma vez, com os dois valores.
            w.OkBox.Text = "45"; // verde ainda 0: inválido
            Assert.Empty(app.Calls);
            w.GoodBox.Text = "90";
            var applied = Assert.Single(app.Calls);
            Assert.Equal(90, applied.GoodFpsMin);
            Assert.Equal(45, applied.OkFpsMin);
            Assert.Equal(Visibility.Collapsed, w.ThresholdHint.Visibility);
        });
    }

    [Fact]
    public void Hotkey_requires_a_modifier()
    {
        RunSta(() =>
        {
            var app = new FakeApp();
            var w = new SettingsWindow(new AppSettings(), app.Apply);

            Assert.False(w.TryCaptureHotkey(ModifierKeys.None, Key.F8));
            Assert.Empty(app.Calls);
            Assert.Equal(SettingsWindow.HotkeyNeedsModifierMessage, w.HotkeyMessage.Text);

            Assert.True(w.TryCaptureHotkey(ModifierKeys.Alt, Key.F8));
            var applied = Assert.Single(app.Calls);
            Assert.Equal(ModifierKeys.Alt, applied.HotkeyModifiers);
            Assert.Equal(Key.F8, applied.HotkeyKey);
            Assert.NotEqual(SettingsWindow.HotkeyNeedsModifierMessage, w.HotkeyMessage.Text);
        });
    }

    [Fact]
    public void Hotkey_in_use_shows_error_and_restores_previous_hotkey()
    {
        RunSta(() =>
        {
            var app = new FakeApp { Result = s => s.HotkeyKey != Key.F12 }; // F12 "ocupado"
            var w = new SettingsWindow(new AppSettings(), app.Apply);

            w.TryCaptureHotkey(ModifierKeys.Control, Key.F12);

            Assert.Equal(2, app.Calls.Count);
            Assert.Equal(Key.F12, app.Calls[0].HotkeyKey);
            Assert.Equal(AppSettings.DefaultHotkeyKey, app.Calls[1].HotkeyKey); // voltou ao que funcionava
            Assert.Equal(AppSettings.DefaultHotkeyModifiers, app.Calls[1].HotkeyModifiers);
            Assert.Equal(SettingsWindow.HotkeyInUseMessage, w.HotkeyMessage.Text);
            Assert.Contains("F12", KeyCapTexts(w)); // a caixa continua mostrando a tentativa

            // Outras mudanças usam o atalho que funciona e não apagam o aviso.
            w.GraphSwitch.IsChecked = false;
            Assert.Equal(AppSettings.DefaultHotkeyKey, app.Calls[^1].HotkeyKey);
            Assert.Equal(SettingsWindow.HotkeyInUseMessage, w.HotkeyMessage.Text);

            // Escolher outro atalho livre limpa o erro.
            w.TryCaptureHotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.F);
            Assert.Equal(Key.F, app.Calls[^1].HotkeyKey);
            Assert.NotEqual(SettingsWindow.HotkeyInUseMessage, w.HotkeyMessage.Text);
            Assert.Equal(["Ctrl", "Alt", "F"], KeyCapTexts(w));
        });
    }

    [Fact]
    public void Preview_reuses_its_history_buffer()
    {
        RunSta(() =>
        {
            var w = new SettingsWindow(new AppSettings(), _ => true);
            var field = typeof(SettingsWindow).GetField("_history",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var buffer = (float[])field.GetValue(w)!;
            Assert.Equal(120, buffer.Length);

            float last = buffer[^1];
            for (int i = 0; i < 5; i++) w.AdvancePreview();
            Assert.Same(buffer, field.GetValue(w));
            Assert.NotEqual(last, buffer[^1]);
            Assert.All(buffer, v => Assert.InRange(v, 3f, 50f)); // ~70–150 FPS, com engasgos
        });
    }

    [Fact]
    public void Renders_window_to_png()
    {
        RunSta(() =>
        {
            Directory.CreateDirectory(OutDir);

            // Padrão.
            var w = new SettingsWindow(new AppSettings(), _ => true);
            var bmp = RenderRoot(w, 1);
            Assert.True(bmp.PixelWidth >= 700 && bmp.PixelHeight >= 450, $"{bmp.PixelWidth}x{bmp.PixelHeight}");
            Assert.True(HasContent(bmp), "bitmap vazio");
            Save(bmp, "settings-default.png");
            Save(RenderRoot(w, 2), "settings-default@2x.png");

            // Estados de erro e outras escolhas.
            var s = new AppSettings
            {
                Position = Corner.BottomRight,
                Size = OverlaySize.Large,
                ShowProcessName = true,
                BackgroundOpacity = 0.85,
                HideWhenNoGame = true,
            };
            var w2 = new SettingsWindow(s, x => x.HotkeyKey != Key.F12);
            w2.TryCaptureHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.F12);
            w2.OkBox.Text = "75";
            w2.AdvancePreview();
            var bmp2 = RenderRoot(w2, 1);
            Assert.True(HasContent(bmp2), "bitmap vazio (erros)");
            Save(bmp2, "settings-errors.png");

            // Opções desligadas.
            var off = new AppSettings
            {
                Position = Corner.TopRight,
                Size = OverlaySize.Small,
                ShowFrameTime = false,
                ShowOnePercentLow = false,
                ShowGraph = false,
                ColorByFps = false,
            };
            Save(RenderRoot(new SettingsWindow(off, _ => true), 1), "settings-minimal.png");
        });
    }

    // ─────────────────────────────── utilitários ───────────────────────────────

    private static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static string[] KeyCapTexts(SettingsWindow w)
        => w.HotkeyKeys.Children.OfType<Border>()
            .Select(b => ((TextBlock)b.Child).Text)
            .ToArray();

    private static void AssertSame(AppSettings expected, AppSettings actual)
    {
        foreach (var p in typeof(AppSettings).GetProperties())
            Assert.True(Equals(p.GetValue(expected), p.GetValue(actual)),
                $"{p.Name}: esperado {p.GetValue(expected)}, obtido {p.GetValue(actual)}");
    }

    /// <summary>Renderiza o conteúdo da janela (sem mostrá-la) na largura da área cliente.</summary>
    private static BitmapSource RenderRoot(SettingsWindow w, double scale)
    {
        var root = w.Root;
        root.Measure(new Size(ClientWidth, double.PositiveInfinity));
        root.Arrange(new Rect(0, 0, ClientWidth, root.DesiredSize.Height));
        root.UpdateLayout();
        var rtb = new RenderTargetBitmap(
            (int)Math.Ceiling(ClientWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(root);
        rtb.Freeze();
        return rtb;
    }

    private static bool HasContent(BitmapSource bmp)
    {
        int stride = bmp.PixelWidth * 4;
        var px = new byte[stride * bmp.PixelHeight];
        bmp.CopyPixels(px, stride, 0);
        int opaque = 0, distinct = 0;
        int lastColor = -1;
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] > 0) opaque++;
            int c = px[i] | px[i + 1] << 8 | px[i + 2] << 16;
            if (c != lastColor) { distinct++; lastColor = c; }
        }
        return opaque > px.Length / 4 * 9 / 10 && distinct > 1000;
    }

    private static void Save(BitmapSource bmp, string file)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Path.Combine(OutDir, file));
        enc.Save(fs);
    }

    private static void RunSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        error?.Throw();
    }
}
