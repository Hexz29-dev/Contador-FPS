using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FpsCounter.Settings;

/// <summary>
/// Interruptor liga/desliga (estilo "Switch" em Themes/Dark.xaml). A bolinha desliza e as
/// cores mudam com uma animação curta quando o usuário alterna; ao carregar, já começa no
/// estado certo (sem animar), o que também deixa a renderização em PNG dos testes correta.
/// </summary>
public sealed class SwitchToggle : ToggleButton
{
    private const double ThumbTravel = 16; // 38 (trilho) − 2×5 (margens) − 12 (bolinha)
    private static readonly Duration AnimDuration = new(TimeSpan.FromMilliseconds(160));
    private static readonly CubicEase Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    private static readonly Color TrackOff = Color.FromRgb(0x1A, 0x1F, 0x28);
    private static readonly Color TrackOn = Color.FromRgb(0x3D, 0xDC, 0x84);
    private static readonly Color BorderOff = Color.FromRgb(0x4A, 0x54, 0x66);
    private static readonly Color BorderOn = Color.FromRgb(0x3D, 0xDC, 0x84);
    private static readonly Color ThumbOff = Color.FromRgb(0xA3, 0xAC, 0xBA);
    private static readonly Color ThumbOn = Color.FromRgb(0x06, 0x21, 0x0F);

    private readonly SolidColorBrush _track = new(TrackOff);
    private readonly SolidColorBrush _border = new(BorderOff);
    private readonly SolidColorBrush _thumb = new(ThumbOff);
    private TranslateTransform? _shift;

    static SwitchToggle()
    {
        Ease.Freeze();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Track") is Border track)
        {
            track.Background = _track;
            track.BorderBrush = _border;
        }
        if (GetTemplateChild("PART_Thumb") is Ellipse thumb)
        {
            thumb.Fill = _thumb;
            _shift = thumb.RenderTransform as TranslateTransform;
            if (_shift is { IsFrozen: true }) thumb.RenderTransform = _shift = new TranslateTransform();
        }
        UpdateVisual(animate: false);
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        UpdateVisual(animate: IsLoaded);
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        UpdateVisual(animate: IsLoaded);
    }

    private void UpdateVisual(bool animate)
    {
        bool on = IsChecked == true;
        Set(_track, on ? TrackOn : TrackOff, animate);
        Set(_border, on ? BorderOn : BorderOff, animate);
        Set(_thumb, on ? ThumbOn : ThumbOff, animate);
        if (_shift == null) return;

        double x = on ? ThumbTravel : 0;
        if (animate)
        {
            _shift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(x, AnimDuration) { EasingFunction = Ease });
        }
        else
        {
            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = x;
        }
    }

    private static void Set(SolidColorBrush brush, Color to, bool animate)
    {
        if (animate)
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(to, AnimDuration) { EasingFunction = Ease });
        }
        else
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = to;
        }
    }
}
