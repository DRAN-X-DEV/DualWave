using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DualWave.App.Services;
using DualWave.App.ViewModels;
using DualWave.Core.Abstractions;

namespace DualWave.App.Views;

public partial class SetupWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly Ellipse[] _dots;
    private readonly string[] _titles =
    [
        "Connect the virtual cable",
        "Pick your second output",
        "A quick Windows check",
        "Hear each speaker",
        "Fix sync"
    ];
    private readonly string[] _liteTitles =
    [
        "Connect your second output",
        "Sync options"
    ];
    private int _step;
    private bool _busy;

    /// <summary>True when the wizard uses the short Lite flow: connect a speaker, then fix sync.</summary>
    private readonly bool _directPlayback;
    private bool IsLiteFlow => _directPlayback;

    private int StepCount => IsLiteFlow ? _liteTitles.Length : _titles.Length;

    public SetupWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        _directPlayback = vm.IsLiteMode;
        DataContext = vm;
        _dots = new Ellipse[5];
        for (var i = 0; i < 5; i++)
        {
            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Margin = new Thickness(3, 0, 3, 0),
                Fill = (Brush)FindResource("TrackBrush")
            };
            _dots[i] = dot;
            ProgressDots.Children.Add(dot);
        }
        SourceInitialized += (_, _) => WindowEffects.Apply(this);
        Loaded += (_, _) => { if (!IsLiteFlow) RefreshCable(); };
        ShowStep();
    }

    /// <summary>Jumps to a step; used by the screenshot runner to capture every page.</summary>
    public void GoToStep(int step)
    {
        _step = Math.Clamp(step, 0, StepCount - 1);
        if (IsLoaded) ShowStep();
    }

    private void ShowStep()
    {
        StepLabel.Text = $"Step {_step + 1} of {StepCount}";
        StepTitle.Text = IsLiteFlow ? _liteTitles[_step] : _titles[_step];
        var steps = IsLiteFlow
            ? new FrameworkElement[] { LiteStep0, LiteStep1 }
            : new FrameworkElement[] { Step0, Step1, Step2, Step3, Step4 };
        for (var i = 0; i < steps.Length; i++)
            steps[i].Visibility = i == _step ? Visibility.Visible : Visibility.Collapsed;

        for (var i = 0; i < _dots.Length; i++)
        {
            var visible = i < StepCount;
            _dots[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible) continue;
            _dots[i].Fill = (Brush)FindResource(i < _step ? "SilverBarBrush" : i == _step ? "SilverBrush" : "TrackBrush");
            _dots[i].Width = i == _step ? 16 : 7;
        }

        BackButton.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
        SkipButton.Visibility = IsLiteFlow
            ? (_step == 1 ? Visibility.Visible : Visibility.Collapsed)
            : (_step is 1 or 4 ? Visibility.Visible : Visibility.Collapsed);
        SkipButton.Content = IsLiteFlow || _step == 4 ? "Do this later" : "Skip this output";
        NextButton.Content = _step == StepCount - 1 ? "Finish" : "Next";

        if (IsLiteFlow)
        {
            if (_step == 0) BuildLiteBluetoothCandidates();
            return;
        }

        if (_step == 1) BuildBluetoothCandidates();
        if (_step == 2) NextButton.IsEnabled = true;
        if (_step == 3) UpdateTestLabels();
        if (_step == 4) SetupCalibrationResult.Text = _vm.CalibrationResult;
    }

    private void RefreshCable()
    {
        _vm.Host.RefreshDevices();
        var cable = _vm.Host.CableEndpoint;
        if (cable is { } found)
        {
            CableDot.Background = (Brush)FindResource("SuccessBrush");
            CableStatus.Text = "Virtual cable found";
            CableHelp.Text = found.Name;
            GetCableButton.Visibility = Visibility.Collapsed;
            RecheckCableButton.Content = "Check again";
            CableFootnote.Text = "Cable detected. Tap Next to continue.";
            NextButton.IsEnabled = true;
        }
        else
        {
            CableDot.Background = (Brush)FindResource("WarningBrush");
            CableStatus.Text = "Virtual cable not found";
            CableHelp.Text = "Install VB-CABLE (free), restart Windows if the installer asks, then tap I've installed it. DualWave cannot hear Windows audio without it.";
            GetCableButton.Visibility = Visibility.Visible;
            RecheckCableButton.Content = "I've installed it";
            CableFootnote.Text = "Already have it? Tap I've installed it and DualWave will find the cable automatically.";
            NextButton.IsEnabled = false;
        }
    }

    private void BuildBluetoothCandidates() => BuildCandidates(BtCandidates, BtStatus, "Connect a playback output in Windows Sound settings, then check again.");

    private void BuildLiteBluetoothCandidates() => BuildCandidates(LiteBtCandidates, LiteBtStatus, "Connect a playback output in Windows Sound settings, then check again.");

    private void BuildCandidates(Panel container, TextBlock status, string emptyMessage)
    {
        container.Children.Clear();
        var current = _vm.Settings.Outputs[1].EndpointId;
        var endpoints = _vm.Host.RenderEndpoints
            .Where(x => DeviceSelection.IsSelectable(x))
            .OrderBy(x => x.Name)
            .ToArray();
        if (endpoints.Length == 0)
        {
            status.Text = emptyMessage;
            return;
        }
        status.Text = "Choose the speaker you want to fill the room.";
        foreach (var endpoint in endpoints)
        {
            var display = _vm.GetEndpointDisplay(endpoint);
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new StackPanel();
            label.Children.Add(new TextBlock
            {
                Text = display.DisplayName,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                Foreground = (Brush)FindResource("TextBrush")
            });
            label.Children.Add(new TextBlock
            {
                Text = endpoint.Id == current ? "Currently selected" : display.Subtitle,
                FontSize = 11,
                Foreground = (Brush)FindResource("SecondaryTextBrush"),
                Margin = new Thickness(0, 2, 0, 0)
            });
            row.Children.Add(label);
            var use = new Button
            {
                Content = endpoint.Id == current ? "Use" : "Test & use",
                Style = (Style)FindResource("PillButton"),
                MinHeight = 28,
                Padding = new Thickness(12, 4, 12, 4),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(use, 1);
            use.Click += async (_, _) => await UseBluetoothAsync(endpoint, use);
            row.Children.Add(use);
            container.Children.Add(row);
        }
    }

    private async Task UseBluetoothAsync(AudioEndpoint endpoint, Button button)
    {
        if (_busy) return;
        _busy = true;
        button.IsEnabled = false;
        var status = IsLiteFlow ? LiteBtStatus : BtStatus;
        status.Text = $"Checking {endpoint.Name}…";
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var (ok, message) = await _vm.SmokeTestAsync(endpoint, cts.Token);
            if (ok)
            {
                _vm.ApplyEndpoint(1, endpoint.Id);
                status.Text = $"{endpoint.Name} is ready. {message}";
                ShowStep();
            }
            else
            {
                status.Text = $"{endpoint.Name} did not respond. {message}";
            }
        }
        catch (OperationCanceledException)
        {
            status.Text = $"{endpoint.Name} took too long to open. Try again, or pick another output.";
        }
        finally
        {
            _busy = false;
            button.IsEnabled = true;
        }
    }

    private void UpdateTestLabels()
    {
        BluetoothTestName.Text = _vm.BluetoothName;
        if (_vm.Host.BluetoothRunning)
        {
            BluetoothTestStatus.Text = "Ready to test";
            BluetoothTestButton.IsEnabled = true;
        }
        else
        {
            BluetoothTestStatus.Text = "Not running yet — check the speaker, then retry.";
            BluetoothTestButton.IsEnabled = _vm.BluetoothPresent;
        }
    }

    private async void TestLaptop_Click(object sender, RoutedEventArgs e)
    {
        LaptopTestButton.IsEnabled = false;
        LaptopTestStatus.Text = "Playing…";
        try
        {
            await _vm.PlayTestToneAsync(0);
            LaptopTestStatus.Text = "Played. If you heard it, this speaker works.";
        }
        catch (Exception ex) { LaptopTestStatus.Text = ex.Message; }
        finally { LaptopTestButton.IsEnabled = true; }
    }

    private async void TestBluetooth_Click(object sender, RoutedEventArgs e)
    {
        BluetoothTestButton.IsEnabled = false;
        BluetoothTestStatus.Text = "Playing…";
        try
        {
            await _vm.PlayTestToneAsync(1);
            BluetoothTestStatus.Text = "Played. If you heard it, this speaker works.";
        }
        catch (Exception ex) { BluetoothTestStatus.Text = ex.Message; }
        finally { BluetoothTestButton.IsEnabled = _vm.BluetoothPresent; }
    }

    private async void FixSync_Click(object sender, RoutedEventArgs e)
    {
        FixSyncButton.IsEnabled = false;
        SetupCalibrationResult.Text = "";
        try
        {
            await _vm.FixSyncAsync();
            SetupCalibrationResult.Text = _vm.CalibrationResult;
        }
        finally
        {
            FixSyncButton.IsEnabled = true;
        }
    }

    private void GetCable_Click(object sender, RoutedEventArgs e) => OpenUrl("https://vb-audio.com/Cable/");
    private void RecheckCable_Click(object sender, RoutedEventArgs e) => RefreshCable();
    private void RecheckBluetooth_Click(object sender, RoutedEventArgs e) { _vm.Host.RefreshDevices(); ShowStep(); }
    private void OpenBluetooth_Click(object sender, RoutedEventArgs e) => OpenUrl("ms-settings:bluetooth");
    private void OpenSound_Click(object sender, RoutedEventArgs e) => OpenUrl("ms-settings:sound");
    private void OpenPrinters_Click(object sender, RoutedEventArgs e) => OpenUrl("control printers");
    private void LaptopOnly_Click(object sender, RoutedEventArgs e)
    {
        if (IsLiteFlow) { Finish(); return; }
        _step = 2;
        ShowStep();
    }

    private void Later_Click(object sender, RoutedEventArgs e) => Finish();

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (IsLiteFlow)
        {
            if (_step == StepCount - 1) { Finish(); return; }
            _step = Math.Min(StepCount - 1, _step + 1);
            ShowStep();
            return;
        }
        if (_step == 0 && _vm.Host.CableEndpoint is null)
        {
            RefreshCable();
            return;
        }
        if (_step == 4) { Finish(); return; }
        _step = Math.Min(4, _step + 1);
        ShowStep();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _step = Math.Max(0, _step - 1);
        ShowStep();
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        if (IsLiteFlow) { Finish(); return; }
        if (_step == 1) { _step = 2; ShowStep(); }
        else Finish();
    }

    private void Finish()
    {
        DialogResult = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
