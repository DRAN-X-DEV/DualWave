using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DualWave.App.Themes;
using DualWave.App.ViewModels;
using DualWave.App.Views;

namespace DualWave.App.Services;

/// <summary>Owns the notification icon, its context menu, and the on-demand tray popover.</summary>
public sealed class TrayController : IDisposable
{
    private readonly MainWindow _window;
    private readonly MainViewModel _vm;
    private readonly Action _exit;
    private readonly TrayIcon _icon;
    private readonly ContextMenu _menu;
    private readonly TrayPopoverWindow _popover;
    private readonly MenuItem _muteAll;
    private readonly MenuItem _pause;
    private readonly MenuItem _startWithWindows;
    private readonly Dictionary<string, MenuItem> _presets = new(StringComparer.Ordinal);
    private int _disposed;

    public TrayController(MainWindow window, MainViewModel vm, Action exit)
    {
        _window = window;
        _vm = vm;
        _exit = exit;
        _icon = new TrayIcon();
        _icon.LeftClick += ToggleWindow;
        _icon.RightClick += ShowMenu;

        _muteAll = new MenuItem { Header = "Mute Windows output", IsCheckable = true };
        _muteAll.Click += (_, _) => _vm.MasterMute = !_vm.MasterMute;
        _pause = new MenuItem { Header = "Pause routing", IsCheckable = true };
        _pause.Click += async (_, _) => await _vm.TogglePauseAsync();
        _startWithWindows = new MenuItem { Header = "Start with Windows", IsCheckable = true };
        _startWithWindows.Click += (_, _) => _vm.StartWithWindows = !_vm.StartWithWindows;

        _menu = BuildMenu();
        _popover = new TrayPopoverWindow(vm);
        _popover.OpenRequested += ShowWindow;

        _vm.PropertyChanged += OnViewModelChanged;
        _vm.Host.Changed += OnHostChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        Update();
    }

    /// <summary>True when the shell accepted the notification icon.</summary>
    public bool IconAdded => _icon.IsAdded;

    /// <summary>Opens the popover without a real click; used by --tray-test.</summary>
    public void ShowPopoverForTest() => _popover.ShowNearCursor();

    private ContextMenu BuildMenu()
    {
        var menu = new ContextMenu
        {
            Background = (System.Windows.Media.Brush)Application.Current.FindResource("CardBrush"),
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("TextBrush"),
            BorderBrush = (System.Windows.Media.Brush)Application.Current.FindResource("HairlineBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            HasDropShadow = true
        };

        var show = new MenuItem { Header = "Show DualWave", FontWeight = FontWeights.SemiBold };
        show.Click += (_, _) => ShowWindow();
        menu.Items.Add(show);
        menu.Items.Add(new Separator());

        var presets = new MenuItem { Header = "Presets" };
        AddPreset(presets, "Balanced", "Balanced");
        AddPreset(presets, "Music", "Standard");
        AddPreset(presets, "Movie", "CinemaSurround");
        AddPreset(presets, "Night", "NightDialogue");
        AddPreset(presets, "Bass", "BassTheatre");
        AddPreset(presets, "Voice", "VoiceFocus");
        menu.Items.Add(presets);
        menu.Items.Add(new Separator());
        menu.Items.Add(_muteAll);
        menu.Items.Add(_pause);
        menu.Items.Add(_startWithWindows);
        menu.Items.Add(new Separator());

        var copyDiag = new MenuItem { Header = "Copy diagnostics" };
        copyDiag.Click += (_, _) =>
        {
            try { System.Windows.Clipboard.SetText(_vm.Host.CopyDiagnosticsText()); }
            catch { /* Clipboard may be unavailable; ignore. */ }
        };
        menu.Items.Add(copyDiag);
        menu.Items.Add(new Separator());

        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => _exit();
        menu.Items.Add(exit);
        return menu;
    }
    private void AddPreset(MenuItem parent, string header, string preset)
    {
        var item = new MenuItem { Header = header, IsCheckable = true, Tag = preset };
        item.Click += (_, _) => _vm.SetPreset(preset);
        parent.Items.Add(item);
        _presets[preset] = item;
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Update();

    private void OnHostChanged()
    {
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(Update);
        else
            Update();
    }

    private void OnThemeChanged()
    {
        _icon.SetDarkTheme(ThemeManager.IsDark);
        _menu.Background = (System.Windows.Media.Brush)Application.Current.FindResource("CardBrush");
        _menu.Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("TextBrush");
        _menu.BorderBrush = (System.Windows.Media.Brush)Application.Current.FindResource("HairlineBrush");
    }

    private void Update()
    {
        var state = _vm.IsPaused ? "Paused"
            : _vm.NeedsCable ? "Setup needed"
            : _vm.Host.BluetoothReconnecting ? "Reconnecting"
            : _vm.Host.BothRunning ? "Playing on 2 speakers"
            : _vm.Host.LaptopRunning ? "Playing on laptop only"
            : "Starting";
        var preset = _vm.Preset switch
        {
            "Balanced" => "Balanced",
            "Lite" => "Legacy preset",
            "CinemaSurround" => "Movie",
            "NightDialogue" => "Night",
            "BassTheatre" => "Bass",
            "VoiceFocus" => "Voice",
            _ => "Music"
        };
        _icon.SetTooltip($"DualWave — {preset} · {state}");
        _icon.SetAlert(_vm.IsPaused || _vm.HasError || (_vm.BluetoothPresent && !_vm.Host.BluetoothRunning));

        _muteAll.IsChecked = _vm.MasterMute;
        _pause.IsChecked = _vm.IsPaused;
        _startWithWindows.IsChecked = _vm.StartWithWindows;
        foreach (var (key, item) in _presets)
        {
            item.IsChecked = _vm.Preset == key;
            // Night and Bass change the Bluetooth feed, which Lite mode never renders.
            item.Visibility = DualWave.Core.Dsp.PresetLibrary.IsAvailableInLiteMode(key) || !_vm.IsLiteMode
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void ToggleWindow()
    {
        if (_window.IsVisible && _window.WindowState != WindowState.Minimized && _window.IsActive)
            _window.HideToTray();
        else
            ShowWindow();
    }

    private void ShowWindow()
    {
        _popover.Hide();
        _window.ShowFromTray();
    }

    private void ShowMenu()
    {
        Update();
        _menu.Placement = PlacementMode.MousePoint;
        _menu.PlacementTarget = _window;
        _menu.IsOpen = true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _vm.PropertyChanged -= OnViewModelChanged;
        _vm.Host.Changed -= OnHostChanged;
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _popover.Close();
        _menu.IsOpen = false;
        _icon.Dispose();
    }
}
