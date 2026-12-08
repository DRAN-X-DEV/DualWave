using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DualWave.App.Services;
using DualWave.App.ViewModels;
using DualWave.Core.Abstractions;

namespace DualWave.App.Views;

public partial class SettingsView : UserControl, ISheetView
{
    private readonly MainViewModel _vm;
    private bool _init = true;
    private bool _confirmReset;

    public event Action? CloseRequested;

    public SettingsView(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        AppearanceSegments.ItemsSource = new[] { "Auto", "Dark", "Light" };
        AppearanceSegments.SelectedItem = vm.Settings.Appearance is "Dark" or "Light" ? vm.Settings.Appearance : "Auto";
        LatencySegments.ItemsSource = new[] { "Fastest", "Balanced", "Stable" };
        LatencySegments.SelectedItem = vm.Settings.LatencyProfile switch
        {
            "Low" => "Fastest",
            "Safe" => "Stable",
            _ => "Balanced"
        };
        UpdateLabels();
        vm.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => vm.PropertyChanged -= OnViewModelChanged;
        _init = false;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "" or nameof(MainViewModel.StatusHeadline) or nameof(MainViewModel.BluetoothName))
            UpdateLabels();
    }

    private void UpdateLabels()
    {
        LaptopNameText.Text = _vm.Host.LaptopDeviceName;
        BluetoothNameText.Text = _vm.Host.BluetoothDeviceName;
        BluetoothStatusText.Text = _vm.BluetoothStatus;
        CaptureText.Text = _vm.IsLiteMode ? "Windows playback loopback" : _vm.Host.CableEndpoint?.Name;
    }

    private void Appearance_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_init || AppearanceSegments.SelectedItem is not string appearance) return;
        _vm.Appearance = appearance;
    }

    private void Latency_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_init || LatencySegments.SelectedItem is not string display) return;
        _vm.LatencyProfile = display switch { "Fastest" => "Low", "Stable" => "Safe", _ => "Balanced" };
    }

    private void LaptopPicker_Click(object sender, RoutedEventArgs e)
    {
        BluetoothPicker.Visibility = Visibility.Collapsed;
        LaptopPicker.Visibility = LaptopPicker.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (LaptopPicker.Visibility == Visibility.Visible) BuildPicker(LaptopPicker, 0);
    }

    private void BluetoothPicker_Click(object sender, RoutedEventArgs e)
    {
        LaptopPicker.Visibility = Visibility.Collapsed;
        BluetoothPicker.Visibility = BluetoothPicker.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (BluetoothPicker.Visibility == Visibility.Visible) BuildPicker(BluetoothPicker, 1);
    }

    private void BuildPicker(StackPanel panel, int index)
    {
        panel.Children.Clear();
        var currentId = _vm.Settings.Outputs[index].EndpointId;
        var endpoints = _vm.Host.RenderEndpoints
            .Where(x => x.IsActive && x.Kind != EndpointKind.VirtualCable && !string.IsNullOrWhiteSpace(x.Id))
            .OrderBy(x => x.Name)
            .ToArray();
        if (endpoints.Length == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "No matching outputs are connected. Turn the speaker on, then tap Re-check.",
                Style = (Style)FindResource("Caption"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 4, 2, 4)
            });
            return;
        }
        foreach (var endpoint in endpoints)
        {
            var label = endpoint.Id == currentId ? $"✓  {endpoint.Name}" : endpoint.Name;
            var button = new Button
            {
                Style = (Style)FindResource("ListRowButton"),
                Content = label,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Tag = endpoint.Id
            };
            button.Click += (_, _) =>
            {
                _vm.ApplyEndpoint(index, endpoint.Id);
                panel.Visibility = Visibility.Collapsed;
                UpdateLabels();
            };
            panel.Children.Add(button);
        }
    }

    private void RecheckDevices_Click(object sender, RoutedEventArgs e)
    {
        _vm.Host.RefreshDevices();
        UpdateLabels();
        if (LaptopPicker.Visibility == Visibility.Visible) BuildPicker(LaptopPicker, 0);
        if (BluetoothPicker.Visibility == Visibility.Visible) BuildPicker(BluetoothPicker, 1);
    }

    private void RerunSetup_Click(object sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke();
        _vm.RequestSetup();
    }

    private void Advanced_Click(object sender, RoutedEventArgs e) =>
        AdvancedPanel.Visibility = AdvancedPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void OpenLogs_Click(object sender, RoutedEventArgs e) => _vm.OpenLogs();

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(_vm.Host.CopyDiagnosticsText());
        }
        catch { /* Clipboard may be unavailable; ignore. */ }
    }

    private void WhyIsItSilent_Click(object sender, RoutedEventArgs e)
    {
        var report = _vm.Host.RunSilenceChecks();
        DiagnosticsTextBlock.Text = report;
        AdvancedPanel.Visibility = Visibility.Visible;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (!_confirmReset)
        {
            _confirmReset = true;
            ResetButton.Content = "Tap again to reset";
            return;
        }
        _vm.ResetAll();
        _confirmReset = false;
        ResetButton.Content = "Reset defaults";
    }

    private void Done_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
