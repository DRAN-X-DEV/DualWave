using System.IO;
using System.Text;

namespace DualWave.App;

/// <summary>Small append-only log so startup failures leave evidence without a debugger.</summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private static readonly string LogDirectory = Path.Combine(
        Core.Settings.ProductPaths.DataDirectory, "logs");
    private static readonly string LogPath = Path.Combine(LogDirectory, $"app-{DateTime.Now:yyyyMMdd}.log");

    public static string FilePath => LogPath;

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(LogDirectory);
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch { }
    }

    public static void Write(string message, Exception exception) =>
        Write($"{message}{Environment.NewLine}{exception}");
}
