using System.Text.Json;
using DualWave.Core.Abstractions;

namespace DualWave.Windows.Lifecycle;

/// <summary>
/// Crash-safe default-device bookkeeping. A running.lock file marks that DualWave owns the
/// Windows default output; defaults.snapshot.json remembers what to restore. The lock is only
/// removed after a successful restore so the next start can retry after a crash or power loss.
/// </summary>
public sealed class DefaultDeviceRecovery
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly IDefaultDeviceService _defaults;
    private readonly string _directory;

    public DefaultDeviceRecovery(IDefaultDeviceService defaults, string? directory = null)
    {
        _defaults = defaults;
        _directory = directory ?? DualWave.Core.Settings.ProductPaths.DataDirectory;
    }

    public string LockPath => Path.Combine(_directory, "running.lock");
    public string SnapshotPath => Path.Combine(_directory, "defaults.snapshot.json");
    public bool HasPendingRecovery => File.Exists(LockPath);

    /// <summary>Restores defaults if a previous run left a lock. Returns true when recovery was attempted.</summary>
    public bool RecoverIfNeeded(out string? error)
    {
        error = null;
        if (!File.Exists(LockPath)) return false;

        var snapshot = ReadSnapshot();
        if (snapshot is null)
        {
            // A lock without a snapshot means there is nothing to restore. Remove it so a stale
            // file cannot block every future launch.
            TryDelete(LockPath);
            return true;
        }

        if (!_defaults.Restore((snapshot.Console, snapshot.Multimedia), out error)) return true;

        TryDelete(LockPath);
        TryDelete(SnapshotPath);
        return true;
    }

    /// <summary>Snapshots the current defaults (unless they are already the cable) and writes the lock.</summary>
    public bool SnapshotAndLock(string cableId, out string? error)
    {
        error = null;
        Directory.CreateDirectory(_directory);

        if (File.Exists(LockPath))
        {
            RecoverIfNeeded(out error);
            if (File.Exists(LockPath))
            {
                error ??= "A previous DualWave run still needs its default audio device restored.";
                return false;
            }
        }

        var current = _defaults.GetDefaults();
        var snapshot = new DefaultDeviceSnapshot(
            Matches(current.Console, cableId) ? null : current.Console,
            Matches(current.Multimedia, cableId) ? null : current.Multimedia,
            DateTimeOffset.UtcNow);

        try
        {
            WriteAtomic(SnapshotPath, JsonSerializer.Serialize(snapshot, JsonOptions));
            WriteAtomic(LockPath, $"DualWave started at {snapshot.CapturedAt:O}{Environment.NewLine}");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Restores defaults and removes the lock/snapshot. The lock survives a failed restore.</summary>
    public bool RestoreAndUnlock(out string? error)
    {
        error = null;
        var snapshot = ReadSnapshot();
        if (snapshot is null)
        {
            TryDelete(LockPath);
            return true;
        }

        if (!_defaults.Restore((snapshot.Console, snapshot.Multimedia), out error)) return false;

        TryDelete(LockPath);
        TryDelete(SnapshotPath);
        return true;
    }

    /// <summary>Restores defaults even when no lock exists (used by --restore-defaults and uninstall).</summary>
    public bool RestoreOnly(out string? error)
    {
        error = null;
        var snapshot = ReadSnapshot();
        if (snapshot is null)
        {
            TryDelete(LockPath);
            return true;
        }

        if (!_defaults.Restore((snapshot.Console, snapshot.Multimedia), out error)) return false;

        TryDelete(LockPath);
        TryDelete(SnapshotPath);
        return true;
    }

    public DefaultDeviceSnapshot? ReadSnapshot()
    {
        try
        {
            if (!File.Exists(SnapshotPath)) return null;
            return JsonSerializer.Deserialize<DefaultDeviceSnapshot>(File.ReadAllText(SnapshotPath), JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static bool Matches(string? endpointId, string cableId) =>
        !string.IsNullOrWhiteSpace(endpointId) &&
        endpointId.Equals(cableId, StringComparison.OrdinalIgnoreCase);

    private static void WriteAtomic(string path, string contents)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents);
        File.Move(temporary, path, overwrite: true);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }
}

public sealed record DefaultDeviceSnapshot(string? Console, string? Multimedia, DateTimeOffset CapturedAt);
