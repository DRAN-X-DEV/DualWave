using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

public partial class SoundCheckView : UserControl
{
    private readonly MainViewModel _vm;
    private string? _primary;
    private string? _secondary;
    private bool _tonePlaying;

    public SoundCheckView(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Refresh();
        vm.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => vm.PropertyChanged -= OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var primary = _vm.Settings.Outputs.ElementAtOrDefault(0)?.EndpointId;
        var secondary = _vm.Settings.Outputs.ElementAtOrDefault(1)?.EndpointId;
        if (_primary != primary || _secondary != secondary)
        {
            _primary = primary;
            _secondary = secondary;
            PrimaryHeard.IsChecked = SecondaryHeard.IsChecked = false;
        }

        var canTest = !_vm.IsLiteMode && !_vm.IsPaused && _vm.Host.BothRunning && !_vm.IsCalibrating && !_tonePlaying;
        PrimaryTone.Visibility = SecondaryTone.Visibility = _vm.IsLiteMode ? Visibility.Collapsed : Visibility.Visible;
        PrimaryTone.IsEnabled = SecondaryTone.IsEnabled = canTest;
    }

    private void Heard_Changed(object sender, RoutedEventArgs e)
    {
        if (CheckResult is null) return;
        CheckResult.Text = PrimaryHeard?.IsChecked == true && SecondaryHeard?.IsChecked == true
            ? "You confirmed sound from both outputs."
            : "";
        UIElementAutomationPeer.FromElement(CheckResult)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async void PrimaryTone_Click(object sender, RoutedEventArgs e) => await PlayToneAsync(0);
    private async void SecondaryTone_Click(object sender, RoutedEventArgs e) => await PlayToneAsync(1);

    private async Task PlayToneAsync(int index)
    {
        if (_tonePlaying) return;
        _tonePlaying = true;
        Refresh();
        try { await _vm.PlayTestToneAsync(index); }
        finally
        {
            _tonePlaying = false;
            Refresh();
        }
    }
}
