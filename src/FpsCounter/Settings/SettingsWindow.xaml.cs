using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FpsCounter.Overlay;
using FpsCounter.Stats;
using FpsCounter.Tray;

namespace FpsCounter.Settings;

/// <summary>
/// Janela de configurações. Trabalha sempre sobre uma cópia própria (<c>_draft</c>) e entrega
/// um <see cref="AppSettings.Clone"/> a cada alteração para <c>apply</c> (no app, <c>App.ApplySettings</c>),
/// que devolve se o atalho global foi registrado.
/// </summary>
public partial class SettingsWindow : Window
{
    internal const string HotkeyInUseMessage = "Esse atalho já está em uso por outro programa.";
    internal const string HotkeyNeedsModifierMessage = "Inclua Ctrl ou Alt na combinação.";
    internal const string HotkeyReservedMessage = "Essa combinação é reservada pelo Windows.";
    internal const string ThresholdCaption = "Verde, amarelo ou vermelho conforme os limites abaixo.";
    private const string HotkeyIdleMessage = "Clique na caixa e pressione as teclas.";
    private const string HotkeyRecordingMessage = "Pressione a nova combinação (Esc cancela).";
    private const string PreviewProcessName = "MeuJogo";

    private readonly Func<AppSettings, bool> _apply;
    private readonly Action? _suspendHotkey;
    private readonly Action? _resumeHotkey;
    private bool _hotkeySuspended;
    private AppSettings _draft;
    private bool _loading;
    private bool _thresholdInvalid;

    // Atalho: tentativa recusada (exibida com erro até o usuário escolher outro) e estado da mensagem.
    private (ModifierKeys Modifiers, Key Key)? _failedHotkey;
    private bool _hotkeyInUse;
    private string? _hotkeyRejection; // combinação recusada localmente (sem Ctrl/Alt, reservada)
    private ModifierKeys? _heldModifiers;

    // Opacidade e limites: a prévia muda na hora; o app recebe depois de uma pausa curta
    // (arraste do slider, digitação), em vez de salvar/re-registrar a cada passo.
    private readonly DispatcherTimer _pendingCommitTimer;

    // Prévia: um único timer e um único buffer de histórico, reaproveitados a cada quadro.
    private const int HistoryLength = 120;
    private const int SamplesPerTick = 8;
    private readonly DispatcherTimer _previewTimer;
    private readonly float[] _history = new float[HistoryLength];
    private readonly Random _rnd = new(7);
    private double _phase;

    /// <param name="initial">Configurações atuais (a janela guarda uma cópia).</param>
    /// <param name="apply">Aplica uma cópia; retorna se o atalho global registrou.</param>
    /// <param name="suspendHotkey">Libera o atalho global enquanto a caixa de atalho está em foco.</param>
    /// <param name="resumeHotkey">Volta a registrar o atalho global.</param>
    /// <param name="initialHotkeyInUse">O atalho atual não registrou ao abrir o app.</param>
    public SettingsWindow(AppSettings initial, Func<AppSettings, bool> apply,
        Action? suspendHotkey = null, Action? resumeHotkey = null, bool initialHotkeyInUse = false)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(apply);
        _apply = apply;
        _suspendHotkey = suspendHotkey;
        _resumeHotkey = resumeHotkey;
        _hotkeyInUse = initialHotkeyInUse;
        _draft = initial.Clone();

        InitializeComponent();
        Icon = CreateWindowIcon();
        MaxHeight = SystemParameters.WorkArea.Height;

        _pendingCommitTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(150),
        };
        _pendingCommitTimer.Tick += (_, _) => Commit();

        _previewTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250),
        };
        _previewTimer.Tick += (_, _) => AdvancePreview();

        WireEvents();
        LoadControls();
        SeedPreview();

        SourceInitialized += (_, _) => ApplyDarkTitleBar();
        Loaded += (_, _) => _previewTimer.Start();
        // Depois do primeiro layout o tamanho fica fixo: mensagens que aparecem/somem não fazem
        // a janela "pular" (o conteúdo rola se faltar espaço).
        ContentRendered += (_, _) => SizeToContent = SizeToContent.Manual;
        Closed += OnClosed;
        Scene.SizeChanged += (_, e) => Scene.Clip = new RectangleGeometry(new Rect(e.NewSize), 10, 10);
    }

    /// <summary>Cópia do estado mostrado pela janela (para testes).</summary>
    internal AppSettings Draft => _draft.Clone();

    // ─────────────────────────────── ligação dos controles ───────────────────────────────

    private void WireEvents()
    {
        CornerTopLeft.Checked += (_, _) => Change(s => s.Position = Corner.TopLeft);
        CornerTopRight.Checked += (_, _) => Change(s => s.Position = Corner.TopRight);
        CornerBottomLeft.Checked += (_, _) => Change(s => s.Position = Corner.BottomLeft);
        CornerBottomRight.Checked += (_, _) => Change(s => s.Position = Corner.BottomRight);

        SizeSmall.Checked += (_, _) => Change(s => s.Size = OverlaySize.Small);
        SizeMedium.Checked += (_, _) => Change(s => s.Size = OverlaySize.Medium);
        SizeLarge.Checked += (_, _) => Change(s => s.Size = OverlaySize.Large);

        OpacitySlider.ValueChanged += OnOpacityChanged;

        Bind(FrameTimeSwitch, (s, v) => s.ShowFrameTime = v);
        Bind(OnePercentLowSwitch, (s, v) => s.ShowOnePercentLow = v);
        Bind(GraphSwitch, (s, v) => s.ShowGraph = v);
        Bind(ProcessNameSwitch, (s, v) => s.ShowProcessName = v);
        Bind(ColorByFpsSwitch, (s, v) => s.ColorByFps = v);
        Bind(HideWhenNoGameSwitch, (s, v) => s.HideWhenNoGame = v);

        foreach (var box in new[] { GoodBox, OkBox })
        {
            box.PreviewTextInput += (_, e) => e.Handled = !IsDigits(e.Text);
            box.PreviewKeyDown += OnNumberBoxKeyDown;
            box.TextChanged += (_, _) => OnThresholdTextChanged();
            box.LostKeyboardFocus += (_, _) => TidyThresholdTexts();
            box.GotKeyboardFocus += (_, _) => box.SelectAll();
            DataObject.AddPastingHandler(box, OnNumberBoxPasting);
        }

        HotkeyBox.PreviewKeyDown += OnHotkeyKeyDown;
        HotkeyBox.PreviewKeyUp += OnHotkeyKeyUp;
        HotkeyBox.GotKeyboardFocus += (_, _) =>
        {
            BeginHotkeyRecording();
            UpdateHotkeyView();
        };
        HotkeyBox.LostKeyboardFocus += (_, _) =>
        {
            _heldModifiers = null;
            _hotkeyRejection = null;
            EndHotkeyRecording();
            UpdateHotkeyView();
        };

        RestoreButton.Click += (_, _) => RestoreDefaults();
        CloseButton.Click += (_, _) => Close();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                Close();
            }
        };
    }

    private void Bind(ToggleButton toggle, Action<AppSettings, bool> set)
    {
        toggle.Checked += (_, _) => Change(s => set(s, true));
        toggle.Unchecked += (_, _) => Change(s => set(s, false));
    }

    /// <summary>Põe nos controles os valores de <c>_draft</c> sem disparar aplicações.</summary>
    private void LoadControls()
    {
        _loading = true;
        try
        {
            var s = _draft;
            CornerTopLeft.IsChecked = s.Position == Corner.TopLeft;
            CornerTopRight.IsChecked = s.Position == Corner.TopRight;
            CornerBottomLeft.IsChecked = s.Position == Corner.BottomLeft;
            CornerBottomRight.IsChecked = s.Position == Corner.BottomRight;

            SizeSmall.IsChecked = s.Size == OverlaySize.Small;
            SizeMedium.IsChecked = s.Size == OverlaySize.Medium;
            SizeLarge.IsChecked = s.Size == OverlaySize.Large;

            OpacitySlider.Value = s.BackgroundOpacity;

            FrameTimeSwitch.IsChecked = s.ShowFrameTime;
            OnePercentLowSwitch.IsChecked = s.ShowOnePercentLow;
            GraphSwitch.IsChecked = s.ShowGraph;
            ProcessNameSwitch.IsChecked = s.ShowProcessName;
            ColorByFpsSwitch.IsChecked = s.ColorByFps;
            HideWhenNoGameSwitch.IsChecked = s.HideWhenNoGame;

            GoodBox.Text = s.GoodFpsMin.ToString(CultureInfo.InvariantCulture);
            OkBox.Text = s.OkFpsMin.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _loading = false;
        }
        ShowThresholdProblem(null, null);
        UpdateDerivedViews();
        UpdateHotkeyView();
    }

    /// <summary>Aplica uma mudança simples ao rascunho e entrega ao app.</summary>
    private void Change(Action<AppSettings> mutate)
    {
        if (_loading) return;
        mutate(_draft);
        UpdateDerivedViews();
        Commit();
    }

    /// <summary>
    /// Entrega uma cópia do rascunho ao app. Se <paramref name="previousHotkey"/> é dado, esta
    /// alteração trocou o atalho: se ele não registrar, volta ao anterior (para o usuário não
    /// ficar sem atalho) e mantém a combinação tentada na caixa, com o erro, até ele escolher outra.
    /// </summary>
    private void Commit((ModifierKeys Modifiers, Key Key)? previousHotkey = null)
    {
        _pendingCommitTimer.Stop();
        bool ok = _apply(_draft.Clone());

        if (previousHotkey is { } prev)
        {
            if (ok)
            {
                _failedHotkey = null;
                _hotkeyInUse = false;
            }
            else
            {
                _failedHotkey = (_draft.HotkeyModifiers, _draft.HotkeyKey);
                _draft.HotkeyModifiers = prev.Modifiers;
                _draft.HotkeyKey = prev.Key;
                _apply(_draft.Clone());
                _hotkeyInUse = true;
            }
        }
        else if (_failedHotkey is null)
        {
            // Ex.: o atalho salvo já estava ocupado quando o app abriu.
            _hotkeyInUse = !ok;
        }
        UpdateHotkeyView();
    }

    // ─────────────────────────────── opacidade ───────────────────────────────

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _draft.BackgroundOpacity = Math.Round(e.NewValue, 2);
        UpdateDerivedViews();
        ScheduleCommit();
    }

    /// <summary>Entrega o rascunho ao app após 150 ms sem novas mudanças.</summary>
    private void ScheduleCommit()
    {
        _pendingCommitTimer.Stop();
        _pendingCommitTimer.Start();
    }

    /// <summary>Entrega já uma mudança adiada (opacidade/limites), se houver.</summary>
    internal void FlushPendingChanges()
    {
        if (_pendingCommitTimer.IsEnabled) Commit();
    }

    // ─────────────────────────────── limites de cor ───────────────────────────────

    private static bool IsDigits(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    private void OnNumberBoxPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.SourceDataObject.GetData(DataFormats.UnicodeText) is not string text || !IsDigits(text.Trim()))
            e.CancelCommand();
    }

    private void OnNumberBoxKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        switch (e.Key)
        {
            case Key.Space: // não passa por PreviewTextInput
                e.Handled = true;
                break;
            case Key.Up or Key.Down:
                e.Handled = true;
                int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int v);
                int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
                v = Math.Clamp(v + (e.Key == Key.Up ? step : -step), 0, 999);
                box.Text = v.ToString(CultureInfo.InvariantCulture);
                box.CaretIndex = box.Text.Length;
                break;
        }
    }

    private void OnThresholdTextChanged()
    {
        if (_loading) return;

        bool hasGood = int.TryParse(GoodBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int good);
        bool hasOk = int.TryParse(OkBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int ok);

        if (!hasGood) { ShowThresholdProblem("Informe a partir de quantos FPS fica verde.", GoodBox); return; }
        if (!hasOk) { ShowThresholdProblem("Informe a partir de quantos FPS fica amarelo.", OkBox); return; }
        if (good < 1) { ShowThresholdProblem("O verde precisa ser de pelo menos 1 FPS.", GoodBox); return; }
        if (ok >= good) { ShowThresholdProblem("O amarelo precisa ser menor que o verde.", OkBox); return; }

        ShowThresholdProblem(null, null);
        if (good == _draft.GoodFpsMin && ok == _draft.OkFpsMin) return;
        _draft.GoodFpsMin = good;
        _draft.OkFpsMin = ok;
        UpdateDerivedViews();
        ScheduleCommit(); // "1" → "12" → "120": só o valor final chega ao app
    }

    /// <summary>Problema nos limites: troca a legenda sob "Cores por FPS" (sem mudar a altura).</summary>
    private void ShowThresholdProblem(string? message, TextBox? culprit)
    {
        ThresholdHint.Text = message ?? ThresholdCaption;
        ThresholdHint.Foreground = (Brush)FindResource(message is null ? "TextMutedBrush" : "WarningBrush");
        _thresholdInvalid = message is not null;
        GoodBox.Tag = culprit == GoodBox ? "invalid" : null;
        OkBox.Tag = culprit == OkBox ? "invalid" : null;
    }

    /// <summary>Ao sair do campo, reescreve valores válidos sem zeros à esquerda ("060" → "60").</summary>
    private void TidyThresholdTexts()
    {
        if (_thresholdInvalid) return;
        _loading = true;
        try
        {
            GoodBox.Text = _draft.GoodFpsMin.ToString(CultureInfo.InvariantCulture);
            OkBox.Text = _draft.OkFpsMin.ToString(CultureInfo.InvariantCulture);
        }
        finally { _loading = false; }
    }

    // ─────────────────────────────── atalho ───────────────────────────────

    private static bool IsModifierKey(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key,
        };
        var mods = Keyboard.Modifiers;

        // Tab e Shift+Tab continuam navegando entre os controles.
        if (key == Key.Tab && (mods == ModifierKeys.None || mods == ModifierKeys.Shift)) return;

        e.Handled = true;
        if (key == Key.Escape && mods == ModifierKeys.None)
        {
            Keyboard.ClearFocus();
            return;
        }
        if (IsModifierKey(key))
        {
            _heldModifiers = mods;
            _hotkeyRejection = null;
            UpdateHotkeyView();
            return;
        }
        TryCaptureHotkey(mods, key);
    }

    private void OnHotkeyKeyUp(object sender, KeyEventArgs e)
    {
        if (_heldModifiers is null) return;
        var mods = Keyboard.Modifiers;
        _heldModifiers = mods == ModifierKeys.None ? null : mods;
        UpdateHotkeyView();
    }

    /// <summary>Por que a combinação não serve como atalho global, ou <c>null</c> se serve.</summary>
    internal static string? HotkeyProblem(ModifierKeys mods, Key key)
    {
        // Sem Ctrl/Alt (ex.: Shift+A), o atalho roubaria a digitação normal em todo o sistema.
        if ((mods & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return HotkeyNeedsModifierMessage;
        bool reserved = (mods, key) is
            (ModifierKeys.Alt, Key.F4) or (ModifierKeys.Alt, Key.Tab) or (ModifierKeys.Alt | ModifierKeys.Shift, Key.Tab)
            or (ModifierKeys.Alt, Key.Escape) or (ModifierKeys.Alt, Key.Space)
            or (ModifierKeys.Control, Key.Escape) or (ModifierKeys.Control | ModifierKeys.Shift, Key.Escape)
            or (ModifierKeys.Control | ModifierKeys.Alt, Key.Delete);
        return reserved ? HotkeyReservedMessage : null;
    }

    /// <summary>
    /// Trata uma combinação pressionada na caixa. Exige Ctrl ou Alt e recusa atalhos do Windows.
    /// Retorna <c>true</c> se a combinação foi aceita e enviada ao app.
    /// </summary>
    internal bool TryCaptureHotkey(ModifierKeys mods, Key key)
    {
        _heldModifiers = null;
        if (key == Key.None || IsModifierKey(key)) return false;
        if (HotkeyProblem(mods, key) is { } problem)
        {
            _hotkeyRejection = problem;
            UpdateHotkeyView();
            return false;
        }

        _hotkeyRejection = null;
        var previous = (_draft.HotkeyModifiers, _draft.HotkeyKey);
        _draft.HotkeyModifiers = mods;
        _draft.HotkeyKey = key;
        if (previous == (mods, key))
        {
            // Escolheu de novo o atalho que já está valendo: só limpa o erro da tentativa anterior.
            _failedHotkey = null;
            Commit();
        }
        else
        {
            Commit(previous);
        }
        return true;
    }

    private void UpdateHotkeyView()
    {
        // Caixa: teclas seguradas agora, ou a tentativa recusada, ou o atalho valendo.
        bool showFailed = _heldModifiers is null && _failedHotkey is not null;
        List<string> parts = _heldModifiers is { } held
            ? GlobalHotkey.Parts(held, null)
            : _failedHotkey is { } f
                ? GlobalHotkey.Parts(f.Modifiers, f.Key)
                : GlobalHotkey.Parts(_draft.HotkeyModifiers, _draft.HotkeyKey);
        if (_heldModifiers is not null) parts.Add("…");
        BuildKeyCaps(parts, showFailed && _hotkeyInUse);

        var (text, brushKey) =
            _hotkeyRejection is { } rejection ? (rejection, "WarningBrush")
            : _hotkeyInUse && _heldModifiers is null ? (HotkeyInUseMessage, "DangerBrush")
            : HotkeyBox.IsKeyboardFocused ? (HotkeyRecordingMessage, "AccentBrush")
            : (HotkeyIdleMessage, "TextMutedBrush");
        HotkeyMessage.Text = text;
        HotkeyMessage.Foreground = (Brush)FindResource(brushKey);
        AutomationProperties.SetHelpText(HotkeyBox, text);
    }

    private void BuildKeyCaps(List<string> parts, bool error)
    {
        HotkeyKeys.Children.Clear();
        var capStyle = (Style)FindResource("KeyCap");
        var textStyle = (Style)FindResource("KeyCapText");
        var plusBrush = (Brush)FindResource("TextMutedBrush");
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0)
            {
                HotkeyKeys.Children.Add(new TextBlock
                {
                    Text = "+",
                    Foreground = plusBrush,
                    Margin = new Thickness(5, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            var cap = new Border { Style = capStyle, Child = new TextBlock { Style = textStyle, Text = parts[i] } };
            if (error) cap.BorderBrush = (Brush)FindResource("DangerBrush");
            HotkeyKeys.Children.Add(cap);
        }
        AutomationProperties.SetItemStatus(HotkeyBox, string.Join(" + ", parts));
    }

    /// <summary>A caixa ganhou foco: libera o atalho global para as teclas chegarem aqui.</summary>
    internal void BeginHotkeyRecording()
    {
        if (_hotkeySuspended) return;
        _hotkeySuspended = true;
        _suspendHotkey?.Invoke();
    }

    /// <summary>A caixa perdeu foco (ou a janela fechou): o atalho global volta a valer.</summary>
    internal void EndHotkeyRecording()
    {
        if (!_hotkeySuspended) return;
        _hotkeySuspended = false;
        _resumeHotkey?.Invoke();
    }

    // ─────────────────────────────── restaurar / fechar ───────────────────────────────

    internal void RestoreDefaults()
    {
        var previous = (_draft.HotkeyModifiers, _draft.HotkeyKey);
        _draft = new AppSettings();
        _failedHotkey = null;
        _hotkeyInUse = false;
        _hotkeyRejection = null;
        LoadControls();
        bool hotkeyChanged = previous != (_draft.HotkeyModifiers, _draft.HotkeyKey);
        Commit(hotkeyChanged ? previous : null);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _previewTimer.Stop();
        FlushPendingChanges(); // opacidade/limites ainda não entregues
        EndHotkeyRecording();
    }

    // ─────────────────────────────── visual derivado ───────────────────────────────

    private void UpdateDerivedViews()
    {
        var s = _draft;
        CornerText.Text = s.Position switch
        {
            Corner.TopRight => "Superior direito",
            Corner.BottomLeft => "Inferior esquerdo",
            Corner.BottomRight => "Inferior direito",
            _ => "Superior esquerdo",
        };
        OpacityText.Text = ((int)Math.Round(s.BackgroundOpacity * 100)).ToString(CultureInfo.InvariantCulture) + "%";

        ThresholdPanel.IsEnabled = s.ColorByFps;
        ThresholdPanel.Opacity = s.ColorByFps ? 1 : 0.4;
        Legend.Opacity = s.ColorByFps ? 1 : 0.35;
        var ci = CultureInfo.InvariantCulture;
        LegendGood.Text = s.GoodFpsMin.ToString(ci) + "+";
        LegendOk.Text = s.OkFpsMin == s.GoodFpsMin - 1
            ? s.OkFpsMin.ToString(ci)
            : s.OkFpsMin.ToString(ci) + "–" + (s.GoodFpsMin - 1).ToString(ci);
        LegendBad.Text = "abaixo de " + s.OkFpsMin.ToString(ci);

        PreviewCard.ApplySettings(s);
        PreviewCard.HorizontalAlignment = s.Position is Corner.TopRight or Corner.BottomRight
            ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        PreviewCard.VerticalAlignment = s.Position is Corner.BottomLeft or Corner.BottomRight
            ? VerticalAlignment.Bottom : VerticalAlignment.Top;
    }

    // ─────────────────────────────── prévia animada ───────────────────────────────

    private void SeedPreview()
    {
        for (int i = 0; i < HistoryLength; i++)
            _history[i] = NextFrameTime(TargetFps());
        ShowPreviewFrame();
    }

    /// <summary>Avança a prévia em um passo (chamado pelo timer de 250 ms). Não aloca arrays.</summary>
    internal void AdvancePreview()
    {
        _phase += 0.25;
        Array.Copy(_history, SamplesPerTick, _history, 0, HistoryLength - SamplesPerTick);
        double fps = TargetFps();
        for (int i = HistoryLength - SamplesPerTick; i < HistoryLength; i++)
            _history[i] = NextFrameTime(fps);
        ShowPreviewFrame();
    }

    /// <summary>FPS de exemplo oscilando entre ~70 e ~150.</summary>
    private double TargetFps() => 110 + 30 * Math.Sin(_phase * 0.8) + 9 * Math.Sin(_phase * 2.3 + 1);

    private float NextFrameTime(double fps)
    {
        double ft = 1000 / fps * (1 + (_rnd.NextDouble() - 0.5) * 0.18);
        if (_rnd.Next(45) == 0) ft *= 1.7 + _rnd.NextDouble(); // engasgo ocasional
        return (float)ft;
    }

    private void ShowPreviewFrame()
    {
        double fps = TargetFps() + (_rnd.NextDouble() - 0.5) * 3;
        var stats = new StatsSnapshot(fps, 1000 / fps, fps * 0.78, _history, true);
        PreviewCard.ShowData(new OverlayData(stats, PreviewProcessName));
    }

    // ─────────────────────────────── janela ───────────────────────────────

    private void ApplyDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        try
        {
            int on = 1;
            Win32.DwmSetWindowAttribute(hwnd, Win32.DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
            int caption = 0x00120D0B; // COLORREF (0x00BBGGRR) de #0B0D12
            Win32.DwmSetWindowAttribute(hwnd, Win32.DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
        }
        catch (Exception) { /* só estética: sistemas sem DWM ficam com a barra padrão */ }
    }

    private static ImageSource? CreateWindowIcon()
    {
        try
        {
            using var icon = IconFactory.Create();
            var source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception) { return null; }
    }
}
