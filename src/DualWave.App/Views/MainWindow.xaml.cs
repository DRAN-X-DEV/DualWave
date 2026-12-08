using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DualWave.App.Controls;
using DualWave.App.Services;
using DualWave.App.Themes;
using DualWave.App.ViewModels;
using DualWave.App.Views;

namespace DualWave.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ISheetView? _sheetView;
    private bool _syncing;
    private bool _loaded;
    private bool _setupOpen;
    private bool _allowClose;
    private bool _hiddenToTray;

    /// <summary>Set by screenshot automation so transient toasts do not cover captured screens.</summary>
    public bool SuppressToasts { get; set; }

    /// <summary>True when the window is hidden in the notification area rather than closed.</summary>
    public bool IsHiddenToTray => _hiddenToTray;

    /// <summary>Completes once the host and first frame are ready; used by screenshot automation.</summary>
    public Task ReadyAsync() => _ready.Task;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        _vm.PropertyChanged += OnViewModelChanged;
        _vm.ToastRequested += message => { if (!SuppressToasts) Toast.Show(message); };
        _vm.ActionToastRequested += (message, label, action) => { if (!SuppressToasts) Toast.Show(message, label, action); };
        _vm.SetupRequested += OpenSetup;
        SourceInitialized += (_, _) => WindowEffects.Apply(this);
        ThemeManager.ThemeChanged += OnThemeChanged;
        Loaded += OnLoaded;
        Closed += OnClosed;
        Closing += OnClosing;
        IsVisibleChanged += (_, _) => UpdateVisibility();
        StateChanged += (_, _) => UpdateVisibility();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        WindowEffects.Apply(this);
        try
        {
            await _vm.InitializeAsync();
            SyncPresetTiles();
            AnimateSurround(instant: true);
            if (_vm.Host is RealAudioHost && !_vm.Settings.WizardCompleted)
                OpenSetup();
            else if (_vm.NeedsCable)
                Toast.Show("No virtual cable found. Tap Fix it to run setup.");
        }
        catch (Exception ex)
        {
            Toast.Show($"DualWave could not start audio: {ex.Message}");
        }
        finally { _ready.TrySetResult(); }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _vm.PropertyChanged -= OnViewModelChanged;
        _vm.Dispose();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;
        if (!_vm.Settings.CloseToTray) return;
        e.Cancel = true;
        HideToTray();
    }

    private void UpdateVisibility()
    {
        if (_hiddenToTray && IsVisible) _hiddenToTray = false;
        _vm.SetWindowVisible(IsVisible && WindowState != WindowState.Minimized);
    }

    public void HideToTray()
    {
        _hiddenToTray = true;
        Hide();
        _vm.SetWindowVisible(false);
    }

    public void ShowFromTray()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        _hiddenToTray = false;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        _vm.SetWindowVisible(true);
    }

    /// <summary>Allows the window to close for a real exit (tray Exit, session ending, or closeToTray off).</summary>
    public void AllowClose() => _allowClose = true;

    private void OnThemeChanged() => WindowEffects.Apply(this);

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Preset) or nameof(MainViewModel.ShowSurround) or "")
        {
            SyncPresetTiles();
            AnimateSurround();
        }
    }

    private void SyncPresetTiles()
    {
        if (TileStandard is null) return;
        _syncing = true;
        try
        {
            TileLite.IsChecked = _vm.IsBalanced;
            TileStandard.IsChecked = _vm.IsMusic;
            TileCinema.IsChecked = _vm.IsMovie;
            TileNight.IsChecked = _vm.IsNight;
            TileVoice.IsChecked = _vm.IsVoice;

            TileBass.IsChecked = _vm.IsBass;
            TileBass.Visibility = TileNight.Visibility = _vm.ShowNightAndBassPresets
                ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _syncing = false; }
    }

    private void Preset_Checked(object sender, RoutedEventArgs e)
    {
        if (_syncing || sender is not PresetTile { Tag: string preset }) return;
        _vm.SetPreset(preset);
        AnimateSurround();
    }

    private void Ab_Click(object sender, RoutedEventArgs e) => _vm.ToggleBypass();
    private void MonoTest_Click(object sender, RoutedEventArgs e) => Toast.Show(_vm.MonoCompatibilityText);

    private void AnimateSurround(bool instant = false)
    {
        if (SurroundPanel is null) return;
        var show = _vm.ShowSurround;
        if (instant || !Motion.Enabled)
        {
            SurroundPanel.BeginAnimation(MaxHeightProperty, null);
            SurroundPanel.BeginAnimation(OpacityProperty, null);
            SurroundTransform.BeginAnimation(TranslateTransform.YProperty, null);
            SurroundPanel.MaxHeight = show ? 64 : 0;
            SurroundPanel.Opacity = show ? 1 : 0;
            SurroundTransform.Y = 0;
            SurroundPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        if (show)
        {
            SurroundPanel.Visibility = Visibility.Visible;
            SurroundPanel.BeginAnimation(MaxHeightProperty, new DoubleAnimation(64, TimeSpan.FromMilliseconds(280))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            SurroundPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
            SurroundTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(280))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
            fade.Completed += (_, _) => { if (!_vm.ShowSurround) SurroundPanel.Visibility = Visibility.Collapsed; };
            SurroundPanel.BeginAnimation(OpacityProperty, fade);
            SurroundPanel.BeginAnimation(MaxHeightProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
            SurroundTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, TimeSpan.FromMilliseconds(180)));
        }
    }

    private void Mute_Click(object sender, RoutedEventArgs e) => _vm.MasterMute = !_vm.MasterMute;

    private void RenameLaptop_Click(object sender, RoutedEventArgs e) => RenameDevice(0);
    private void RenameBluetooth_Click(object sender, RoutedEventArgs e) => RenameDevice(1);

    private void RenameDevice(int index)
    {
        var display = index == 0 ? _vm.LaptopDisplay : _vm.BluetoothDisplay;
        var dialog = new RenameDeviceWindow(display.DisplayName, display.FullName) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        _vm.RenameDevice(index, dialog.Result);
        Toast.Show(dialog.Result.Length == 0
            ? "Name restored to the Windows name."
            : $"Renamed to {dialog.Result}.");
    }


    private async void ConnectBluetooth_Click(object sender, RoutedEventArgs e) => await _vm.ReconnectNowAsync();

    private void ChooseOutputs_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (Button)sender };
        var candidates = _vm.Host.RenderEndpoints
            .Where(DualWave.Core.Abstractions.DeviceSelection.IsSelectable)
            .OrderBy(endpoint => endpoint.Name)
            .ToArray();
        for (var slot = 0; slot < 2; slot++)
        {
            var index = slot;
            var currentId = _vm.Settings.Outputs.ElementAtOrDefault(index)?.EndpointId;
            var name = index == 0 ? _vm.LaptopName : _vm.BluetoothName;
            var label = index == 0 ? "Primary" : "Secondary";
            var picker = new MenuItem { Header = $"{label}: {name}", IsEnabled = candidates.Length > 0 };
            foreach (var endpoint in candidates)
            {
                var isCurrent = string.Equals(endpoint.Id, currentId, StringComparison.OrdinalIgnoreCase);
                var item = new MenuItem
                {
                    Header = _vm.GetEndpointDisplay(endpoint).DisplayName,
                    ToolTip = endpoint.Name,
                    IsCheckable = true,
                    IsChecked = isCurrent
                };
                item.Click += (_, _) => _vm.ApplyEndpoint(index, endpoint.Id);
                picker.Items.Add(item);
            }
            menu.Items.Add(picker);
        }

        var primary = _vm.Settings.Outputs.ElementAtOrDefault(0)?.EndpointId;
        var secondary = _vm.Settings.Outputs.ElementAtOrDefault(1)?.EndpointId;
        var swap = new MenuItem
        {
            Header = "Swap outputs",
            IsEnabled = candidates.Any(x => x.Id == primary) && candidates.Any(x => x.Id == secondary) && primary != secondary
        };
        swap.Click += (_, _) => { if (secondary is not null) _vm.ApplyEndpoint(0, secondary); };
        menu.Items.Add(swap);
        var refresh = new MenuItem { Header = "Refresh devices" };
        refresh.Click += (_, _) => _vm.Host.RefreshDevices();
        menu.Items.Add(refresh);
        menu.IsOpen = true;
    }

    private void SoundCheck_Click(object sender, RoutedEventArgs e) =>
        ShowSheet("Sound check", new SoundCheckView(_vm));

    private void FixSync_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Host.IsLiteMode)
        {
            ShowSpeakerSheet(0);
            Toast.Show("Turn off automatic alignment to adjust the primary output delay.");
            return;
        }
        if (!_vm.Host.BothRunning)
        {
            Toast.Show("Both speakers must be playing before Fix sync can listen.");
            return;
        }
        ShowSheet("Fix sync", new CalibrationView(_vm));

    }

    private void Settings_Click(object sender, RoutedEventArgs e) => ShowSheet("Settings", new SettingsView(_vm));

    private void LaptopSpeaker_Click(object sender, RoutedEventArgs e) => ShowSheet("Primary output", new SpeakerSheetView(_vm, 0));

    private void BluetoothSpeaker_Click(object sender, RoutedEventArgs e) => ShowSheet(_vm.BluetoothName, new SpeakerSheetView(_vm, 1));


    private void ShowSheet(string title, object content)
    {
        if (_sheetView is not null) _sheetView.CloseRequested -= CloseSheet;
        Sheet.Title = title;
        Sheet.Content = content;
        _sheetView = content as ISheetView;
        if (_sheetView is not null) _sheetView.CloseRequested += CloseSheet;
        Sheet.IsOpen = true;
    }

    private void CloseSheet() => Sheet.IsOpen = false;

    /// <summary>Opens the wizard even when settings say setup is complete (used by --setup).</summary>
    public void OpenSetupNow() => OpenSetup();

    // Screenshot and automation entry points keep the real UI paths exercised.
    public void ShowSettingsSheet() => ShowSheet("Settings", new SettingsView(_vm));
    public void ShowSpeakerSheet(int index) => ShowSheet(index == 0 ? _vm.LaptopName : _vm.BluetoothName, new SpeakerSheetView(_vm, index));
    public void ShowCalibrationSheet() => ShowSheet("Fix sync", new CalibrationView(_vm));
    public void ShowAvSheet() => ShowSheet("A/V sync", new AvHelpView(_vm));
    public void CloseOpenSheet() => Sheet.IsOpen = false;

    private async void FixError_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.NeedsCable)
        {
            OpenSetup();
            return;
        }
        var (ok, message) = await _vm.Host.ApplyDefaultsAsync();
        Toast.Show(message);
        if (!ok) _vm.RefreshAll();
    }

    private void OpenSetup()
    {
        if (_setupOpen) return;
        _setupOpen = true;
        try
        {
            var setup = new SetupWindow(_vm) { Owner = this };
            if (setup.ShowDialog() == true)
            {
                _vm.MarkSetupComplete();
                SyncPresetTiles();
                AnimateSurround(instant: true);
                Toast.Show("You're all set.");
            }
        }
        finally { _setupOpen = false; }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Sheet.IsOpen)
        {
            Sheet.IsOpen = false;
            e.Handled = true;
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
