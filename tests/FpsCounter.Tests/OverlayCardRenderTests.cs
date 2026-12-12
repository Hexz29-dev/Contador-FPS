using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FpsCounter.Overlay;
using FpsCounter.Settings;
using FpsCounter.Stats;

namespace FpsCounter.Tests;

/// <summary>
/// Renderiza o cartão do mostrador em PNG (sem precisar abrir o app elevado) para
/// inspeção visual. Os arquivos ficam em &lt;saída do teste&gt;/overlay-previews/.
/// </summary>
public class OverlayCardRenderTests
{
    private static readonly string OutDir = Path.Combine(AppContext.BaseDirectory, "overlay-previews");

    [Fact]
    public void Renders_card_variants_to_png()
    {
        RunSta(() =>
        {
            Directory.CreateDirectory(OutDir);

            var cases = new (string Name, AppSettings Settings, OverlayData Data)[]
            {
                ("good-144-medium", Settings(), Data(144, 9)),
                ("ok-45-medium", Settings(), Data(45, 30)),
                ("bad-20-medium", Settings(), Data(20, 11)),
                ("nodata-medium", Settings(), new OverlayData(null, null)),
                ("good-144-small", Settings(OverlaySize.Small), Data(144, 9)),
                ("good-144-large", Settings(OverlaySize.Large), Data(144, 9)),
                ("good-144-process", Settings(processName: true), Data(144, 9, "HogwartsLegacy")),
                ("good-165-nocolor", Settings(colorByFps: false), Data(165, 9)),
                ("minimal-fps-only", Settings(minimal: true), Data(87, 5)),
                ("opaque-60", Settings(opacity: 1.0), Data(60, 21)),
                ("undefined-enums", Settings((OverlaySize)99, position: (Corner)99), Data(240, 4)),
            };

            var sheet = new StackPanel { Background = SceneBrush(), Margin = new Thickness(0) };
            var row = new WrapPanel { MaxWidth = 900, Margin = new Thickness(12) };
            sheet.Children.Add(row);

            var widths = new Dictionary<string, int>();
            foreach (var (name, settings, data) in cases)
            {
                var card = new OverlayCard();
                card.ApplySettings(settings);
                card.ShowData(data);

                BitmapSource alone = Render(card, 1);
                Assert.True(alone.PixelWidth > 40 && alone.PixelHeight > 30, $"{name}: {alone.PixelWidth}x{alone.PixelHeight}");
                Assert.True(HasVisiblePixels(alone), $"{name}: bitmap vazio");
                widths[name] = alone.PixelWidth;

                // Sobre um "cenário de jogo" para ver a translucidez.
                var framed = new Border { Background = SceneBrush(), Padding = new Thickness(16), Child = card };
                Save(Render(framed, 1), name + ".png");

                var cell = new OverlayCard();
                cell.ApplySettings(settings);
                cell.ShowData(data);
                row.Children.Add(new Border
                {
                    Margin = new Thickness(10),
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = cell,
                });
            }

            Save(Render(sheet, 1), "_sheet.png");
            Save(Render(sheet, 2), "_sheet@2x.png");

            Assert.True(widths["good-144-large"] > widths["good-144-medium"]);
            Assert.True(widths["good-144-medium"] > widths["good-144-small"]);
            Assert.Equal(widths["good-144-medium"], widths["undefined-enums"]); // escala padrão 1.0
        });
    }

    [Fact]
    public void Card_width_is_stable_across_fps_values_and_no_data()
    {
        RunSta(() =>
        {
            var s = Settings();
            s.ShowGraph = false;
            s.ShowFrameTime = false;
            s.ShowOnePercentLow = false;
            var card = new OverlayCard();
            card.ApplySettings(s);

            double Width(OverlayData d)
            {
                card.ShowData(d);
                card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return card.DesiredSize.Width;
            }

            double w60 = Width(Data(60, 1));
            Assert.Equal(w60, Width(Data(144, 1)));
            Assert.Equal(w60, Width(Data(9, 1)));
            Assert.Equal(w60, Width(new OverlayData(null, null)));
        });
    }

    [Fact]
    public void No_data_hint_stays_visible_with_detail_toggles_off()
    {
        RunSta(() =>
        {
            var card = new OverlayCard();
            card.ApplySettings(Settings(minimal: true)); // sem tempo de quadro e sem 1% low

            card.ShowData(new OverlayData(null, null));
            Assert.Equal(Visibility.Visible, card.DetailText.Visibility);
            Assert.Equal("aguardando jogo", card.DetailText.Text);

            card.ShowData(Data(60, 1));
            Assert.Equal(Visibility.Collapsed, card.DetailText.Visibility);

            card.ShowData(new OverlayData(new StatsSnapshot(0, 0, 0, [], false), "x"));
            Assert.Equal(Visibility.Visible, card.DetailText.Visibility);
            Assert.Equal("sem quadros", card.DetailText.Text);
        });
    }

    [Fact]
    public void Stopped_capture_shows_its_own_hint()
    {
        RunSta(() =>
        {
            var card = new OverlayCard();
            card.ApplySettings(Settings(minimal: true));

            card.ShowData(new OverlayData(null, null, CaptureStopped: true));
            Assert.Equal(Visibility.Visible, card.DetailText.Visibility);
            Assert.Equal("captura parada", card.DetailText.Text);
            Assert.Equal("—", card.FpsRun.Text);

            card.ShowData(new OverlayData(null, null));
            Assert.Equal("aguardando jogo", card.DetailText.Text);
        });
    }

    private static AppSettings Settings(
        OverlaySize size = OverlaySize.Medium, bool processName = false, bool colorByFps = true,
        bool minimal = false, double opacity = 0.55, Corner position = Corner.TopLeft) => new()
        {
            Size = size,
            Position = position,
            BackgroundOpacity = opacity,
            ShowProcessName = processName,
            ColorByFps = colorByFps,
            ShowFrameTime = !minimal,
            ShowOnePercentLow = !minimal,
            ShowGraph = !minimal,
        };

    private static OverlayData Data(double fps, int seed, string? process = null)
    {
        var rnd = new Random(seed);
        double ft = 1000 / fps;
        var history = new float[120];
        for (int i = 0; i < history.Length; i++)
        {
            double v = ft * (1 + (rnd.NextDouble() - 0.5) * 0.25);
            if (rnd.Next(30) == 0) v *= 1.8 + rnd.NextDouble(); // engasgos ocasionais
            history[i] = (float)v;
        }
        double low = fps * 0.82;
        return new OverlayData(new StatsSnapshot(fps, ft, low, history, true), process);
    }

    private static Brush SceneBrush()
    {
        // Lembra um cenário: céu claro → horizonte quente → chão escuro.
        var b = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0x8E, 0xB8, 0xD8), 0.0),
                new GradientStop(Color.FromRgb(0xD9, 0xA0, 0x6A), 0.45),
                new GradientStop(Color.FromRgb(0x4A, 0x5D, 0x3A), 0.7),
                new GradientStop(Color.FromRgb(0x1C, 0x22, 0x1A), 1.0),
            },
        };
        b.Freeze();
        return b;
    }

    private static BitmapSource Render(FrameworkElement el, double scale)
    {
        el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        el.Arrange(new Rect(el.DesiredSize));
        el.UpdateLayout();
        var rtb = new RenderTargetBitmap(
            (int)Math.Ceiling(el.ActualWidth * scale), (int)Math.Ceiling(el.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(el);
        rtb.Freeze();
        return rtb;
    }

    private static bool HasVisiblePixels(BitmapSource bmp)
    {
        int stride = bmp.PixelWidth * 4;
        var px = new byte[stride * bmp.PixelHeight];
        bmp.CopyPixels(px, stride, 0);
        int opaque = 0;
        for (int i = 3; i < px.Length; i += 4)
            if (px[i] > 0) opaque++;
        return opaque > px.Length / 4 / 2; // a maior parte do cartão tem fundo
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
