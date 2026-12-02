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
    private IntPtr _memDc;
    private IntPtr _hBitmap;
    private IntPtr _hOldBitmap;
    private IntPtr _bits;
    private void* _staticBits;
    private nuint _byteCount;
    private bool _hasStaticLayer;
    private Bitmap? _surfaceBitmap;
    private Graphics? _surfaceGraphics;
    private bool _disposed;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public float Scale { get; private set; }

    public LayeredRenderer(int width, int height, float scale = 1.0f)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Surface dimensions must be positive.");
        if (scale <= 0f || float.IsNaN(scale) || float.IsInfinity(scale))
            throw new ArgumentOutOfRangeException(nameof(scale), "Scale factor must be positive.");

        Scale = scale;

        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            throw new InvalidOperationException("Failed to acquire screen DC.");

        try
        {
            _memDc = NativeMethods.CreateCompatibleDC(screenDc);
            if (_memDc == IntPtr.Zero)
                throw new InvalidOperationException("Failed to create compatible memory DC.");
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }

        try
        {
            AllocateSurface(width, height);
        }
        catch
        {
            NativeMethods.DeleteDC(_memDc);
            throw;
        }
    }

    /// <summary>
    /// Updates the target DPI scale and reallocates the DIB section if physical dimensions changed.
    /// </summary>
    public void Resize(int width, int height, float scale)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Surface dimensions must be positive.");
        if (scale <= 0f || float.IsNaN(scale) || float.IsInfinity(scale))
            throw new ArgumentOutOfRangeException(nameof(scale), "Scale factor must be positive.");

        bool scaleChanged = Math.Abs(Scale - scale) > 0.0001f;
        Scale = scale;
        if (width == Width && height == Height)
        {
            if (scaleChanged)
            {
                _hasStaticLayer = false;
                ConfigureGraphics();
            }
            return;
        }

        _hasStaticLayer = false;
        AllocateSurface(width, height);
    }

    private void AllocateSurface(int width, int height)
    {
        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            throw new InvalidOperationException("Failed to acquire screen DC.");

        try
        {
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

            IntPtr newBitmap = NativeMethods.CreateDIBSection(
                screenDc,
                ref bmi,
                NativeMethods.DIB_RGB_COLORS,
                out IntPtr newBits,
                IntPtr.Zero,
                0);

            if (newBitmap == IntPtr.Zero || newBits == IntPtr.Zero)
            {
                if (newBitmap != IntPtr.Zero)
                    NativeMethods.DeleteObject(newBitmap);
                throw new InvalidOperationException("Failed to allocate 32-bit DIB section.");
            }

            _surfaceGraphics?.Dispose();
            _surfaceGraphics = null;
            _surfaceBitmap?.Dispose();
            _surfaceBitmap = null;

            if (_hOldBitmap != IntPtr.Zero)
            {
                NativeMethods.SelectObject(_memDc, _hOldBitmap);
                _hOldBitmap = IntPtr.Zero;
            }
            if (_hBitmap != IntPtr.Zero)
                NativeMethods.DeleteObject(_hBitmap);

            _hBitmap = newBitmap;
            _bits = newBits;
            _hOldBitmap = NativeMethods.SelectObject(_memDc, _hBitmap);
            Width = width;
            Height = height;
            nuint nextByteCount = (nuint)(width * height * 4);
            if (_staticBits == null || nextByteCount != _byteCount)
            {
                if (_staticBits != null)
                    NativeMemory.Free(_staticBits);
                _staticBits = NativeMemory.Alloc(nextByteCount);
            }
            _byteCount = nextByteCount;
            _hasStaticLayer = false;

            _surfaceBitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _bits);
            _surfaceBitmap.SetResolution(96f, 96f);
            _surfaceGraphics = Graphics.FromImage(_surfaceBitmap);
            ConfigureGraphics();
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void ConfigureGraphics()
    {
        if (_surfaceGraphics is null)
            return;

        _surfaceGraphics.ResetTransform();
        _surfaceGraphics.SmoothingMode = SmoothingMode.AntiAlias;
        _surfaceGraphics.PixelOffsetMode = PixelOffsetMode.Default;
        _surfaceGraphics.CompositingMode = CompositingMode.SourceOver;
        _surfaceGraphics.CompositingQuality = CompositingQuality.HighSpeed;
        _surfaceGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        _surfaceGraphics.InterpolationMode = InterpolationMode.Bilinear;
        if (Math.Abs(Scale - 1.0f) > 0.0001f)
            _surfaceGraphics.ScaleTransform(Scale, Scale);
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
    /// Bakes static layers once into an offscreen cache, initializes dynamic frames via memcpy,
    /// renders dynamic elements onto the persistent Graphics context, and updates the layered window.
    /// </summary>
    public void RenderCachedAndCommit(IntPtr hwnd, Point windowLocation, Action<Graphics> bakeStatic, Action<Graphics> drawDynamic)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (hwnd == IntPtr.Zero)
            return;

        RenderCachedToSurface(bakeStatic, drawDynamic);
        CommitToWindow(hwnd, windowLocation);
    }

    /// <summary>
    /// Renders onto the internal 32-bit premultiplied ARGB DIB buffer and validates pixel invariants.
    /// </summary>
    public void RenderToSurface(Action<Graphics> draw)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_surfaceGraphics is null)
            return;

        NativeMemory.Clear((void*)_bits, _byteCount);
        draw(_surfaceGraphics);
        _surfaceGraphics.Flush(FlushIntention.Sync);
        ValidatePremultipliedArgb();
    }

    /// <summary>
    /// Initializes the DIB surface from the cached static layer via memcpy and draws dynamic layers.
    /// </summary>
    public void RenderCachedToSurface(Action<Graphics> bakeStatic, Action<Graphics> drawDynamic)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_surfaceGraphics is null)
            return;

        if (!_hasStaticLayer)
        {
            NativeMemory.Clear((void*)_bits, _byteCount);
            bakeStatic(_surfaceGraphics);
            _surfaceGraphics.Flush(FlushIntention.Sync);
            ValidatePremultipliedArgb();
            NativeMemory.Copy((void*)_bits, _staticBits, _byteCount);
            _hasStaticLayer = true;
        }
        else
        {
            NativeMemory.Copy(_staticBits, (void*)_bits, _byteCount);
        }

        drawDynamic(_surfaceGraphics);
        _surfaceGraphics.Flush(FlushIntention.Sync);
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
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _surfaceGraphics?.Dispose();
        _surfaceGraphics = null;
        _surfaceBitmap?.Dispose();
        _surfaceBitmap = null;

        if (_staticBits != null)
        {
            NativeMemory.Free(_staticBits);
            _staticBits = null;
        }
        if (_hOldBitmap != IntPtr.Zero && _memDc != IntPtr.Zero)
        {
            NativeMethods.SelectObject(_memDc, _hOldBitmap);
            _hOldBitmap = IntPtr.Zero;
        }
        if (_hBitmap != IntPtr.Zero)
        {
            NativeMethods.DeleteObject(_hBitmap);
            _hBitmap = IntPtr.Zero;
        }
        if (_memDc != IntPtr.Zero)
        {
            NativeMethods.DeleteDC(_memDc);
            _memDc = IntPtr.Zero;
        }
    }
}
