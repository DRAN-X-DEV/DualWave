using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DualWave.App.Services;
using DualWave.App.Themes;
using DualWave.App.ViewModels;

namespace DualWave.App.Views;

/// <summary>
/// Renders the gallery and every real screen at 100/150/200% pixel density in both themes.
/// Layout stays in DIPs (the same as Windows per-monitor DPI) while the bitmap captures more pixels.
/// </summary>
public static class ScreenshotRunner
{
    public static async Task RunAsync(IAudioHost host, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        AppLog.Write($"Screenshots: {outputDirectory}");

        foreach (var theme in new[] { "Dark", "Light" })
        {
            ThemeManager.Apply(theme);
            var gallery = Offscreen(new GalleryWindow { Width = 780, Height = 1270 });
            gallery.Show();
            await SettleAsync(450);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(gallery, Path.Combine(outputDirectory, $"gallery-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            gallery.Close();
            await SettleAsync(120);
        }

        var vm = new MainViewModel(host);
        var main = Offscreen(new MainWindow(vm) { Width = 760, Height = 600 });
        main.SuppressToasts = true;
        main.Show();
        await main.ReadyAsync();
        await SettleAsync(500);

        foreach (var theme in new[] { "Dark", "Light" })
        {
            ThemeManager.Apply(theme);
            await SettleAsync(220);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(main, Path.Combine(outputDirectory, $"home-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);

            main.ShowSpeakerSheet(1);
            await SettleAsync(500);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(main, Path.Combine(outputDirectory, $"speaker-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            main.CloseOpenSheet();
            await SettleAsync(280);

            main.ShowSettingsSheet();
            await SettleAsync(500);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(main, Path.Combine(outputDirectory, $"settings-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            main.CloseOpenSheet();
            await SettleAsync(280);

            main.ShowCalibrationSheet();
            await vm.FixSyncAsync();
            await SettleAsync(300);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(main, Path.Combine(outputDirectory, $"calibration-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            main.CloseOpenSheet();
            await SettleAsync(280);

            main.ShowAvSheet();
            await SettleAsync(500);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(main, Path.Combine(outputDirectory, $"avhelp-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            main.CloseOpenSheet();
            await SettleAsync(280);

            var popover = Offscreen(new TrayPopoverWindow(vm) { AutoHide = false });
            popover.Show();
            await SettleAsync(450);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(popover, Path.Combine(outputDirectory, $"tray-{theme.ToLowerInvariant()}-{Percent(scale)}.png"), scale);
            popover.Close();
            await SettleAsync(150);
        }

        foreach (var theme in new[] { "Dark", "Light" })
        {
            ThemeManager.Apply(theme);
            var setup = Offscreen(new SetupWindow(vm) { Width = 760, Height = 600 });
            setup.Show();
            await SettleAsync(500);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(setup, Path.Combine(outputDirectory, $"setup-{theme.ToLowerInvariant()}-step1-{Percent(scale)}.png"), scale);
            setup.GoToStep(3);
            await SettleAsync(260);
            foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                Capture(setup, Path.Combine(outputDirectory, $"setup-{theme.ToLowerInvariant()}-step4-{Percent(scale)}.png"), scale);
            setup.Close();
            await SettleAsync(120);
        }

        main.Close();
        vm.Dispose();
        host.Dispose();
        AppLog.Write("Screenshots complete.");
    }

    private static T Offscreen<T>(T window) where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -32000;
        window.Top = 0;
        window.ShowInTaskbar = false;
        return window;
    }

    private static string Percent(double scale) => $"{(int)Math.Round(scale * 100)}";

    private static async Task SettleAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static void LogScrollExtent(Window window, string label)
    {
        static ScrollViewer? Find(DependencyObject node)
        {
            if (node is ScrollViewer viewer) return viewer;
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var found = Find(VisualTreeHelper.GetChild(node, i));
                if (found is not null) return found;
            }
            return null;
        }
        var scroll = Find(window);
        AppLog.Write($"{label}: window {window.ActualWidth}x{window.ActualHeight}, extent {scroll?.ExtentHeight:0.#}, viewport {scroll?.ViewportHeight:0.#}");
    }

    private static void Capture(Window window, string path, double scale)
    {
        window.UpdateLayout();
        var width = Math.Max(1, (int)Math.Round(window.ActualWidth * scale));
        var height = Math.Max(1, (int)Math.Round(window.ActualHeight * scale));
        var bitmap = new RenderTargetBitmap(width, height, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        AppLog.Write($"Captured {Path.GetFileName(path)} ({width}x{height})");
    }
}
