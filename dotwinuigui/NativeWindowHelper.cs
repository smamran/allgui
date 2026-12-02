using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;

namespace dotwinuigui;

/// <summary>
/// Provides a fully transparent (alpha = 0) WinUI 3 SystemBackdrop using Windows.UI.Composition
/// without requiring any third-party packages.
/// </summary>
public sealed partial class TransparentSystemBackdrop : SystemBackdrop
{
    private Windows.UI.Composition.Compositor? _compositor;
    private Windows.UI.Composition.CompositionColorBrush? _transparentBrush;
    private object? _dispatcherQueueController;

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        internal int dwSize;
        internal int threadType;
        internal int apartmentType;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(
        DispatcherQueueOptions options,
        [MarshalAs(UnmanagedType.IUnknown)] out object dispatcherQueueController);

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);

        EnsureWindowsSystemDispatcherQueueController();
        _compositor ??= new Windows.UI.Composition.Compositor();
        _transparentBrush = _compositor.CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
        connectedTarget.SystemBackdrop = _transparentBrush;
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        disconnectedTarget.SystemBackdrop = null;
        _transparentBrush?.Dispose();
        _transparentBrush = null;
        _compositor?.Dispose();
        _compositor = null;
    }

    private void EnsureWindowsSystemDispatcherQueueController()
    {
        if (Windows.System.DispatcherQueue.GetForCurrentThread() is not null || _dispatcherQueueController is not null)
        {
            return;
        }

        var options = new DispatcherQueueOptions
        {
            dwSize = Marshal.SizeOf<DispatcherQueueOptions>(),
            threadType = 2,    // DQTYPE_THREAD_CURRENT
            apartmentType = 2  // DQTAT_COM_STA
        };
        _ = CreateDispatcherQueueController(options, out _dispatcherQueueController);
    }
}

/// <summary>
/// Win32 / DWM interop helper for configuring a frameless, per-pixel transparent, click-through
/// WinUI 3 popup window with smooth pointer-captured dragging.
/// </summary>
public static partial class NativeWindowHelper
{
    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;

    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint WS_BORDER = 0x00800000;
    private const uint WS_DLGFRAME = 0x00400000;
    private const uint WS_MINIMIZEBOX = 0x00020000;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_SYSMENU = 0x00080000;
    private const uint WS_POPUP = 0x80000000;

    private const uint WS_EX_LAYERED = 0x00080000;
    private const uint WS_EX_TRANSPARENT = 0x00000020;
    private const uint LWA_ALPHA = 0x00000002;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;

    private const int DWMWA_NCRENDERING_POLICY = 2;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;

    private const int DWMNCRP_DISABLED = 1;
    private const int DWMWCP_DONOTROUND = 1;
    private const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint hWnd, int nIndex);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out POINT lpPoint);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(nint hWnd, out RECT lpRect);

    [LibraryImport("user32.dll")]
    public static partial nint SetCapture(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ReleaseCapture();

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(nint hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(nint hWnd);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmExtendFrameIntoClientArea(nint hWnd, ref MARGINS pMarInset);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int dwAttribute, ref uint pvAttribute, int cbAttribute);

    /// <summary>
    /// Configures the WinUI 3 <paramref name="window"/> as a fixed-size, frameless, borderless,
    /// per-pixel transparent popup window with taskbar icon support.
    /// </summary>
    public static AppWindow ConfigureFramelessTransparentWindow(
        Window window,
        double logicalWidth,
        double logicalHeight,
        string iconRelativePath)
    {
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }

        // Apply taskbar / Alt+Tab icon
        string fullIconPath = Path.Combine(AppContext.BaseDirectory, iconRelativePath);
        if (File.Exists(fullIconPath))
        {
            appWindow.SetIcon(fullIconPath);
        }
        appWindow.IsShownInSwitchers = true;

        // Strip residual window chrome styles so no rectangular border or DWM shadow appears
        uint style = unchecked((uint)GetWindowLongPtr(hwnd, GWL_STYLE));
        style &= ~(WS_CAPTION | WS_THICKFRAME | WS_BORDER | WS_DLGFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU);
        style |= WS_POPUP;
        SetWindowLongPtr(hwnd, GWL_STYLE, unchecked((nint)style));

        // Disable OS rounded corners, OS border, and DWM non-client shadow
        int cornerPref = DWMWCP_DONOTROUND;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));

        uint borderColor = DWMWA_COLOR_NONE;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(uint));

        int ncPolicy = DWMNCRP_DISABLED;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_NCRENDERING_POLICY, ref ncPolicy, sizeof(int));

        // Extend DWM glass frame across the entire client area for per-pixel alpha composition
        MARGINS margins = new()
        {
            cxLeftWidth = -1,
            cxRightWidth = -1,
            cyTopHeight = -1,
            cyBottomHeight = -1
        };
        _ = DwmExtendFrameIntoClientArea(hwnd, ref margins);

        // Size and center at current window DPI
        double scale = GetDpiScale(hwnd);
        int physicalW = (int)Math.Round(logicalWidth * scale);
        int physicalH = (int)Math.Round(logicalHeight * scale);

        DisplayArea? displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
        if (displayArea is not null)
        {
            RectInt32 workArea = displayArea.WorkArea;
            int x = workArea.X + (workArea.Width - physicalW) / 2;
            int y = workArea.Y + (workArea.Height - physicalH) / 2;
            appWindow.MoveAndResize(new RectInt32(x, y, physicalW, physicalH));
        }
        else
        {
            appWindow.Resize(new SizeInt32(physicalW, physicalH));
        }

        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

        return appWindow;
    }

    private static readonly ConcurrentDictionary<nint, bool> ClickThroughCache = new();
    private static readonly ConcurrentDictionary<nint, double> DpiScaleCache = new();

    /// <summary>
    /// Returns the DPI scale factor (1.0 at 96 DPI) for <paramref name="hwnd"/>.
    /// </summary>
    public static double GetDpiScale(nint hwnd)
    {
        uint dpi = GetDpiForWindow(hwnd);
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        DpiScaleCache[hwnd] = scale;
        return scale;
    }

    /// <summary>
    /// Releases cached per-window native state when a window closes.
    /// </summary>
    public static void ClearWindowCache(nint hwnd)
    {
        ClickThroughCache.TryRemove(hwnd, out _);
        DpiScaleCache.TryRemove(hwnd, out _);
    }

    /// <summary>
    /// Toggles <c>WS_EX_LAYERED | WS_EX_TRANSPARENT</c> on <paramref name="hwnd"/> so transparent outer padding
    /// passes mouse clicks through to underlying desktop windows without clipping soft drop shadows.
    /// </summary>
    public static void SetClickThrough(nint hwnd, bool clickThrough)
    {
        if (ClickThroughCache.TryGetValue(hwnd, out bool current) && current == clickThrough)
        {
            return;
        }

        uint exStyle = unchecked((uint)GetWindowLongPtr(hwnd, GWL_EXSTYLE));
        uint target = clickThrough
            ? (exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT)
            : (exStyle & ~(WS_EX_LAYERED | WS_EX_TRANSPARENT));

        ClickThroughCache[hwnd] = clickThrough;
        if (target != exStyle)
        {
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, unchecked((nint)target));
            if (clickThrough)
            {
                SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
            }
            SetWindowPos(hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
    }

    /// <summary>
    /// Queries raw screen cursor position for <paramref name="hwnd"/> change detection.
    /// </summary>
    public static bool TryGetCursorInWindowDip(nint hwnd, out Point dipPoint, out POINT screenCursor)
    {
        dipPoint = default;
        if (!GetCursorPos(out screenCursor) || !GetWindowRect(hwnd, out RECT rect))
        {
            return false;
        }

        double scale = DpiScaleCache.TryGetValue(hwnd, out double cached) ? cached : GetDpiScale(hwnd);
        dipPoint = new Point((screenCursor.X - rect.Left) / scale, (screenCursor.Y - rect.Top) / scale);
        return true;
    }

    /// <summary>
    /// Converts the current screen cursor position into logical DIP coordinates relative to <paramref name="hwnd"/>.
    /// Returns false if cursor or window bounds could not be queried.
    /// </summary>
    public static bool TryGetCursorInWindowDip(nint hwnd, out Point dipPoint)
    {
        return TryGetCursorInWindowDip(hwnd, out dipPoint, out _);
    }

    /// <summary>
    /// Moves the window by screen coordinates using <c>SetWindowPos</c> with <c>SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE</c>.
    /// </summary>
    public static void MoveWindow(nint hwnd, int x, int y)
    {
        SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}
