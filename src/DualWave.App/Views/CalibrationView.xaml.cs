using System.Windows;
using System.Windows.Controls;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

public partial class CalibrationView : UserControl, ISheetView
{
    private readonly MainViewModel _vm;
    public event Action? CloseRequested;

    public CalibrationView(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private async void TryAgain_Click(object sender, RoutedEventArgs e) => await _vm.FixSyncAsync();

    private void Done_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
