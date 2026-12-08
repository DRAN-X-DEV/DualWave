using System.Windows;
using System.Windows.Controls;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

public partial class AvHelpView : UserControl, ISheetView
{
    private readonly MainViewModel _vm;
    public event Action? CloseRequested;

    public AvHelpView(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        UpdateLead();
    }

    private async void Measure_Click(object sender, RoutedEventArgs e)
    {
        MeasureButton.IsEnabled = false;
        TestStatus.Text = "Keep the room quiet while DualWave measures both speakers…";
        try
        {
            var measured = await _vm.MeasureAvLagAsync();
            LeadText.Text = $"Measured audio route delay: {Math.Round(measured, MidpointRounding.AwayFromZero):0} ms. Move audio earlier by about this amount in your player.";
            TestStatus.Text = "Measured from the audio route to the laptop microphone. A video player can add its own delay.";
        }
        catch (Exception ex) { TestStatus.Text = ex.Message; }
        finally { MeasureButton.IsEnabled = true; }
    }

    private void UpdateLead()
    {
        var lag = Math.Max(0, Math.Round(_vm.Host.EstimateAvLagMs(), MidpointRounding.AwayFromZero));
        var measured = _vm.Settings.MeasuredAvLagMs is > 0;
        LeadText.Text = measured
            ? $"Audio route delay measured at {lag:0} ms. Move audio earlier by about this amount in your video player."
            : $"Estimated audio delay is about {lag:0} ms. Run the test below to measure the current route.";
        TestStatus.Text = "";
    }

    private void Done_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
