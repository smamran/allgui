#pragma once

#include <windows.h>
#include <objidl.h>
#include <gdiplus.h>

#include <memory>

namespace cppgui {

/// Manages a top-down 32-bit premultiplied ARGB DIB section and presents it
/// to a WS_EX_LAYERED window via UpdateLayeredWindow(..., ULW_ALPHA).
class LayeredSurface {
public:
    LayeredSurface() = default;
    ~LayeredSurface();

    LayeredSurface(const LayeredSurface&) = delete;
    LayeredSurface& operator=(const LayeredSurface&) = delete;

    bool Create(int width, int height);
    void Destroy();

    /// Clears the surface to transparent and returns the persistent Graphics context.
    Gdiplus::Graphics* ClearAndGetGraphics();

    /// Initializes the DIB surface by copying pre-baked 32bppPARGB pixels and
    /// returns the persistent Graphics context.
    Gdiplus::Graphics* CopyStaticAndGetGraphics(const void* srcBits, std::size_t byteSize);

    /// Flushes pending GDI+ drawing into the DIB pixels.
    void FlushGraphics(Gdiplus::FlushIntention intention = Gdiplus::FlushIntentionSync) const;

    /// Presents the DIB section to the target layered window.
    bool Present(HWND hwnd, const POINT* dstPos = nullptr) const;

    int Width() const { return width_; }
    int Height() const { return height_; }
    std::size_t ByteSize() const { return byteSize_; }
    const void* Bits() const { return bits_; }
    void* MutableBits() { return bits_; }
    Gdiplus::Graphics* Graphics() const { return graphics_.get(); }

private:
    int width_ = 0;
    int height_ = 0;
    std::size_t byteSize_ = 0;
    HDC memDC_ = nullptr;
    HBITMAP dib_ = nullptr;
    HGDIOBJ oldBitmap_ = nullptr;
    void* bits_ = nullptr;
    std::unique_ptr<Gdiplus::Bitmap> backBitmap_;
    std::unique_ptr<Gdiplus::Graphics> graphics_;
};

} // namespace cppgui
