using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace DotGui
{
    /// <summary>
    /// Manages a 32-bit top-down premultiplied ARGB DIB section and memory DC,
    /// rendering antialiased GDI+ graphics and committing them via UpdateLayeredWindow.
    /// </summary>
    internal sealed class LayeredRenderer : IDisposable
    {
        private readonly int _width;
        private readonly int _height;
        private readonly long _byteSize;
        private IntPtr _memDc;
        private IntPtr _hBitmap;
        private IntPtr _hOldBitmap;
        private IntPtr _dibBits;
        private IntPtr _staticBits;
        private bool _hasStaticLayer;
        private Bitmap _surfaceBitmap;
        private Graphics _surfaceGraphics;
        private bool _disposed;

        public LayeredRenderer(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            _width = width;
            _height = height;
            _byteSize = (long)width * height * 4L;

            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                _memDc = NativeMethods.CreateCompatibleDC(screenDc);
                if (_memDc == IntPtr.Zero)
                {
                    throw new InvalidOperationException("CreateCompatibleDC failed.");
                }

                var bmi = new NativeMethods.BITMAPINFO
                {
                    bmiHeader = new NativeMethods.BITMAPINFOHEADER
                    {
                        biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER)),
                        biWidth = width,
                        biHeight = -height, // Top-down DIB matching GDI+ scanline order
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
                    out _dibBits,
                    IntPtr.Zero,
                    0);

                if (_hBitmap == IntPtr.Zero || _dibBits == IntPtr.Zero)
                {
                    throw new InvalidOperationException("CreateDIBSection failed.");
                }

                _hOldBitmap = NativeMethods.SelectObject(_memDc, _hBitmap);

                // Wrap the DIB section buffer directly as 32-bit premultiplied ARGB (PARGB)
                // so GDI+ writes R' = R * A / 255, G' = G * A / 255, B' = B * A / 255 directly.
                _surfaceBitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _dibBits);
                _surfaceBitmap.SetResolution(96f, 96f);

                _surfaceGraphics = Graphics.FromImage(_surfaceBitmap);
                ConfigureGraphics(_surfaceGraphics);
                _staticBits = Marshal.AllocHGlobal(new IntPtr(_byteSize));
            }
            catch
            {
                Dispose();
                throw;
            }
            finally
            {
                if (screenDc != IntPtr.Zero)
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        public int Width => _width;
        public int Height => _height;

        /// <summary>
        /// Clears the DIB surface to transparent, invokes the draw callback with high-quality
        /// antialiased GDI+ settings, enforces valid premultiplied bounds, and pushes the
        /// resulting 32-bit ARGB frame to the layered window via UpdateLayeredWindow.
        /// </summary>
        public void RenderAndCommit(IntPtr hwnd, Point? windowLocation, Action<Graphics> drawCallback)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LayeredRenderer));
            if (drawCallback == null) throw new ArgumentNullException(nameof(drawCallback));
            if (hwnd == IntPtr.Zero) return;

            RenderToDib(drawCallback);
            CommitToLayeredWindow(hwnd, windowLocation);
        }

        /// <summary>
        /// Ensures the static background layer is baked once, initializes the DIB back buffer via
        /// fast memcpy of the static cache, draws dynamic content using the persistent Graphics
        /// context, and commits to the layered window.
        /// </summary>
        public void RenderCachedAndCommit(
            IntPtr hwnd,
            Point? windowLocation,
            Action<Graphics> bakeStaticCallback,
            Action<Graphics> drawDynamicCallback)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LayeredRenderer));
            if (drawDynamicCallback == null) throw new ArgumentNullException(nameof(drawDynamicCallback));
            if (hwnd == IntPtr.Zero) return;

            RenderToDibCached(bakeStaticCallback, drawDynamicCallback);
            CommitToLayeredWindow(hwnd, windowLocation);
        }

        private void CommitToLayeredWindow(IntPtr hwnd, Point? windowLocation)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                var size = new NativeMethods.SIZE(_width, _height);
                var srcPoint = new NativeMethods.POINT(0, 0);
                var blend = new NativeMethods.BLENDFUNCTION
                {
                    BlendOp = NativeMethods.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = NativeMethods.AC_SRC_ALPHA
                };

                if (windowLocation.HasValue)
                {
                    var dstPoint = new NativeMethods.POINT(windowLocation.Value.X, windowLocation.Value.Y);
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
                else
                {
                    NativeMethods.UpdateLayeredWindow(
                        hwnd,
                        screenDc,
                        IntPtr.Zero,
                        ref size,
                        _memDc,
                        ref srcPoint,
                        0,
                        ref blend,
                        NativeMethods.ULW_ALPHA);
                }
            }
            finally
            {
                if (screenDc != IntPtr.Zero)
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        /// <summary>
        /// Renders onto the 32-bit premultiplied ARGB DIB section without committing to an HWND.
        /// Useful for offscreen verification or snapshot exports.
        /// </summary>
        public void RenderToDib(Action<Graphics> drawCallback)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LayeredRenderer));
            if (drawCallback == null) throw new ArgumentNullException(nameof(drawCallback));

            _surfaceGraphics.Clear(Color.Transparent);
            drawCallback(_surfaceGraphics);
            _surfaceGraphics.Flush(FlushIntention.Sync);
            ClampPremultipliedChannels();
        }

        /// <summary>
        /// Renders dynamic layers onto a memcpy of the pre-baked static chrome layer without
        /// clearing, re-baking shadows/watermark/rings, or running full-surface pixel loops.
        /// </summary>
        public unsafe void RenderToDibCached(Action<Graphics> bakeStaticCallback, Action<Graphics> drawDynamicCallback)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LayeredRenderer));
            if (drawDynamicCallback == null) throw new ArgumentNullException(nameof(drawDynamicCallback));

            if (!_hasStaticLayer && bakeStaticCallback != null)
            {
                _surfaceGraphics.Clear(Color.Transparent);
                bakeStaticCallback(_surfaceGraphics);
                _surfaceGraphics.Flush(FlushIntention.Sync);
                ClampPremultipliedChannels();
                Buffer.MemoryCopy(_dibBits.ToPointer(), _staticBits.ToPointer(), _byteSize, _byteSize);
                _hasStaticLayer = true;
            }
            else if (_hasStaticLayer)
            {
                Buffer.MemoryCopy(_staticBits.ToPointer(), _dibBits.ToPointer(), _byteSize, _byteSize);
            }
            else
            {
                _surfaceGraphics.Clear(Color.Transparent);
            }

            drawDynamicCallback(_surfaceGraphics);
            _surfaceGraphics.Flush(FlushIntention.Sync);
        }

        private static void ConfigureGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.Bilinear;
        }

        /// <summary>
        /// Copies the current DIB surface into a standalone Bitmap snapshot.
        /// </summary>
        public Bitmap CreateSnapshot()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LayeredRenderer));
            return (Bitmap)_surfaceBitmap.Clone();
        }

        /// <summary>
        /// Ensures every pixel in the DIB buffer satisfies B <= A, G <= A, R <= A
        /// (premultiplied ARGB invariant required by UpdateLayeredWindow).
        /// </summary>
        private unsafe void ClampPremultipliedChannels()
        {
            byte* ptr = (byte*)_dibBits.ToPointer();
            int pixelCount = _width * _height;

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

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_surfaceGraphics != null)
            {
                _surfaceGraphics.Dispose();
                _surfaceGraphics = null;
            }

            if (_surfaceBitmap != null)
            {
                _surfaceBitmap.Dispose();
                _surfaceBitmap = null;
            }

            if (_staticBits != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_staticBits);
                _staticBits = IntPtr.Zero;
            }

            if (_memDc != IntPtr.Zero)
            {
                if (_hOldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(_memDc, _hOldBitmap);
                    _hOldBitmap = IntPtr.Zero;
                }

                NativeMethods.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }

            if (_hBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(_hBitmap);
                _hBitmap = IntPtr.Zero;
            }

            _dibBits = IntPtr.Zero;
        }
    }
}
