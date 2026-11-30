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

    /// Clears the surface to fully transparent (alpha == 0) and creates a
    /// GDI+ Bitmap + Graphics pair targeting the premultiplied DIB pixels.
    std::unique_ptr<Gdiplus::Bitmap> CreateBackBufferBitmap();

    /// Presents the DIB section to the target layered window.
    bool Present(HWND hwnd, const POINT* dstPos = nullptr) const;

    int Width() const { return width_; }
    int Height() const { return height_; }
    const void* Bits() const { return bits_; }

private:
    int width_ = 0;
    int height_ = 0;
    HDC memDC_ = nullptr;
    HBITMAP dib_ = nullptr;
    HGDIOBJ oldBitmap_ = nullptr;
    void* bits_ = nullptr;
};

} // namespace cppgui
