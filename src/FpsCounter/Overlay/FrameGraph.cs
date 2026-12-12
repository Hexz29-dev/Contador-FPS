using System.Windows;
using System.Windows.Media;

namespace FpsCounter.Overlay;

/// <summary>
/// Mini gráfico dos tempos de quadro (ms), do mais antigo (esquerda) ao mais novo (direita).
/// Picos para cima = engasgos. Escala Y pelo máximo do histórico, nunca abaixo de 33 ms.
/// Cada atualização gera uma única <see cref="StreamGeometry"/> congelada.
/// </summary>
public sealed class FrameGraph : FrameworkElement
{
    private const double MinScaleMs = 33;
    private const double InsetY = 2;

    private float[] _data = [];
    private Pen? _linePen;
    private Brush? _fillBrush;
    private Pen? _referencePen;
    private double _referenceMs;
    private Brush? _trackBrush;

    /// <summary>Fundo sutil da área do gráfico (cantos arredondados), ou <c>null</c>.</summary>
    public Brush? TrackBrush
    {
        get => _trackBrush;
        set
        {
            if (ReferenceEquals(value, _trackBrush)) return;
            _trackBrush = value;
            InvalidateVisual();
        }
    }

    /// <summary>Define o histórico (ms). O array não é copiado nem modificado.</summary>
    public void SetData(float[] frameTimes)
    {
        _data = frameTimes ?? [];
        InvalidateVisual();
    }

    /// <summary>Caneta da linha e pincel do preenchimento abaixo dela (devem estar congelados).</summary>
    public void SetStyle(Pen? linePen, Brush? fillBrush)
    {
        if (ReferenceEquals(linePen, _linePen) && ReferenceEquals(fillBrush, _fillBrush)) return;
        _linePen = linePen;
        _fillBrush = fillBrush;
        InvalidateVisual();
    }

    /// <summary>Linha de referência horizontal (ex.: tempo de quadro da faixa "bom"); 0 desliga.</summary>
    public void SetReference(double ms, Pen? pen)
    {
        if (ms == _referenceMs && ReferenceEquals(pen, _referencePen)) return;
        _referenceMs = ms;
        _referencePen = pen;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        if (_trackBrush is not null)
            dc.DrawRoundedRectangle(_trackBrush, null, new Rect(0, 0, w, h), 3, 3);

        float[] data = _data;
        int n = data.Length;

        // Respiro interno + meia espessura da linha, para ela não encostar/cortar no topo e na base.
        double pad = InsetY + (_linePen is null ? 0 : _linePen.Thickness / 2);
        double top = pad, bottom = h - pad, span = bottom - top;

        double max = MinScaleMs;
        for (int i = 0; i < n; i++)
        {
            double v = data[i];
            if (double.IsFinite(v) && v > max) max = v;
        }

        if (_referencePen is not null && _referenceMs > 0 && _referenceMs < max)
        {
            double y = Snap(bottom - _referenceMs / max * span, _referencePen.Thickness);
            dc.DrawLine(_referencePen, new Point(0, y), new Point(w, y));
        }

        if (n < 2 || (_linePen is null && _fillBrush is null)) return;

        double step = w / (n - 1);

        // Uma só figura: as laterais e a base (não traçadas) fecham a área preenchida;
        // só os segmentos dos dados recebem a linha.
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(0, h), isFilled: true, isClosed: false);
            ctx.LineTo(new Point(0, Y(data[0])), isStroked: false, isSmoothJoin: false);
            for (int i = 1; i < n; i++)
                ctx.LineTo(new Point(i * step, Y(data[i])), isStroked: true, isSmoothJoin: true);
            ctx.LineTo(new Point(w, h), isStroked: false, isSmoothJoin: false);
        }
        geo.Freeze();
        dc.DrawGeometry(_fillBrush, _linePen, geo);

        double Y(float v)
        {
            double ms = double.IsFinite(v) && v > 0 ? v : 0;
            return bottom - ms / max * span;
        }
    }

    // Alinha linhas finas ao pixel para ficarem nítidas.
    private static double Snap(double y, double thickness)
        => thickness % 2 == 1 ? Math.Floor(y) + 0.5 : Math.Round(y);
}
