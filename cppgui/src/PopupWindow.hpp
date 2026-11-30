#pragma once

#include "Geometry.hpp"
#include "LayeredSurface.hpp"

#include <functional>
#include <optional>
#include <string>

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
    /// Override to render custom content (calendar grid, dates, etc.) inside
    /// contentRect (x=56, y=140, w=380, h=385). Empty by default.
    virtual void PaintContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect);

    /// Override to hit-test interactive items inside contentRect.
    /// Return a non-negative ID if hit, or -1 if nothing inside contentRect was hit.
    virtual int HitTestContent(Gdiplus::Point pt) const;

    /// Optional hook invoked when a HitTestContent() item is clicked.
    virtual void OnContentClick(Gdiplus::Point pt, int itemId);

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

    void PaintCardShadow(Gdiplus::Graphics& g) const;
    void PaintBody(Gdiplus::Graphics& g);
    void PaintHeader(Gdiplus::Graphics& g) const;
    void PaintRings(Gdiplus::Graphics& g) const;
    void PaintCloseButton(Gdiplus::Graphics& g) const;
    void PaintPillButton(Gdiplus::Graphics& g) const;

    PopupConfig config_;
    HWND hwnd_ = nullptr;
    LayeredSurface surface_;

    HitZone hoveredZone_ = HitZone::None;
    HitZone pressedZone_ = HitZone::None;
    bool isPressedInside_ = false;
    bool isDragging_ = false;
    bool isTrackingMouse_ = false;

    POINT dragCursorStart_{};
    POINT dragWindowStart_{};

    // Smooth ~140ms hover interpolation for the yellow pill button.
    static constexpr UINT_PTR kHoverTimerId = 1;
    static constexpr double kHoverAnimDurationMs = 140.0;
    float pillHoverProgress_ = 0.0f;
    float pillHoverStart_ = 0.0f;
    float pillHoverTarget_ = 0.0f;
    ULONGLONG pillAnimStartTick_ = 0;
    bool pillAnimActive_ = false;
};

} // namespace cppgui
