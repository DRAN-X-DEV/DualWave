using DualWave.Core.Abstractions;
using DualWave.Windows.Lifecycle;
using FluentAssertions;
using Microsoft.Win32;

namespace DualWave.Windows.Tests;

public class LifecycleTests
{
    private sealed class FakeDefaults : IDefaultDeviceService
    {
        public (string? Console, string? Multimedia) Current { get; set; } = ("laptop-console", "laptop-multimedia");
        public (string? Console, string? Multimedia)? Restored { get; private set; }
        public bool FailRestore { get; set; }
        public bool FailSet { get; set; }

        public (string? Console, string? Multimedia) GetDefaults() => Current;

        public bool SetDefault(string endpointId, out string? error)
        {
            error = FailSet ? "set failed" : null;
            if (!FailSet) Current = (endpointId, endpointId);
            return !FailSet;
        }

        public bool Restore((string? Console, string? Multimedia) defaults, out string? error)
        {
            error = FailRestore ? "restore failed" : null;
            if (FailRestore) return false;
            Restored = defaults;
            Current = defaults;
            return true;
        }
    }

    private static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "DualWaveTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    [Fact]
    public void Snapshot_locks_and_recovery_restores_the_previous_defaults()
    {
        var directory = TempDirectory();
        var defaults = new FakeDefaults();
        var recovery = new DefaultDeviceRecovery(defaults, directory);

        recovery.SnapshotAndLock("cable", out var error).Should().BeTrue(error);
        recovery.HasPendingRecovery.Should().BeTrue();
        var snapshot = recovery.ReadSnapshot();
        snapshot.Should().NotBeNull();
        snapshot!.Console.Should().Be("laptop-console");
        snapshot.Multimedia.Should().Be("laptop-multimedia");

        defaults.Current = ("cable", "cable");
        recovery.RecoverIfNeeded(out error).Should().BeTrue();
        error.Should().BeNull();
        defaults.Restored.Should().Be(("laptop-console", "laptop-multimedia"));
        recovery.HasPendingRecovery.Should().BeFalse();
        File.Exists(recovery.SnapshotPath).Should().BeFalse();
    }

    [Fact]
    public void Snapshot_does_not_capture_the_cable_as_the_device_to_restore()
    {
        var directory = TempDirectory();
        var defaults = new FakeDefaults { Current = ("cable", "laptop-multimedia") };
        var recovery = new DefaultDeviceRecovery(defaults, directory);

        recovery.SnapshotAndLock("cable", out _).Should().BeTrue();
        var snapshot = recovery.ReadSnapshot();
        snapshot!.Console.Should().BeNull();
        snapshot.Multimedia.Should().Be("laptop-multimedia");
    }

    [Fact]
    public void Failed_restore_keeps_the_lock_for_the_next_launch()
    {
        var directory = TempDirectory();
        var defaults = new FakeDefaults { FailRestore = true };
        var recovery = new DefaultDeviceRecovery(defaults, directory);
        recovery.SnapshotAndLock("cable", out _).Should().BeTrue();

        recovery.RecoverIfNeeded(out var error).Should().BeTrue();
        error.Should().NotBeNull();
        recovery.HasPendingRecovery.Should().BeTrue();
        recovery.ReadSnapshot().Should().NotBeNull();
    }

    [Fact]
    public void Lock_without_a_snapshot_is_removed_instead_of_blocking_startup()
    {
        var directory = TempDirectory();
        var recovery = new DefaultDeviceRecovery(new FakeDefaults(), directory);
        File.WriteAllText(recovery.LockPath, "stale");

        recovery.RecoverIfNeeded(out var error).Should().BeTrue();
        error.Should().BeNull();
        recovery.HasPendingRecovery.Should().BeFalse();
    }

    [Fact]
    public void Restore_only_restores_even_when_no_lock_exists()
    {
        var directory = TempDirectory();
        var defaults = new FakeDefaults();
        var recovery = new DefaultDeviceRecovery(defaults, directory);
        recovery.SnapshotAndLock("cable", out _).Should().BeTrue();
        File.Delete(recovery.LockPath);

        recovery.RestoreOnly(out var error).Should().BeTrue(error);
        defaults.Restored.Should().Be(("laptop-console", "laptop-multimedia"));
        recovery.HasPendingRecovery.Should().BeFalse();
    }

    [Fact]
    public void Autostart_writes_quoted_exe_with_tray_argument_and_removes_it()
    {
        var keyPath = $@"Software\DualWaveTests\{Guid.NewGuid():N}";
        try
        {
            var autostart = new AutostartRegistration(keyPath);
            autostart.Apply(true, @"C:\Program Files\DualWave\DualWave.exe");

            autostart.Read().Should().Be("\"C:\\Program Files\\DualWave\\DualWave.exe\" --tray");
            autostart.IsEnabledFor(@"C:\Program Files\DualWave\DualWave.exe").Should().BeTrue();

            autostart.Apply(false, "");
            autostart.Read().Should().BeNull();
            autostart.IsEnabledFor(@"C:\Program Files\DualWave\DualWave.exe").Should().BeFalse();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Startup_uses_the_product_name_and_coordinates_with_older_instances()
    {
        AutostartRegistration.DefaultValueName.Should().Be("DualWave");
        SingleInstance.DefaultMutexName.Should().Be("AuraLink.SingleInstance.v2");
        SingleInstance.DefaultActivateEventName.Should().Be("AuraLink.Activate.v2");
    }

    [Theory]
    [InlineData(@"BTHENUM\{0000110b-0000-1000-8000-00805f9b34fb}_LOCALMFG&0000\7&1234&0&001A7DDA7113_C00000000", 0x001A7DDA7113UL)]
    [InlineData(@"BTHLE\DEV_001A7DDA7113\7&1234&0&001A7DDA7113", 0x001A7DDA7113UL)]
    [InlineData(@"BTHENUM\{0000110B-0000-1000-8000-00805F9B34FB}_VID&0001000F_PID&0001\7&ABCDEF&0&00AABBCCDDEE_C00000000", 0x00AABBCCDDEEUL)]
    public void Bluetooth_address_is_parsed_from_the_device_instance_id(string instanceId, ulong expected)
    {
        BluetoothAddress.Parse(instanceId).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"USB\VID_1234&PID_5678\5&123456&0&1")]
    [InlineData(@"SWD\MMDEVAPI\{0.0.0.00000000}.{26deb399-7b0e-48ec-90dd-aa60f5504327}")]
    [InlineData(@"BTHENUM\SOMETHING\SHORT")]
    public void Bluetooth_address_returns_null_when_no_address_is_present(string? instanceId)
    {
        BluetoothAddress.Parse(instanceId).Should().BeNull();
    }

    [Fact]
    public void Second_instance_signals_the_first_and_does_not_run_a_listener()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var mutex = "DualWave.Tests.Mutex." + suffix;
        var signal = "DualWave.Tests.Signal." + suffix;
        using var first = new SingleInstance(mutex, signal);
        using var second = new SingleInstance(mutex, signal);

        first.IsFirst.Should().BeTrue();
        second.IsFirst.Should().BeFalse();

        using var received = new ManualResetEventSlim();
        first.ActivationRequested += () => received.Set();
        second.SignalFirstInstance();

        received.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
    }
}
