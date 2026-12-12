using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FpsCounter.Settings;
using FpsCounter.Stats;

namespace FpsCounter.Overlay;

/// <summary>
/// O cartão do mostrador: FPS grande colorido por faixa, linha de detalhes e mini gráfico.
/// Usado pela janela do overlay e pela prévia da janela de configurações.
/// <see cref="ShowData"/> é chamado ~4x/s: só altera textos/pincéis quando o valor muda,
/// e todos os pincéis/canetas são congelados e reaproveitados.
/// </summary>
public partial class OverlayCard : UserControl
{
    private static readonly Thickness BasePadding = new(12, 6, 12, 10);
    private const double BaseCornerRadius = 10;

    private static readonly Color CardColor = Rgb(0x0E, 0x11, 0x16);

    // Índices: 0 = Good, 1 = Ok, 2 = Bad, 3 = neutro (cores por faixa desligadas).
    private const int Neutral = 3;
    private static readonly Brush[] LevelBrushes =
    [
        Frozen(Rgb(0x3D, 0xDC, 0x84)),
        Frozen(Rgb(0xFF, 0xC8, 0x57)),
        Frozen(Rgb(0xFF, 0x5A, 0x5F)),
        Frozen(Rgb(0xF2, 0xF4, 0xF8)),
    ];
    private static readonly Pen[] GraphPens = LevelBrushes.Select(b => GraphPen(((SolidColorBrush)b).Color)).ToArray();
    private static readonly Brush[] GraphFills = LevelBrushes.Select(b => GraphFill(((SolidColorBrush)b).Color)).ToArray();

    private static readonly Brush NoDataBrush = Frozen(Color.FromArgb(0x80, 0xF2, 0xF4, 0xF8));
    private static readonly Pen ReferencePen = CreateReferencePen();
    private static readonly Brush GraphTrack = Frozen(Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF));

    private bool _showFrameTime = true;
    private bool _showOnePercentLow = true;
    private bool _showGraph = true;
    private bool _showProcessName;
    private bool _colorByFps = true;
    private int _goodFpsMin = 60;
    private int _okFpsMin = 30;

    private OverlayData _last;

    // Último conteúdo exibido, para não reatribuir textos iguais (evita alocação e relayout).
    private int _shownFps = int.MinValue;
    private int _shownFrameTimeTenths = int.MinValue;
    private int _shownLow = int.MinValue;
    private int _shownLevel = int.MinValue;
    private string? _shownProcess;
    private bool _shownHasData;
    private bool _forceRefresh = true;

    private const string NoGameHint = "aguardando jogo";
    private const string NoFramesHint = "sem quadros";
    private const string CaptureStoppedHint = "captura parada";

    public OverlayCard()
    {
        InitializeComponent();
        Graph.TrackBrush = GraphTrack;
        Graph.SetReference(1000.0 / _goodFpsMin, ReferencePen);
        ShowData(default);
    }

    public void ApplySettings(AppSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);

        double scale = AppSettings.ScaleFor(s.Size); // valor de enum indefinido → 1.0
        BodyScale.ScaleX = scale;
        BodyScale.ScaleY = scale;
        Card.Padding = new Thickness(
            BasePadding.Left * scale, BasePadding.Top * scale, BasePadding.Right * scale, BasePadding.Bottom * scale);
        Card.CornerRadius = new CornerRadius(BaseCornerRadius * scale);

        double opacity = double.IsFinite(s.BackgroundOpacity) ? Math.Clamp(s.BackgroundOpacity, 0, 1) : 0.55;
        Card.Background = Frozen(Color.FromArgb((byte)Math.Round(opacity * 255), CardColor.R, CardColor.G, CardColor.B));

        _showFrameTime = s.ShowFrameTime;
        _showOnePercentLow = s.ShowOnePercentLow;
        _showGraph = s.ShowGraph;
        _showProcessName = s.ShowProcessName;
        _colorByFps = s.ColorByFps;
        _goodFpsMin = s.GoodFpsMin;
        _okFpsMin = s.OkFpsMin;

        Graph.Visibility = _showGraph ? Visibility.Visible : Visibility.Collapsed;
        Graph.SetReference(_goodFpsMin > 0 ? 1000.0 / _goodFpsMin : 0, ReferencePen);

        // Reescreve tudo com as novas opções.
        _shownFps = _shownFrameTimeTenths = _shownLow = _shownLevel = int.MinValue;
        _forceRefresh = true;
        ShowData(_last);
    }

    public void ShowData(OverlayData d)
    {
        _last = d;
        bool force = _forceRefresh;
        _forceRefresh = false;

        // Nome do processo (opcional)
        string? name = _showProcessName && !string.IsNullOrWhiteSpace(d.ProcessName) ? d.ProcessName : null;
        if (force || !string.Equals(name, _shownProcess, StringComparison.Ordinal))
        {
            _shownProcess = name;
            ProcessText.Text = name ?? string.Empty;
            ProcessText.Visibility = name is null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (d.Stats is not { HasData: true } st)
        {
            if (force || _shownHasData)
            {
                _shownHasData = false;
                _shownFps = _shownFrameTimeTenths = _shownLow = _shownLevel = int.MinValue;
                FpsRun.Text = "—";
                FpsRun.Foreground = NoDataBrush;
                Graph.SetStyle(null, null);
                Graph.SetData([]);
            }
            // Dica em vez de "— ms · 1% —": diz ao usuário o que está acontecendo.
            // Visível mesmo com "Tempo de quadro" e "1% low" desligados.
            string hint = d.CaptureStopped ? CaptureStoppedHint : d.Stats is null ? NoGameHint : NoFramesHint;
            if (!ReferenceEquals(DetailText.Text, hint)) DetailText.Text = hint;
            SetDetailVisible(true);
            return;
        }

        _shownHasData = true;
        SetDetailVisible(_showFrameTime || _showOnePercentLow);

        int fps = ToInt(st.Fps);
        if (fps != _shownFps)
        {
            _shownFps = fps;
            FpsRun.Text = fps.ToString(CultureInfo.InvariantCulture);
        }

        int level = !_colorByFps ? Neutral : FpsLevels.Classify(st.Fps, _goodFpsMin, _okFpsMin) switch
        {
            FpsLevel.Good => 0,
            FpsLevel.Ok => 1,
            _ => 2,
        };
        if (level != _shownLevel)
        {
            _shownLevel = level;
            FpsRun.Foreground = LevelBrushes[level];
            Graph.SetStyle(GraphPens[level], GraphFills[level]);
        }

        int ftTenths = _showFrameTime ? ToInt(st.FrameTimeMs * 10) : 0;
        int low = _showOnePercentLow ? ToInt(st.OnePercentLowFps) : 0;
        if (ftTenths != _shownFrameTimeTenths || low != _shownLow)
        {
            _shownFrameTimeTenths = ftTenths;
            _shownLow = low;
            DetailText.Text = FormatDetail(st.FrameTimeMs, low);
        }

        if (_showGraph)
            Graph.SetData(st.History ?? []);
    }

    private void SetDetailVisible(bool visible)
    {
        var v = visible ? Visibility.Visible : Visibility.Collapsed;
        if (DetailText.Visibility != v) DetailText.Visibility = v;
    }

    /// <summary>"6.9 ms · 1% 118" (partes conforme as opções; vazio se ambas desligadas).</summary>
    private string FormatDetail(double frameTimeMs, int low)
    {
        var ci = CultureInfo.InvariantCulture;
        string ft = double.IsFinite(frameTimeMs) && frameTimeMs > 0
            ? (frameTimeMs < 100 ? frameTimeMs.ToString("0.0", ci) : frameTimeMs.ToString("0", ci)) + " ms"
            : "— ms";
        string lo = "1% " + (low > 0 ? low.ToString(ci) : "—");
        return (_showFrameTime, _showOnePercentLow) switch
        {
            (true, true) => ft + " · " + lo,
            (true, false) => ft,
            (false, true) => lo,
            _ => string.Empty,
        };
    }

    private static int ToInt(double v)
        => double.IsFinite(v) ? (int)Math.Clamp(Math.Round(v), 0, 99_999) : 0;

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen GraphPen(Color c)
    {
        var pen = new Pen(Frozen(Color.FromArgb(0xE6, c.R, c.G, c.B)), 1.5)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }

    private static Brush GraphFill(Color c)
    {
        var brush = new LinearGradientBrush(
            Color.FromArgb(0x48, c.R, c.G, c.B),
            Color.FromArgb(0x00, c.R, c.G, c.B),
            new Point(0, 0), new Point(0, 1));
        brush.Freeze();
        return brush;
    }

    private static Pen CreateReferencePen()
    {
        var pen = new Pen(Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1)
        {
            DashStyle = new DashStyle([2, 3], 0),
        };
        pen.Freeze();
        return pen;
    }
}
