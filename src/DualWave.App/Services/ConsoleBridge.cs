using System.IO;
using System.Runtime.InteropServices;

namespace DualWave.App.Services;

/// <summary>Attaches the WinExe to the terminal that launched it so CLI commands can print.</summary>
public static class ConsoleBridge
{
    private const int AttachParentProcess = -1;

    public static bool IsAttached { get; private set; }

    public static void Attach()
    {
        if (IsAttached) return;
        try
        {
            if (!AttachConsole(AttachParentProcess)) return;
            var output = Console.OpenStandardOutput();
            Console.SetOut(new StreamWriter(output) { AutoFlush = true });
            var error = Console.OpenStandardError();
            Console.SetError(new StreamWriter(error) { AutoFlush = true });
            IsAttached = true;
        }
        catch { }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(int processId);
}
