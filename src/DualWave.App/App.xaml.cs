using System.IO;
using System.Windows;
using System.Windows.Threading;
using DualWave.App.Services;
using DualWave.App.Themes;
using DualWave.App.ViewModels;
using DualWave.App.Views;
using DualWave.Core.Abstractions;
using DualWave.Core.Settings;
using DualWave.Windows;
using DualWave.Windows.Lifecycle;
using DualWave.Windows.Wasapi;
using Microsoft.Win32;

namespace DualWave.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private DefaultDeviceRecovery? _recovery;
    private TrayController? _tray;
    private IAudioHost? _host;
    private MainViewModel? _vm;
    private MainWindow? _main;
    private bool _screenshots;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        SystemEvents.SessionEnding += OnSessionEnding;
        TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
        {
            AppLog.Write("Unobserved task exception", eventArgs.Exception);
            eventArgs.SetObserved();
        };

        AppLog.Write($"Starting DualWave {ProductInfo.Version}");

        if (args.Contains("--version"))
        {
            ShowVersion();
            Shutdown();
            return;
        }

        if (args.Contains("--restore-defaults"))
        {
            Shutdown(RestoreDefaultsCli());
            return;
        }

        // --force-lite runs DualWave in Lite mode even when a virtual cable is installed.
        // It is applied before the host is created so the very first build already uses Lite.
        var forceLite = args.Contains("--force-lite");
        if (forceLite) ApplyForceLiteSetting();

        if (args.Contains("--diagnostics"))
        {
            Shutdown(WriteDiagnosticsCli());
            return;
        }

        if (args.Contains("--selftest"))
        {
            Shutdown(RunSelfTestCli());
            return;
        }

        _screenshots = args.Contains("--screenshots");
        var fake = args.Contains("--fake-audio") || args.Contains("--ui-gallery") || _screenshots;
        var theme = ReadArgument(args, "--theme") ?? ReadAppearance(fake);
        ThemeManager.Apply(theme);
        AppLog.Write($"Theme applied: {theme}");

        if (args.Contains("--ui-gallery"))
        {
            var gallery = new GalleryWindow();
            gallery.Closed += (_, _) => Shutdown();
            gallery.Show();
            return;
        }

        if (args.Contains("--tray-test"))
        {
            RunTrayTest();
            return;
        }

        if (_screenshots)
        {
            var directory = ReadArgument(args, "--screenshots")
                            ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
            var screenshotHost = new FakeAudioHost();
            _ = RunScreenshotsAsync(screenshotHost, directory);
            return;
        }

        if (!fake)
        {
            ProcessHardening.Apply();
            _singleInstance = new SingleInstance();
            if (!_singleInstance.IsFirst)
            {
                _singleInstance.SignalFirstInstance();
                _singleInstance.Dispose();
                _singleInstance = null;
                AppLog.Write("Another instance is running; activated it and exiting.");
                Shutdown();
                return;
            }

            _singleInstance.ActivationRequested += () =>
                Dispatcher.BeginInvoke(new Action(ActivateFromSecondInstance));
            AppLog.Write("Single instance acquired.");

            var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
            _recovery = new DefaultDeviceRecovery(new DefaultDeviceService(), root);
            if (_recovery.RecoverIfNeeded(out var recoveryError))
            {
                AppLog.Write(string.IsNullOrWhiteSpace(recoveryError)
                    ? "Recovered default audio devices from a previous run."
                    : $"Default-device recovery needs attention: {recoveryError}");
            }
        }

        _host = fake ? new FakeAudioHost() : new RealAudioHost();
        AppLog.Write("Audio host created.");
        _vm = new MainViewModel(_host);
        _main = new MainWindow(_vm);
        AppLog.Write("Main window created.");
        MainWindow = _main;
        _main.Closed += (_, _) =>
        {
            AppLog.Write("Main window closed.");
            if (!_exiting) Shutdown();
        };
        if (!fake) _tray = new TrayController(_main, _vm, RequestExit);

        var startHidden = !fake && _vm.Settings.WizardCompleted &&
                          (args.Contains("--tray") || args.Contains("--minimized") || _vm.Settings.StartMinimized);
        if (startHidden)
        {
            _main.Show();
            _main.HideToTray();
            AppLog.Write("Main window hidden at startup.");
        }
        else
        {
            _main.Show();
            AppLog.Write("Main window shown.");
        }

        if (args.Contains("--setup"))
        {
            _main.ShowFromTray();
            _main.Dispatcher.BeginInvoke(new Action(() => _main?.OpenSetupNow()), DispatcherPriority.ApplicationIdle);
        }
    }

    private void RunTrayTest()
    {
        var host = new FakeAudioHost();
        var vm = new MainViewModel(host);
        var window = new MainWindow(vm);
        _host = host;
        _vm = vm;
        _main = window;
        try
        {
            _tray = new TrayController(window, vm, RequestExit);
            _tray.ShowPopoverForTest();
        }
        catch (Exception ex)
        {
            AppLog.Write("Tray test failed while constructing the tray", ex);
            WriteTrayResult(false, ex.Message);
            Shutdown(1);
            return;
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var ok = _tray?.IconAdded == true;
            var message = ok
                ? "PASS: the shell accepted the tray icon and the popover opened."
                : "FAIL: Shell_NotifyIcon rejected the tray icon.";
            WriteTrayResult(ok, message);
            try { _tray?.Dispose(); } catch { }
            _tray = null;
            Shutdown(ok ? 0 : 1);
        };
        timer.Start();
    }

    private static void WriteTrayResult(bool ok, string message)
    {
        try
        {
            var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "tray-test.txt"),
                $"{DateTimeOffset.Now:O} {(ok ? "PASS" : "FAIL")} {message}{Environment.NewLine}");
        }
        catch { }
        AppLog.Write("Tray test: " + message);
    }

    private async Task RunScreenshotsAsync(IAudioHost host, string directory)
    {
        try
        {
            await ScreenshotRunner.RunAsync(host, directory);
        }
        catch (Exception ex)
        {
            AppLog.Write("Screenshot run failed", ex);
            MessageBox.Show(ex.Message, "DualWave screenshots", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Shutdown(); }
    }

    private void ActivateFromSecondInstance()
    {
        AppLog.Write("Activation requested by a second instance.");
        _main?.ShowFromTray();
    }

    private void RequestExit()
    {
        if (_exiting) return;
        _exiting = true;
        AppLog.Write("Exit requested from the tray.");
        try { _tray?.Dispose(); _tray = null; } catch { }
        try
        {
            _main?.AllowClose();
            _main?.Close();
        }
        catch { }
        Shutdown();
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        AppLog.Write($"Windows session ending ({e.Reason}).");
        _exiting = true;
        RestoreDefaultsBestEffort("session ending");
        Shutdown();
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        AppLog.Write("AppDomain unhandled exception", e.ExceptionObject as Exception ?? new Exception("Unknown"));
        RestoreDefaultsBestEffort("AppDomain unhandled exception");
    }

    private void OnProcessExit(object? sender, EventArgs e) => RestoreDefaultsBestEffort("process exit");

    private void RestoreDefaultsBestEffort(string reason)
    {
        try
        {
            _host?.Dispose();
            AppLog.Write($"Default devices restored during {reason}.");
        }
        catch (Exception ex)
        {
            AppLog.Write($"Default-device restore during {reason} failed", ex);
        }
    }

    private static string? ReadArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                return args[i + 1];
        return null;
    }

    /// <summary>Persists the Lite-mode choice so the flag survives a restart, without touching audio devices.</summary>
    private static void ApplyForceLiteSetting()
    {
        try
        {
            var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "settings.json");
            var store = new SettingsStore(path);
            var settings = store.Load();
            if (!settings.ForceLiteMode)
            {
                settings.ForceLiteMode = true;
                store.Save(settings);
            }
            AppLog.Write("Lite mode forced from the command line.");
        }
        catch (Exception ex)
        {
            AppLog.Write("Could not apply --force-lite", ex);
        }
    }

    private static string ReadAppearance(bool fake)
    {
        if (fake) return "Dark";
        try
        {
            var path = Path.Combine(DualWave.Core.Settings.ProductPaths.DataDirectory, "settings.json");
            if (File.Exists(path)) return new SettingsStore(path).Load().Appearance;
        }
        catch { }
        return "Auto";
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Write("Dispatcher unhandled exception", e.Exception);
        RestoreDefaultsBestEffort("dispatcher unhandled exception");
        MessageBox.Show("DualWave hit an unexpected problem and stopped. Your normal audio device was restored.\n\n" +
                        e.Exception.Message, "DualWave", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
        Shutdown(1);
    }

    private static void ShowVersion()
    {
        var version = ProductInfo.Version;
        ConsoleBridge.Attach();
        if (ConsoleBridge.IsAttached) Console.WriteLine($"DualWave {version}");
        else MessageBox.Show($"DualWave {version}", "DualWave", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static int RestoreDefaultsCli()
    {
        ConsoleBridge.Attach();
        try
        {
            if (IsAnotherInstanceRunning())
            {
                const string busy = "DualWave is still running. Exit it from the tray, then run --restore-defaults again.";
                if (ConsoleBridge.IsAttached) Console.WriteLine(busy);
                AppLog.Write(busy);
                return 1;
            }

            var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
            var recovery = new DefaultDeviceRecovery(new DefaultDeviceService(), root);
            var ok = recovery.RestoreOnly(out var error);
            var message = ok ? "Default audio devices restored." : $"Could not restore default audio devices: {error}";
            if (ConsoleBridge.IsAttached) Console.WriteLine(message);
            AppLog.Write(message);
            return ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            AppLog.Write("Restore-defaults failed", ex);
            if (ConsoleBridge.IsAttached) Console.WriteLine($"FAIL: {ex.Message}");
            return 1;
        }
    }

    private static bool IsAnotherInstanceRunning()
    {
        try
        {
            using var mutex = new Mutex(initiallyOwned: false, SingleInstance.DefaultMutexName);
            try
            {
                if (!mutex.WaitOne(0)) return true;
                mutex.ReleaseMutex();
                return false;
            }
            catch (AbandonedMutexException)
            {
                mutex.ReleaseMutex();
                return false;
            }
        }
        catch
        {
            return false;
        }
    }

    private static int WriteDiagnosticsCli()
    {
        ConsoleBridge.Attach();
        try
        {
            var text = DiagnosticsReport.Build();
            var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "diagnostics.txt"), text);
            if (ConsoleBridge.IsAttached) Console.Write(text);
            AppLog.Write("Diagnostics written to diagnostics.txt.");
            return 0;
        }
        catch (Exception ex)
        {
            AppLog.Write("Diagnostics failed", ex);
            if (ConsoleBridge.IsAttached) Console.WriteLine($"FAIL: {ex.Message}");
            return 1;
        }
    }

    private static int RunSelfTestCli()
    {
        ConsoleBridge.Attach();
        try
        {
            var catalog = new EndpointCatalog();
            var cable = catalog.GetRenderEndpoints()
                .FirstOrDefault(x => x.Kind == EndpointKind.VirtualCable && x.IsActive);
            if (string.IsNullOrWhiteSpace(cable.Id))
            {
                if (ConsoleBridge.IsAttached) Console.WriteLine("FAIL: no active virtual cable found.");
                return 1;
            }

            var result = AudioVolumeSelfTest.Run(cable);
            var verdict = result.RmsAt100 > 1e-6
                ? (result.Follows ? "PASS: loopback follows endpoint volume" : "PASS: engine must apply endpoint volume as gain")
                : "WARN: loopback tone was not detected";
            if (ConsoleBridge.IsAttached)
                Console.WriteLine($"{verdict}; ratio={result.Ratio:F3}; rms100={result.RmsAt100:F6}; rms50={result.RmsAt50:F6}");
            AppLog.Write($"Selftest: {verdict}; ratio={result.Ratio:F3}");
            return result.RmsAt100 > 1e-6 ? 0 : 2;
        }
        catch (Exception ex)
        {
            AppLog.Write("Selftest failed", ex);
            if (ConsoleBridge.IsAttached) Console.WriteLine($"FAIL: {ex.Message}");
            return 1;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { SystemEvents.SessionEnding -= OnSessionEnding; } catch { }
        try { AppDomain.CurrentDomain.ProcessExit -= OnProcessExit; } catch { }
        try { _tray?.Dispose(); } catch { }
        try { _vm?.Dispose(); } catch { }
        try { _host?.Dispose(); } catch { }
        try { _singleInstance?.Dispose(); } catch { }
        AppLog.Write($"Exit {e.ApplicationExitCode}.");
        base.OnExit(e);
    }
}
