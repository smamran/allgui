#include "LayeredSurface.hpp"

#include <cstring>

namespace cppgui {

LayeredSurface::~LayeredSurface() {
    Destroy();
}

bool LayeredSurface::Create(int width, int height) {
    Destroy();
    if (width <= 0 || height <= 0) {
        return false;
    }

    HDC screenDC = GetDC(nullptr);
    if (!screenDC) {
        return false;
    }

    memDC_ = CreateCompatibleDC(screenDC);
    if (!memDC_) {
        ReleaseDC(nullptr, screenDC);
        return false;
    }

    BITMAPINFO bmi{};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = width;
    bmi.bmiHeader.biHeight = -height; // Top-down DIB so scanlines match GDI+ PixelFormat32bppPARGB.
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;

    dib_ = CreateDIBSection(memDC_, &bmi, DIB_RGB_COLORS, &bits_, nullptr, 0);
    ReleaseDC(nullptr, screenDC);

    if (!dib_ || !bits_) {
        Destroy();
        return false;
    }

    oldBitmap_ = SelectObject(memDC_, dib_);
    width_ = width;
    height_ = height;
    byteSize_ = static_cast<std::size_t>(width_) * static_cast<std::size_t>(height_) * 4u;
    std::memset(bits_, 0, byteSize_);

    const int stride = width_ * 4;
    backBitmap_ = std::make_unique<Gdiplus::Bitmap>(
        width_,
        height_,
        stride,
        PixelFormat32bppPARGB,
        static_cast<BYTE*>(bits_)
    );
    if (!backBitmap_ || backBitmap_->GetLastStatus() != Gdiplus::Ok) {
        Destroy();
        return false;
    }
    backBitmap_->SetResolution(96.0f, 96.0f);

    graphics_ = std::unique_ptr<Gdiplus::Graphics>(Gdiplus::Graphics::FromImage(backBitmap_.get()));
    if (!graphics_ || graphics_->GetLastStatus() != Gdiplus::Ok) {
        Destroy();
        return false;
    }

    graphics_->SetSmoothingMode(Gdiplus::SmoothingModeAntiAlias);
    graphics_->SetPixelOffsetMode(Gdiplus::PixelOffsetModeDefault);
    graphics_->SetCompositingMode(Gdiplus::CompositingModeSourceOver);
    graphics_->SetCompositingQuality(Gdiplus::CompositingQualityHighSpeed);
    graphics_->SetTextRenderingHint(Gdiplus::TextRenderingHintAntiAliasGridFit);
    return true;
}

void LayeredSurface::Destroy() {
    graphics_.reset();
    backBitmap_.reset();

    if (memDC_ && oldBitmap_) {
        SelectObject(memDC_, oldBitmap_);
        oldBitmap_ = nullptr;
    }
    if (dib_) {
        DeleteObject(dib_);
        dib_ = nullptr;
    }
    if (memDC_) {
        DeleteDC(memDC_);
        memDC_ = nullptr;
    }
    bits_ = nullptr;
    byteSize_ = 0;
    width_ = 0;
    height_ = 0;
}

Gdiplus::Graphics* LayeredSurface::ClearAndGetGraphics() {
    if (!bits_ || !graphics_ || byteSize_ == 0) {
        return nullptr;
    }
    std::memset(bits_, 0, byteSize_);
    return graphics_.get();
}

Gdiplus::Graphics* LayeredSurface::CopyStaticAndGetGraphics(const void* srcBits, std::size_t byteSize) {
    if (!bits_ || !graphics_ || !srcBits || byteSize != byteSize_ || byteSize_ == 0) {
        return ClearAndGetGraphics();
    }
    std::memcpy(bits_, srcBits, byteSize_);
    return graphics_.get();
}

void LayeredSurface::FlushGraphics(Gdiplus::FlushIntention intention) const {
    if (graphics_) {
        graphics_->Flush(intention);
    }
}

bool LayeredSurface::Present(HWND hwnd, const POINT* dstPos) const {
    if (!hwnd || !memDC_ || !bits_) {
        return false;
    }

    // Flush GDI pipeline before reading from the DIB section.
    GdiFlush();

    HDC screenDC = GetDC(nullptr);
    if (!screenDC) {
        return false;
    }

    POINT srcPt{0, 0};
    SIZE wndSize{width_, height_};
    BLENDFUNCTION blend{};
    blend.BlendOp = AC_SRC_OVER;
    blend.BlendFlags = 0;
    blend.SourceConstantAlpha = 255;
    blend.AlphaFormat = AC_SRC_ALPHA;

    const BOOL ok = UpdateLayeredWindow(
        hwnd,
        screenDC,
        const_cast<POINT*>(dstPos),
        &wndSize,
        memDC_,
        &srcPt,
        0,
        &blend,
        ULW_ALPHA
    );

    ReleaseDC(nullptr, screenDC);
    return ok != FALSE;
}

} // namespace cppgui
