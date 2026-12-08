using DualWave.Core.Abstractions;
using Serilog;

namespace DualWave.Windows;

public sealed class SerilogAuraLogger : IAuraLogger, IDisposable
{
    private readonly Serilog.ILogger _logger;
    public SerilogAuraLogger(string directory)
    {
        Directory.CreateDirectory(directory);
        _logger = new LoggerConfiguration().MinimumLevel.Information().WriteTo.File(Path.Combine(directory, "dualwave-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 5, fileSizeLimitBytes: 2 * 1024 * 1024, rollOnFileSizeLimit: true, shared: true).CreateLogger();
    }
    public void Info(string message) => _logger.Information("{Message}", message);
    public void Warning(string message) => _logger.Warning("{Message}", message);
    public void Error(string message) => _logger.Error("{Message}", message);
    public void Dispose() => (_logger as IDisposable)?.Dispose();
}
