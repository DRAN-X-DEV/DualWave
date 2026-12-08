using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DualWave.App.Controls;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

public partial class SpeakerSheetView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly int _index;
    private bool _init = true;

    public SpeakerSheetView(MainViewModel vm, int index)
    {
        InitializeComponent();
        _vm = vm;
        _index = index;
        DataContext = vm;
        EndpointText.Text = index == 0 ? "Primary output" : "Secondary output";
        Plays.ItemsSource = index == 0
            ? new[] { "Everything", "Front" }
            : new[] { "Everything", "Surround & Bass" };
        Plays.SelectedItem = index == 0 ? vm.LaptopRoleDisplay : vm.BluetoothRoleDisplay;

        SoloButton.IsEnabled = !vm.IsLiteMode;
        VolumeSlider.Value = index == 0 ? vm.LaptopVolume : vm.BluetoothVolume;
        MuteToggle.IsChecked = index == 0 ? vm.LaptopMute : vm.BluetoothMute;
        AutoToggle.IsChecked = index == 0 ? vm.LaptopAutoAlign : vm.BluetoothAutoAlign;
        DelaySlider.Value = index == 0 ? vm.LaptopDelay : vm.BluetoothDelay;
        TrimSlider.Value = vm.BluetoothTrim;
        var eq = vm.Settings.Outputs[index];
        EqToggle.IsChecked = eq.EqEnabled;
        var eqGains = eq.EqBandsDb is { Length: >= 5 } ? eq.EqBandsDb : new double[5];
        var eqSliders = new[] { Eq0, Eq1, Eq2, Eq3, Eq4 };
        var eqLabels = new[] { EqText0, EqText1, EqText2, EqText3, EqText4 };
        for (var band = 0; band < 5; band++)
        {
            eqSliders[band].Value = Math.Clamp(eqGains[band], -6, 6);
            eqLabels[band].Text = $"{eqSliders[band].Value:+0.0;-0.0;0.0}";
        }
        var native = index == 1 && vm.IsLiteMode;
        DirectPlaybackHint.Visibility = native ? Visibility.Visible : Visibility.Collapsed;
        RoleEffects.Visibility = native ? Visibility.Collapsed : Visibility.Visible;
        BalanceSlider.Value = eq.Balance;
        BalanceSlider.IsEnabled = Plays.IsEnabled = EqToggle.IsEnabled = ResetEqButton.IsEnabled = AutoToggle.IsEnabled = !native;
        foreach (var slider in eqSliders) slider.IsEnabled = !native;
        EqAutoTuneButton.IsEnabled = TestButton.IsEnabled = !vm.IsLiteMode;
        TrimRow.Visibility = native || index == 0 ? Visibility.Collapsed : Visibility.Visible;
        ReconnectButton.Visibility = index == 0 ? Visibility.Collapsed : Visibility.Visible;
        BatteryRow.Visibility = index == 0 || vm.BluetoothBatteryPercent is null ? Visibility.Collapsed : Visibility.Visible;
        VolumeText.Text = $"{VolumeSlider.Value:0}%";
        DelayText.Text = $"{DelaySlider.Value:0} ms";
        TrimText.Text = $"{TrimSlider.Value:+0;-0;0} ms";
        UpdateDelayVisibility();
        UpdateStatus();
        UpdateMuteAndSolo();
        vm.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => vm.PropertyChanged -= OnViewModelChanged;
        _init = false;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.LaptopVolume) or nameof(MainViewModel.BluetoothVolume) or "")
        {
            _init = true;
            VolumeSlider.Value = _index == 0 ? _vm.LaptopVolume : _vm.BluetoothVolume;
            _init = false;
        }
        if (e.PropertyName is nameof(MainViewModel.LaptopStatus) or nameof(MainViewModel.BluetoothStatus)
            or nameof(MainViewModel.MeasuredLatencyText) or "")
            UpdateStatus();
        if (e.PropertyName is nameof(MainViewModel.LaptopMute) or nameof(MainViewModel.BluetoothMute)
            or nameof(MainViewModel.LaptopSolo) or nameof(MainViewModel.BluetoothSolo) or "")
            UpdateMuteAndSolo();
    }

    private void UpdateMuteAndSolo()
    {
        var muted = _index == 0 ? _vm.LaptopMute : _vm.BluetoothMute;
        var solo = _index == 0 ? _vm.LaptopSolo : _vm.BluetoothSolo;
        _init = true;
        MuteToggle.IsChecked = muted;
        _init = false;
        SoloButton.Content = solo ? "Solo on" : "Solo";
        SoloButton.FontWeight = solo ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void UpdateStatus()
    {
        if (_index == 0)
        {
            StatusBadge.Content = _vm.LaptopStatus;
            StatusBadge.Status = _vm.LaptopState == SpeakerState.Connected ? StatusKind.Success : StatusKind.Neutral;
        }
        else
        {
            StatusBadge.Content = _vm.BluetoothStatus;
            StatusBadge.Status = !_vm.BluetoothPresent ? StatusKind.Neutral
                : _vm.BluetoothState == SpeakerState.Connected ? StatusKind.Success : StatusKind.Warning;
            EndpointText.Text = _vm.BluetoothDisplay.Subtitle;
            BatteryValueText.Text = _vm.BluetoothBatteryPercent is int battery ? $"{battery}%" : "—";
        }
        MeasuredText.Text = _vm.MeasuredLatencyText;
    }

    private void UpdateDelayVisibility()
    {
        if (_index == 1 && _vm.IsLiteMode)
        {
            DelayPanel.Visibility = Visibility.Collapsed;
            SyncHint.Text = "Windows plays this output directly.";
            return;
        }
        var auto = AutoToggle.IsChecked == true;
        DelayPanel.Visibility = auto ? Visibility.Collapsed : Visibility.Visible;
        SyncHint.Text = auto ? "Auto" : "Manual";
    }

    private void Balance_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_init) _vm.Host.SetBalance(_index, e.NewValue);
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        VolumeText.Text = $"{e.NewValue:0}%";
        if (_init) return;
        if (_index == 0) _vm.LaptopVolume = e.NewValue;
        else _vm.BluetoothVolume = e.NewValue;
    }

    private void Mute_Changed(object sender, RoutedEventArgs e)
    {
        if (_init) return;
        if (_index == 0) _vm.LaptopMute = MuteToggle.IsChecked == true;
        else _vm.BluetoothMute = MuteToggle.IsChecked == true;
    }

    private void Auto_Changed(object sender, RoutedEventArgs e)
    {
        if (_init) return;
        if (_index == 0) _vm.LaptopAutoAlign = AutoToggle.IsChecked == true;
        else _vm.BluetoothAutoAlign = AutoToggle.IsChecked == true;
        DelaySlider.Value = _index == 0 ? _vm.LaptopDelay : _vm.BluetoothDelay;
        UpdateDelayVisibility();
    }

    private void Solo_Click(object sender, RoutedEventArgs e)
    {
        if (_index == 0) _vm.LaptopSolo = !_vm.LaptopSolo;
        else _vm.BluetoothSolo = !_vm.BluetoothSolo;
        UpdateMuteAndSolo();
    }

    private void Delay_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        DelayText.Text = $"{e.NewValue:0} ms";
        if (_init) return;
        if (_index == 0) _vm.LaptopDelay = e.NewValue;
        else _vm.BluetoothDelay = e.NewValue;
    }

    private void Trim_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        TrimText.Text = $"{e.NewValue:+0;-0;0} ms";
        if (_init || _index == 0) return;
        _vm.BluetoothTrim = e.NewValue;
    }

    private void EqToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (!_init) _vm.SetOutputEq(_index, enabled: EqToggle.IsChecked == true);
    }

    private void EqChanged(int band, double value, TextBlock label)
    {
        label.Text = $"{value:+0.0;-0.0;0.0}";
        if (!_init) _vm.SetOutputEq(_index, band: band, gainDb: value);
    }

    private void Eq0_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EqChanged(0, e.NewValue, EqText0);
    private void Eq1_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EqChanged(1, e.NewValue, EqText1);
    private void Eq2_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EqChanged(2, e.NewValue, EqText2);
    private void Eq3_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EqChanged(3, e.NewValue, EqText3);
    private void Eq4_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EqChanged(4, e.NewValue, EqText4);
    private void EqReset_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetOutputEq(_index, reset: true);
        _init = true;
        foreach (var slider in new[] { Eq0, Eq1, Eq2, Eq3, Eq4 }) slider.Value = 0;
        foreach (var label in new[] { EqText0, EqText1, EqText2, EqText3, EqText4 }) label.Text = "0.0";
        _init = false;
    }

    private async void EqAutoTune_Click(object sender, RoutedEventArgs e)
    {
        EqAutoTuneButton.IsEnabled = false;
        EqCalibrationStatus.Text = "Playing pink noise and measuring with the laptop mic…";
        try
        {
            var result = await _vm.AutoTuneOutputEqAsync(_index);
            _init = true;
            var sliders = new[] { Eq0, Eq1, Eq2, Eq3, Eq4 };
            var labels = new[] { EqText0, EqText1, EqText2, EqText3, EqText4 };
            for (var band = 0; band < 5; band++)
            {
                sliders[band].Value = result.GainsDb[band];
                labels[band].Text = $"{result.GainsDb[band]:+0.0;-0.0;0.0}";
            }
            EqToggle.IsChecked = true;
            EqCalibrationStatus.Text = $"Saved correction using {result.Microphone}. Check the result by ear.";
        }
        catch (Exception ex)
        {
            EqCalibrationStatus.Text = ex.Message;
        }
        finally
        {
            _init = false;
            EqAutoTuneButton.IsEnabled = true;
        }
    }

    private void Plays_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_init || Plays.SelectedItem is not string role) return;
        if (_index == 0) _vm.SetLaptopRole(role);
        else _vm.SetBluetoothRole(role);
    }

    private void DelayMinus_Click(object sender, RoutedEventArgs e)
    {
        if (_index == 0) _vm.AdjustLaptopDelay(-10);
        else _vm.AdjustBluetoothDelay(-10);
        DelaySlider.Value = _index == 0 ? _vm.LaptopDelay : _vm.BluetoothDelay;
    }

    private void DelayPlus_Click(object sender, RoutedEventArgs e)
    {
        if (_index == 0) _vm.AdjustLaptopDelay(10);
        else _vm.AdjustBluetoothDelay(10);
        DelaySlider.Value = _index == 0 ? _vm.LaptopDelay : _vm.BluetoothDelay;
    }

    private async void Test_Click(object sender, RoutedEventArgs e) => await _vm.PlayTestToneAsync(_index);

    private async void Reconnect_Click(object sender, RoutedEventArgs e)
    {
        ReconnectButton.IsEnabled = false;
        try { await _vm.ReconnectNowAsync(); }
        finally { ReconnectButton.IsEnabled = true; UpdateStatus(); }
    }

    private void More_Click(object sender, RoutedEventArgs e) =>
        MorePanel.Visibility = MorePanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
}
