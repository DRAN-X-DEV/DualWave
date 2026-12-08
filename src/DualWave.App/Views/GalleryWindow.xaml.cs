using System.Windows;
using DualWave.App.Themes;

namespace DualWave.App.Views;

public partial class GalleryWindow : Window
{
    public GalleryWindow()
    {
        InitializeComponent();
        Segments.ItemsSource = new[] { "Standard", "Cinema", "Night" };
        Segments.SelectedIndex = 1;
        Latency.ItemsSource = new[] { "Fastest", "Balanced", "Stable" };
        Latency.SelectedIndex = 1;
        UpdateThemeLabel();
        ThemeManager.ThemeChanged += OnThemeChanged;
        SourceInitialized += (_, _) => WindowEffects.Apply(this);
        Closed += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        UpdateThemeLabel();
        WindowEffects.Apply(this);
    }

    private void UpdateThemeLabel() => ThemeLabel.Text = $"· {ThemeManager.Current} · 100 / 150 / 200%";

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
