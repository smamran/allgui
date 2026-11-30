using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace DotWinFormGui;

/// <summary>
/// Manages a 32-bit premultiplied ARGB DIB section, renders antialiased GDI+ graphics into it,
/// enforces premultiplied channel invariants (B, G, R <= A), and commits to a layered HWND
/// via UpdateLayeredWindow.
/// </summary>
internal sealed unsafe class LayeredRenderer : IDisposable
{
    private readonly IntPtr _memDc;
    private readonly IntPtr _hBitmap;
    private readonly IntPtr _bits;
    private bool _disposed;

    public int Width { get; }
    public int Height { get; }

    public LayeredRenderer(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Surface dimensions must be positive.");

        Width = width;
        Height = height;

        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            throw new InvalidOperationException("Failed to acquire screen DC.");

        try
        {
            _memDc = NativeMethods.CreateCompatibleDC(screenDc);
            if (_memDc == IntPtr.Zero)
                throw new InvalidOperationException("Failed to create compatible memory DC.");

            var bmi = new NativeMethods.BITMAPINFO
            {
                bmiHeader = new NativeMethods.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // Top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = NativeMethods.BI_RGB,
                    biSizeImage = (uint)(width * height * 4)
                }
            };

            _hBitmap = NativeMethods.CreateDIBSection(
                screenDc,
                ref bmi,
                NativeMethods.DIB_RGB_COLORS,
                out _bits,
                IntPtr.Zero,
                0);

            if (_hBitmap == IntPtr.Zero || _bits == IntPtr.Zero)
            {
                NativeMethods.DeleteDC(_memDc);
                throw new InvalidOperationException("Failed to allocate 32-bit DIB section.");
            }
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>
    /// Clears the DIB surface, invokes the GDI+ draw callback, validates premultiplied ARGB pixels,
    /// and updates the target layered window.
    /// </summary>
    public void RenderAndCommit(IntPtr hwnd, Point windowLocation, Action<Graphics> draw)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (hwnd == IntPtr.Zero)
            return;

        RenderToSurface(draw);
        CommitToWindow(hwnd, windowLocation);
    }

    /// <summary>
    /// Renders onto the internal 32-bit premultiplied ARGB DIB buffer and validates pixel invariants.
    /// </summary>
    public void RenderToSurface(Action<Graphics> draw)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        nuint byteCount = (nuint)(Width * Height * 4);
        NativeMemory.Clear((void*)_bits, byteCount);

        using (var surface = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, _bits))
        using (var g = Graphics.FromImage(surface))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.CompositingMode = CompositingMode.SourceOver;

            draw(g);
        }

        ValidatePremultipliedArgb();
    }

    /// <summary>
    /// Copies the DIB surface into a managed Bitmap snapshot (useful for diagnostics/verification).
    /// </summary>
    public Bitmap CreateSnapshotBitmap()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var copy = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        BitmapData data = copy.LockBits(
            new Rectangle(0, 0, Width, Height),
            ImageLockMode.WriteOnly,
            PixelFormat.Format32bppPArgb);
        try
        {
            Buffer.MemoryCopy((void*)_bits, (void*)data.Scan0, (long)data.Stride * Height, (long)Width * Height * 4);
        }
        finally
        {
            copy.UnlockBits(data);
        }
        return copy;
    }

    private void ValidatePremultipliedArgb()
    {
        byte* ptr = (byte*)_bits;
        int pixelCount = Width * Height;

        for (int i = 0; i < pixelCount; i++)
        {
            byte a = ptr[3];
            if (a == 0)
            {
                ptr[0] = 0;
                ptr[1] = 0;
                ptr[2] = 0;
            }
            else if (a < 255)
            {
                if (ptr[0] > a) ptr[0] = a;
                if (ptr[1] > a) ptr[1] = a;
                if (ptr[2] > a) ptr[2] = a;
            }
            ptr += 4;
        }
    }

    private void CommitToWindow(IntPtr hwnd, Point windowLocation)
    {
        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            return;

        IntPtr previousBitmap = NativeMethods.SelectObject(_memDc, _hBitmap);
        try
        {
            var dstPoint = new NativeMethods.POINT(windowLocation.X, windowLocation.Y);
            var size = new NativeMethods.SIZE(Width, Height);
            var srcPoint = new NativeMethods.POINT(0, 0);
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };

            NativeMethods.UpdateLayeredWindow(
                hwnd,
                screenDc,
                ref dstPoint,
                ref size,
                _memDc,
                ref srcPoint,
                0,
                ref blend,
                NativeMethods.ULW_ALPHA);
        }
        finally
        {
            if (previousBitmap != IntPtr.Zero)
                NativeMethods.SelectObject(_memDc, previousBitmap);

            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_hBitmap != IntPtr.Zero)
            NativeMethods.DeleteObject(_hBitmap);
        if (_memDc != IntPtr.Zero)
            NativeMethods.DeleteDC(_memDc);
    }
}
