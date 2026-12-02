#pragma once

#include "Geometry.hpp"
#include "LayeredSurface.hpp"

#include <cstdint>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <vector>

namespace cppgui {

struct PopupConfig {
    std::wstring pillLabel = L"Today";
    std::wstring windowTitle = L"cppgui";
    std::optional<POINT> initialPosition;
    bool quitOnDestroy = true;
    std::function<void()> onPillClick;
    std::function<void()> onClose;
};

/// Frameless per-pixel alpha-layered popup window rendered via GDI+ onto a
/// 32-bit premultiplied ARGB DIB section and presented with UpdateLayeredWindow.
class PopupWindow {
public:
    explicit PopupWindow(PopupConfig config = {});
    virtual ~PopupWindow();

    PopupWindow(const PopupWindow&) = delete;
    PopupWindow& operator=(const PopupWindow&) = delete;

    bool Create(HINSTANCE instance, int cmdShow = SW_SHOWDEFAULT);
    void Show(int cmdShow = SW_SHOW);
    void Close();
    void Invalidate();

    HWND Handle() const { return hwnd_; }
    const LayeredSurface& Surface() const { return surface_; }
    void SetPillLabel(std::wstring label);
    const std::wstring& PillLabel() const { return config_.pillLabel; }

protected:
    /// Returns the HINSTANCE used to create this window.
    HINSTANCE Instance() const { return instance_; }

    /// Returns the currently hovered interactive item ID, or -1 if none.
    int HoveredItemId() const { return hoveredItemId_; }

    /// Returns the currently pressed interactive item ID while pointer is inside it, or -1.
    int PressedItemId() const {
        return (pressedZone_ == HitZone::Content && isPressedInside_) ? pressedItemId_ : -1;
    }

    /// Invoked once after HWND creation and before the initial paint.
    virtual void OnWindowCreated();

    /// Invoked during WM_DESTROY before the surface is destroyed.
    virtual void OnWindowDestroy();

    /// Override to render static background content once (baked into cached chrome layer).
    virtual void PaintStaticBodyContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect);

    /// Override to render custom controls inside the crimson header (36, 46, 420, 78).
    virtual void PaintHeaderContent(Gdiplus::Graphics& graphics, Gdiplus::RectF headerRect);

    /// Override to render custom content (calendar grid, dates, etc.) inside
    /// contentRect (x=56, y=140, w=380, h=385). Empty by default.
    virtual void PaintContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect);

    /// Override to hit-test interactive items inside headerRect (checked before window drag).
    /// Return a non-negative ID if hit, or -1 if draggable header space.
    virtual int HitTestHeader(Gdiplus::Point pt) const;

    /// Override to hit-test interactive items inside contentRect.
    /// Return a non-negative ID if hit, or -1 if nothing inside contentRect was hit.
    virtual int HitTestContent(Gdiplus::Point pt) const;

    /// Optional hook invoked when an interactive item (header or content) is clicked.
    virtual void OnContentClick(Gdiplus::Point pt, int itemId);

    /// Optional hook invoked when the bottom pill button is clicked.
    virtual void OnPillClick();

    /// Override to report whether subclass needs the shared 16ms animation timer.
    virtual bool OnAnimationActive() const;

    /// Invoked each tick of the shared 16ms animation timer while active; return true if repaint needed.
    virtual bool OnAnimationTick(ULONGLONG nowTick);

    /// Recomputes whether the shared animation timer + high-res timer period are active.
    void SyncAnimationTimer();

    /// Invalidates cached static layer so it will re-bake on the next frame.
    void InvalidateStaticLayer();

    /// Returns true if another arrow navigation WM_KEYDOWN is already queued for this window.
    bool HasQueuedNavKey() const;

    /// Optional hook for key presses; return true if handled.
    virtual bool OnKeyDown(WPARAM virtualKey, LPARAM lParam);

private:
    enum class HitZone {
        None,
        CloseButton,
        PillButton,
        HeaderDrag,
        Content
    };

    static LRESULT CALLBACK WindowProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam);
    LRESULT HandleMessage(UINT msg, WPARAM wParam, LPARAM lParam);

    HitZone HitTest(Gdiplus::Point pt, int* outContentId = nullptr) const;

    void OnMouseMove(Gdiplus::Point pt);
    void OnMouseLeave();
    void OnLButtonDown(Gdiplus::Point pt);
    void OnLButtonUp(Gdiplus::Point pt);
    void OnCaptureChanged();
    void OnTimer(UINT_PTR timerId);

    void UpdatePillAnimation(bool targetHovered);
    void RenderAndPresent(const POINT* dstPos = nullptr);

    void EnsureCachedResources();
    void DestroyCachedResources();
    void EnsureStaticLayer();

    void PaintCardShadow(Gdiplus::Graphics& g) const;
    void PaintBodyStatic(Gdiplus::Graphics& g);
    void PaintHeaderStatic(Gdiplus::Graphics& g) const;
    void PaintRings(Gdiplus::Graphics& g) const;
    void PaintCloseButton(Gdiplus::Graphics& g) const;
    void PaintPillButton(Gdiplus::Graphics& g) const;

    PopupConfig config_;
    HINSTANCE instance_ = nullptr;
    HWND hwnd_ = nullptr;
    LayeredSurface surface_;

    // Cached static background (card shadow + dark body + red header chrome + rings + static body content).
    std::vector<std::uint8_t> staticLayerBits_;
    bool staticLayerValid_ = false;

    // Pre-baked pill shadow sprites and cached GDI+ resources for PopupWindow chrome.
    std::unique_ptr<Gdiplus::Bitmap> pillShadowNormal_;
    std::unique_ptr<Gdiplus::Bitmap> pillShadowPressed_;
    std::unique_ptr<Gdiplus::FontFamily> pillSemiboldFamily_;
    std::unique_ptr<Gdiplus::FontFamily> pillFallbackFamily_;
    std::unique_ptr<Gdiplus::Font> pillFont_;
    std::unique_ptr<Gdiplus::StringFormat> pillStringFormat_;
    std::unique_ptr<Gdiplus::SolidBrush> pillTextBrush_;
    std::unique_ptr<Gdiplus::GraphicsPath> bodyClipPath_;
    std::unique_ptr<Gdiplus::GraphicsPath> headerClipPath_;
    mutable std::unique_ptr<Gdiplus::GraphicsPath> reusablePath_;
    mutable std::unique_ptr<Gdiplus::SolidBrush> reusableBrush_;
    mutable std::unique_ptr<Gdiplus::Pen> reusablePen_;

    HitZone hoveredZone_ = HitZone::None;
    HitZone pressedZone_ = HitZone::None;
    int hoveredItemId_ = -1;
    int pressedItemId_ = -1;
    bool isPressedInside_ = false;
    bool isDragging_ = false;
    bool isTrackingMouse_ = false;
    bool suppressImmediatePresent_ = false;
    bool dirty_ = false;

    POINT dragCursorStart_{};
    POINT dragWindowStart_{};

    // Coalesced ~16ms animation timer for pill hover transition and subclass animations.
    static constexpr UINT_PTR kAnimTimerId = 1;
    static constexpr double kHoverAnimDurationMs = 140.0;
    float pillHoverProgress_ = 0.0f;
    float pillHoverStart_ = 0.0f;
    float pillHoverTarget_ = 0.0f;
    ULONGLONG pillAnimStartTick_ = 0;
    bool pillAnimActive_ = false;
    bool animTimerRunning_ = false;
    bool animPeriodActive_ = false;
};

} // namespace cppgui
