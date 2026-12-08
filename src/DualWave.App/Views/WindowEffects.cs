using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DualWave.App.Themes;

namespace DualWave.App.Views;

internal static class WindowEffects
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmWindowCornerPreference = 33;
    private const int DwmBorderColor = 34;
    private const int DwmSystemBackdropType = 38;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        try
        {
            var dark = ThemeManager.IsDark ? 1 : 0;
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
            var rounded = 2;
            DwmSetWindowAttribute(handle, DwmWindowCornerPreference, ref rounded, sizeof(int));
            var backdrop = 2; // Mica; harmless if the OS ignores it and the gradient fallback is used.
            DwmSetWindowAttribute(handle, DwmSystemBackdropType, ref backdrop, sizeof(int));
            var border = ThemeManager.IsDark ? unchecked((int)0x00202020) : unchecked((int)0x00DADADA);
            DwmSetWindowAttribute(handle, DwmBorderColor, ref border, sizeof(int));
        }
        catch (Exception) { }
    }
}
