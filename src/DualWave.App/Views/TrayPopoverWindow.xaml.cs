using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

/// <summary>Lightweight tray popover: master volume, four presets, and the two speaker rows.</summary>
public partial class TrayPopoverWindow : Window
{
    private readonly MainViewModel _vm;
    private bool _syncing;

    public TrayPopoverWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        SyncPresets();
        vm.PropertyChanged += OnViewModelChanged;
        Deactivated += (_, _) => { if (AutoHide) Hide(); };
        PreviewKeyDown += OnPreviewKeyDown;
        Closed += (_, _) => vm.PropertyChanged -= OnViewModelChanged;
    }

    public event Action? OpenRequested;

    /// <summary>Set false by screenshot automation so the offscreen window is not hidden.</summary>
    public bool AutoHide { get; set; } = true;

    public void ShowNearCursor()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        Show();
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        GetCursorPos(out var cursor);
        var x = cursor.X / dpi.DpiScaleX;
        var y = cursor.Y / dpi.DpiScaleY;
        var area = SystemParameters.WorkArea;
        Left = Math.Clamp(x - ActualWidth + 18, area.Left + 8, area.Right - ActualWidth - 8);
        Top = Math.Clamp(y - ActualHeight - 14, area.Top + 8, area.Bottom - ActualHeight - 8);
        Activate();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Preset) or "") SyncPresets();
    }

    private void SyncPresets()
    {
        _syncing = true;
        try
        {
            ChipStandard.IsChecked = _vm.IsStandard;
            ChipCinema.IsChecked = _vm.IsCinema;
            ChipNight.IsChecked = _vm.IsNight;
            ChipBass.IsChecked = _vm.IsBass;
        }
        finally { _syncing = false; }
    }

    private void Preset_Checked(object sender, RoutedEventArgs e)
    {
        if (_syncing || sender is not RadioButton { Tag: string preset }) return;
        _vm.SetPreset(preset);
    }

    private void Mute_Click(object sender, RoutedEventArgs e) => _vm.MasterMute = !_vm.MasterMute;

    private async void Pause_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        await _vm.TogglePauseAsync();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenRequested?.Invoke();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);
}
