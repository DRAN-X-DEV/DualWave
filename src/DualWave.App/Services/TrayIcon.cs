using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DualWave.App.Services;

/// <summary>
/// Small Shell_NotifyIcon wrapper. The seven-bar glyph is converted from the packaged PNG to an
/// HICON at the current DPI; a status dot is composited only for paused/faulted states.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int WmApp = 0x8000;
    private const int WmTrayIcon = WmApp + 1;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonUp = 0x0205;
    private const int WmContextMenu = 0x007B;

    private const uint NimAdd = 0;
    private const uint NimModify = 1;
    private const uint NimDelete = 2;
    private const uint NimSetVersion = 4;
    private const uint NifMessage = 0x1;
    private const uint NifIcon = 0x2;
    private const uint NifTip = 0x4;
    private const uint NotifyIconVersion4 = 4;

    private readonly HwndSource _source;
    private readonly uint _id = 1;
    private IntPtr _icon;
    private bool _dark = true;
    private bool _alert;
    private bool _disposed;
    private string _tooltip = "DualWave";

    public TrayIcon()
    {
        var parameters = new HwndSourceParameters("DualWaveTrayWindow")
        {
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3)
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        RebuildIcon();
        AddOrUpdate(NimAdd);
        var version = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _source.Handle,
            uID = _id,
            uFlags = 0,
            uTimeoutOrVersion = NotifyIconVersion4,
            szTip = "",
            szInfo = "",
            szInfoTitle = ""
        };
        Shell_NotifyIcon(NimSetVersion, ref version);
    }

    public event Action? LeftClick;
    public event Action? RightClick;

    /// <summary>True when the shell accepted the icon (Shell_NotifyIcon NIM_ADD).</summary>
    public bool IsAdded { get; private set; }

    public void SetTooltip(string text)
    {
        _tooltip = string.IsNullOrWhiteSpace(text) ? "DualWave" : text;
        if (_tooltip.Length > 127) _tooltip = _tooltip[..127];
        AddOrUpdate(NimModify);
    }

    public void SetDarkTheme(bool dark)
    {
        if (_dark == dark) return;
        _dark = dark;
        RebuildIcon();
        AddOrUpdate(NimModify);
    }

    public void SetAlert(bool alert)
    {
        if (_alert == alert) return;
        _alert = alert;
        RebuildIcon();
        AddOrUpdate(NimModify);
    }

    private void RebuildIcon()
    {
        var old = _icon;
        _icon = CreateIcon(_dark, _alert);
        if (old != IntPtr.Zero) DestroyIcon(old);
    }

    private void AddOrUpdate(uint message)
    {
        var data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _source.Handle,
            uID = _id,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayIcon,
            hIcon = _icon,
            szTip = _tooltip,
            szInfo = "",
            szInfoTitle = ""
        };
        var accepted = Shell_NotifyIcon(message, ref data);
        if (message == NimAdd)
        {
            IsAdded = accepted;
            if (!accepted) AppLog.Write("Tray icon could not be added.");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmTrayIcon) return IntPtr.Zero;
        var mouseMessage = (int)(lParam.ToInt64() & 0xFFFF);
        if (mouseMessage == WmLButtonUp)
        {
            LeftClick?.Invoke();
            handled = true;
        }
        else if (mouseMessage is WmRButtonUp or WmContextMenu)
        {
            RightClick?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private static IntPtr CreateIcon(bool dark, bool alert)
    {
        try
        {
            var size = TraySize();
            var source = new BitmapImage(new Uri(
                $"pack://application:,,,/Assets/tray-{(dark ? "white" : "black")}-{size}.png"));
            source.Freeze();

            BitmapSource bitmap = source;
            if (alert)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawImage(source, new Rect(0, 0, size, size));
                    var dot = Math.Max(4.0, size * 0.30);
                    var centre = new Point(size - dot / 2 - 0.5, size - dot / 2 - 0.5);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x0A)),
                        new Pen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)), 1), centre, dot / 2, dot / 2);
                }
                var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                rendered.Render(visual);
                rendered.Freeze();
                bitmap = rendered;
            }

            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
            converted.Freeze();
            var width = converted.PixelWidth;
            var height = converted.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            converted.CopyPixels(pixels, stride, 0);

            var header = new BitmapInfoHeader
            {
                biSize = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
                biSizeImage = (uint)pixels.Length
            };
            var dcScreen = GetDC(IntPtr.Zero);
            var color = CreateDIBSection(dcScreen, ref header, 0, out var bits, IntPtr.Zero, 0);
            ReleaseDC(IntPtr.Zero, dcScreen);
            if (color == IntPtr.Zero) return IntPtr.Zero;

            Marshal.Copy(pixels, 0, bits, pixels.Length);
            var mask = CreateBitmap(width, height, 1, 1, IntPtr.Zero);
            var info = new IconInfo { fIcon = true, hbmMask = mask, hbmColor = color };
            var icon = CreateIconIndirect(ref info);
            DeleteObject(mask);
            DeleteObject(color);
            return icon;
        }
        catch (Exception ex)
        {
            AppLog.Write("Tray icon creation failed", ex);
            return IntPtr.Zero;
        }
    }

    private static int TraySize()
    {
        try
        {
            var dpi = GetDpiForSystem();
            return dpi >= 192 ? 32 : dpi >= 144 ? 24 : dpi >= 120 ? 20 : 16;
        }
        catch
        {
            return 16;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _source.Handle,
            uID = _id,
            szTip = "",
            szInfo = "",
            szInfoTitle = ""
        };
        Shell_NotifyIcon(NimDelete, ref data);
        if (_icon != IntPtr.Zero) DestroyIcon(_icon);
        _icon = IntPtr.Zero;
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader header, uint usage,
        out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, IntPtr bits);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
