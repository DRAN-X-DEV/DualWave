using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;

namespace DualWave.Windows.Lifecycle;

/// <summary>Process-wide latency and power settings from the build specification (12.4).</summary>
public static class ProcessHardening
{
    private const int ProcessPowerThrottling = 4;
    private const uint ProcessPowerThrottlingExecutionSpeed = 0x1;

    public static void Apply()
    {
        try { GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency; } catch { }
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
        try
        {
            var state = new ProcessPowerThrottlingState
            {
                Version = 1,
                ControlMask = ProcessPowerThrottlingExecutionSpeed,
                StateMask = 0
            };
            SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state,
                (uint)Marshal.SizeOf<ProcessPowerThrottlingState>());
        }
        catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessPowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(IntPtr process, int informationClass,
        ref ProcessPowerThrottlingState information, uint size);
}

/// <summary>Registers the current audio thread with MMCSS "Pro Audio" for glitch-free scheduling.</summary>
public sealed class MmcssScope : IDisposable
{
    private IntPtr _handle;
    private uint _taskIndex;

    private MmcssScope(IntPtr handle, uint taskIndex)
    {
        _handle = handle;
        _taskIndex = taskIndex;
    }

    public static MmcssScope Enter(string taskName = "Pro Audio")
    {
        try
        {
            var handle = AvSetMmThreadCharacteristicsW(taskName, out var taskIndex);
            return new MmcssScope(handle, taskIndex);
        }
        catch
        {
            return new MmcssScope(IntPtr.Zero, 0);
        }
    }

    public void Dispose()
    {
        if (_handle == IntPtr.Zero) return;
        try { AvRevertMmThreadCharacteristics(_handle); } catch { }
        _handle = IntPtr.Zero;
        _taskIndex = 0;
    }

    [DllImport("avrt.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr AvSetMmThreadCharacteristicsW(string taskName, out uint taskIndex);

    [DllImport("avrt.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AvRevertMmThreadCharacteristics(IntPtr taskHandle);
}
