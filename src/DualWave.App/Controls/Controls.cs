using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DualWave.App.Controls;

public enum SpeakerState { Connected, Reconnecting, Off }
public enum StatusKind { Neutral, Success, Warning, Error }

public sealed class GlassCard : ContentControl
{
    static GlassCard() => DefaultStyleKeyProperty.OverrideMetadata(typeof(GlassCard), new FrameworkPropertyMetadata(typeof(GlassCard)));
}

/// <summary>Large slider whose silver fill tracks the thumb; the fill width is updated in code.</summary>
public sealed class BigSlider : Slider
{
    private FrameworkElement? _fill;
    private FrameworkElement? _grid;
    private const double ThumbSize = 22;

    static BigSlider() => DefaultStyleKeyProperty.OverrideMetadata(typeof(BigSlider), new FrameworkPropertyMetadata(typeof(BigSlider)));

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _fill = GetTemplateChild("PART_Fill") as FrameworkElement;
        _grid = GetTemplateChild("PART_TrackGrid") as FrameworkElement;
        if (_grid is not null) _grid.SizeChanged += (_, _) => UpdateFill();
        UpdateFill();
    }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        UpdateFill();
    }

    private void UpdateFill()
    {
        if (_fill is null || _grid is null) return;
        var width = _grid.ActualWidth;
        if (width <= 0) return;
        var ratio = (Value - Minimum) / Math.Max(1e-9, Maximum - Minimum);
        _fill.Width = Math.Max(0, ratio * (width - ThumbSize) + ThumbSize / 2);
    }
}

/// <summary>iOS-style switch. The thumb animates in code so Windows animation settings are respected.</summary>
public sealed class ToggleSwitch : ToggleButton
{
    private TranslateTransform? _thumb;

    static ToggleSwitch() => DefaultStyleKeyProperty.OverrideMetadata(typeof(ToggleSwitch), new FrameworkPropertyMetadata(typeof(ToggleSwitch)));

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _thumb = GetTemplateChild("ThumbTransform") as TranslateTransform;
        UpdateThumb(animate: false);
    }

    protected override void OnChecked(RoutedEventArgs e) { base.OnChecked(e); UpdateThumb(animate: true); }
    protected override void OnUnchecked(RoutedEventArgs e) { base.OnUnchecked(e); UpdateThumb(animate: true); }

    private void UpdateThumb(bool animate)
    {
        if (_thumb is null) return;
        var to = IsChecked == true ? 18 : 0;
        if (animate && Motion.Enabled)
        {
            _thumb.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(to, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            _thumb.BeginAnimation(TranslateTransform.XProperty, null);
            _thumb.X = to;
        }
    }
}

/// <summary>Horizontal segmented picker. Items are strings or small view models.</summary>
public sealed class SegmentedControl : ListBox
{
    static SegmentedControl() => DefaultStyleKeyProperty.OverrideMetadata(typeof(SegmentedControl), new FrameworkPropertyMetadata(typeof(SegmentedControl)));
}

/// <summary>A preset tile: icon, title, caption, selected glow.</summary>
public sealed class PresetTile : RadioButton
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(PresetTile), new PropertyMetadata(""));
    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(nameof(Caption), typeof(string), typeof(PresetTile), new PropertyMetadata(""));
    public static readonly DependencyProperty IconDataProperty = DependencyProperty.Register(nameof(IconData), typeof(Geometry), typeof(PresetTile), new PropertyMetadata(null));

    static PresetTile() => DefaultStyleKeyProperty.OverrideMetadata(typeof(PresetTile), new FrameworkPropertyMetadata(typeof(PresetTile)));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    public Geometry? IconData { get => (Geometry?)GetValue(IconDataProperty); set => SetValue(IconDataProperty, value); }
}

/// <summary>Clickable speaker illustration with live glow, status dot, and seven-bar meter.</summary>
public sealed class SpeakerOrb : Button
{
    public static readonly DependencyProperty SpeakerNameProperty = DependencyProperty.Register(nameof(SpeakerName), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));
    public static readonly DependencyProperty StatusTextProperty = DependencyProperty.Register(nameof(StatusText), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level), typeof(double), typeof(SpeakerOrb), new PropertyMetadata(0.0));
    public static readonly DependencyProperty PeakProperty = DependencyProperty.Register(nameof(Peak), typeof(double), typeof(SpeakerOrb), new PropertyMetadata(0.0));
    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(nameof(State), typeof(SpeakerState), typeof(SpeakerOrb), new PropertyMetadata(SpeakerState.Connected));
    public static readonly DependencyProperty IsBluetoothProperty = DependencyProperty.Register(nameof(IsBluetooth), typeof(bool), typeof(SpeakerOrb), new PropertyMetadata(false));
    public static readonly DependencyProperty BatteryTextProperty = DependencyProperty.Register(nameof(BatteryText), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));
    /// <summary>The untouched Windows name, shown in the tooltip when the display name is shortened.</summary>
    public static readonly DependencyProperty FullNameProperty = DependencyProperty.Register(nameof(FullName), typeof(string), typeof(SpeakerOrb), new PropertyMetadata(""));

    static SpeakerOrb() => DefaultStyleKeyProperty.OverrideMetadata(typeof(SpeakerOrb), new FrameworkPropertyMetadata(typeof(SpeakerOrb)));

    public string SpeakerName { get => (string)GetValue(SpeakerNameProperty); set => SetValue(SpeakerNameProperty, value); }
    public string StatusText { get => (string)GetValue(StatusTextProperty); set => SetValue(StatusTextProperty, value); }
    public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public double Peak { get => (double)GetValue(PeakProperty); set => SetValue(PeakProperty, value); }
    public SpeakerState State { get => (SpeakerState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public bool IsBluetooth { get => (bool)GetValue(IsBluetoothProperty); set => SetValue(IsBluetoothProperty, value); }
    public string BatteryText { get => (string)GetValue(BatteryTextProperty); set => SetValue(BatteryTextProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string FullName { get => (string)GetValue(FullNameProperty); set => SetValue(FullNameProperty, value); }
}

/// <summary>Seven silver bars, centre tallest; driven by smoothed level values.</summary>
public sealed class LevelBars : FrameworkElement
{
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level), typeof(double), typeof(LevelBars),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PeakProperty = DependencyProperty.Register(nameof(Peak), typeof(double), typeof(LevelBars),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(nameof(BarBrush), typeof(Brush), typeof(LevelBars),
        new FrameworkPropertyMetadata(Brushes.Silver, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty IsPausedProperty = DependencyProperty.Register(nameof(IsPaused), typeof(bool), typeof(LevelBars),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly double[] Shape = [0.30, 0.45, 0.65, 1.0, 0.65, 0.45, 0.30];

    public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public double Peak { get => (double)GetValue(PeakProperty); set => SetValue(PeakProperty, value); }
    public Brush BarBrush { get => (Brush)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public bool IsPaused { get => (bool)GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;
        var level = IsPaused ? 0 : Math.Clamp(Level, 0, 1);
        var brush = BarBrush ?? Brushes.Silver;
        var gap = Math.Max(1.5, width * 0.045);
        var barWidth = Math.Max(1.5, (width - gap * 6) / 7);
        var scale = 0.28 + 0.72 * level;
        for (var i = 0; i < 7; i++)
        {
            var barHeight = Math.Max(2, height * Shape[i] * scale);
            var x = i * (barWidth + gap);
            var y = height - barHeight;
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, barWidth, barHeight), barWidth / 2, barWidth / 2);
        }
    }
}

/// <summary>Modal bottom sheet with a scrim, slide animation, drag-down dismissal, and Esc support.</summary>
public sealed class BottomSheet : ContentControl
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(BottomSheet),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsOpenChanged));
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(BottomSheet), new PropertyMetadata(""));

    private FrameworkElement? _root;
    private FrameworkElement? _scrim;
    private FrameworkElement? _panel;
    private TranslateTransform? _transform;
    private bool _dragging;
    private Point _dragStart;
    private double _dragStartY;

    static BottomSheet() => DefaultStyleKeyProperty.OverrideMetadata(typeof(BottomSheet), new FrameworkPropertyMetadata(typeof(BottomSheet)));

    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _root = GetTemplateChild("Root") as FrameworkElement;
        _scrim = GetTemplateChild("Scrim") as FrameworkElement;
        _panel = GetTemplateChild("Panel") as FrameworkElement;
        _transform = GetTemplateChild("PanelTransform") as TranslateTransform;
        if (_scrim is not null) _scrim.MouseLeftButtonDown += (_, _) => IsOpen = false;
        var close = GetTemplateChild("CloseButton") as Button;
        if (close is not null) close.Click += (_, _) => IsOpen = false;
        if (_panel is not null)
        {
            _panel.MouseLeftButtonDown += OnPanelDown;
            _panel.MouseMove += OnPanelMove;
            _panel.MouseLeftButtonUp += OnPanelUp;
        }
        if (_root is not null) _root.Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        if (_root is not null && IsOpen) SetOpenVisual();
    }

    private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var sheet = (BottomSheet)d;
        if (sheet._root is null) return;
        if ((bool)e.NewValue) sheet.AnimateOpen();
        else sheet.AnimateClose();
    }

    private void SetOpenVisual()
    {
        if (_root is null) return;
        _root.Visibility = Visibility.Visible;
        if (_scrim is not null) _scrim.Opacity = 1;
        if (_transform is not null) _transform.Y = 0;
    }

    private void AnimateOpen()
    {
        if (_root is null || _scrim is null || _transform is null) return;
        _root.Visibility = Visibility.Visible;
        _transform.BeginAnimation(TranslateTransform.YProperty, null);
        _scrim.BeginAnimation(OpacityProperty, null);
        if (!Motion.Enabled) { SetOpenVisual(); return; }
        _transform.Y = 36;
        _scrim.Opacity = 0;
        _transform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        _scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
    }

    private void AnimateClose()
    {
        if (_root is null || _scrim is null || _transform is null) { if (_root is not null) _root.Visibility = Visibility.Collapsed; return; }
        if (!Motion.Enabled) { _root.Visibility = Visibility.Collapsed; return; }
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
        fade.Completed += (_, _) => { if (!IsOpen) _root.Visibility = Visibility.Collapsed; };
        _scrim.BeginAnimation(OpacityProperty, fade);
        _transform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(40, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
    }

    private void OnPanelDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_panel is null || e.GetPosition(_panel).Y > 64) return;
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null) return;
        _dragging = true;
        _dragStart = e.GetPosition(this);
        _dragStartY = _transform?.Y ?? 0;
        _panel.CaptureMouse();
        e.Handled = true;
    }

    private void OnPanelMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_dragging || _transform is null) return;
        var delta = e.GetPosition(this).Y - _dragStart.Y;
        _transform.Y = Math.Max(0, _dragStartY + delta);
    }

    private void OnPanelUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        _panel?.ReleaseMouseCapture();
        if (_transform is null) return;
        if (_transform.Y > 90) { IsOpen = false; return; }
        if (Motion.Enabled)
            _transform.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        else _transform.Y = 0;
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T match) return match;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }
}

/// <summary>Small glass toast that auto-dismisses after four seconds.</summary>
public sealed class ToastPill : ContentControl
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(ToastPill),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsOpenChanged));
    private readonly System.Windows.Threading.DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private FrameworkElement? _root;

    static ToastPill() => DefaultStyleKeyProperty.OverrideMetadata(typeof(ToastPill), new FrameworkPropertyMetadata(typeof(ToastPill)));

    public ToastPill() { _timer.Tick += (_, _) => { _timer.Stop(); IsOpen = false; }; }

    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    public void Show(string message)
    {
        Content = message;
        IsOpen = true;
        _timer.Stop();
        _timer.Start();
    }

    public void Show(string message, string actionLabel, Func<Task> action)
    {
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, VerticalAlignment = VerticalAlignment.Center };
        var button = new Button { Content = actionLabel, Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(12, 4, 12, 4) };
        button.Click += async (_, _) =>
        {
            IsOpen = false;
            try { await action(); } catch { }
        };
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { text, button } };
        IsOpen = true;
        _timer.Stop();
        _timer.Start();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _root = GetTemplateChild("Root") as FrameworkElement;
        if (_root is not null) _root.Opacity = IsOpen ? 1 : 0;
    }

    private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var toast = (ToastPill)d;
        if (toast._root is null) return;
        var to = (bool)e.NewValue ? 1 : 0;
        if (Motion.Enabled)
            toast._root.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(180)));
        else toast._root.Opacity = to;
    }
}

public sealed class StatusPill : ContentControl
{
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(StatusKind), typeof(StatusPill), new PropertyMetadata(StatusKind.Neutral));

    static StatusPill() => DefaultStyleKeyProperty.OverrideMetadata(typeof(StatusPill), new FrameworkPropertyMetadata(typeof(StatusPill)));

    public StatusKind Status { get => (StatusKind)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
}

/// <summary>Seven-bar brand glyph; optionally draws the rounded app tile.</summary>
public sealed class BrandLogo : FrameworkElement
{
    public static readonly DependencyProperty ShowTileProperty = DependencyProperty.Register(nameof(ShowTile), typeof(bool), typeof(BrandLogo),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(nameof(BarBrush), typeof(Brush), typeof(BrandLogo),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly double[] Heights = [80, 145, 290, 625, 290, 145, 80];
    private static readonly double[] Xs = [265, 342, 420, 498, 576, 654, 731];
    private static readonly LinearGradientBrush Silver = CreateSilver();
    private static readonly LinearGradientBrush Rim = CreateRim();
    private static readonly LinearGradientBrush Tile = CreateTile();

    public bool ShowTile { get => (bool)GetValue(ShowTileProperty); set => SetValue(ShowTileProperty, value); }
    public Brush? BarBrush { get => (Brush?)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }

    private static LinearGradientBrush CreateSilver()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0.26, 0), EndPoint = new Point(0.76, 0) };
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x8C, 0x8C, 0x8C), 0));
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0xF4, 0xF4, 0xF4), 0.35));
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x9A, 0x9A, 0x9A), 1));
        b.Freeze(); return b;
    }
    private static LinearGradientBrush CreateRim()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0xCF, 0xCF, 0xCF), 0));
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x6A, 0x6A, 0x6A), 0.5));
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x2A, 0x2A, 0x2A), 1));
        b.Freeze(); return b;
    }
    private static LinearGradientBrush CreateTile()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x1C, 0x1C, 0x1C), 0));
        b.GradientStops.Add(new GradientStop(Color.FromRgb(0x03, 0x03, 0x03), 1));
        b.Freeze(); return b;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth; var h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        if (ShowTile)
        {
            dc.DrawRoundedRectangle(Rim, null, new Rect(0, 0, w, h), w * 0.225, w * 0.225);
            var inset = w * 0.0215;
            dc.DrawRoundedRectangle(Tile, null, new Rect(inset, inset, w - inset * 2, h - inset * 2), w * 0.205, w * 0.205);
        }
        var brush = BarBrush ?? Silver;
        for (var i = 0; i < 7; i++)
        {
            var bh = Heights[i] / 1024.0 * h;
            var bw = 28 / 1024.0 * w;
            var x = Xs[i] / 1024.0 * w;
            var y = (h - bh) / 2;
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, bw, bh), Math.Max(0.5, 3 / 1024.0 * w), Math.Max(0.5, 3 / 1024.0 * w));
        }
    }
}

public static class Motion
{
    public static bool Enabled => SystemParameters.ClientAreaAnimation;
}
