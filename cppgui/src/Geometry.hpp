#pragma once

#include <windows.h>
#include <objidl.h>
#include <gdiplus.h>

#include <algorithm>
#include <cmath>
#include <cstdint>

namespace cppgui {

/// Exact layout metrics for the 492x622 layered popup window.
struct LayoutMetrics {
    static constexpr int kWindowWidth = 492;
    static constexpr int kWindowHeight = 622;

    static constexpr float kPadLeft = 36.0f;
    static constexpr float kPadTop = 46.0f;
    static constexpr float kPadRight = 36.0f;
    static constexpr float kPadBottom = 56.0f;

    static constexpr float kCardWidth = 420.0f;
    static constexpr float kCardHeight = 520.0f;
    static constexpr float kCardRadius = 22.0f;

    static constexpr float kHeaderHeight = 78.0f;
    static constexpr float kBodyHeight = kCardHeight - kHeaderHeight; // 442.0f

    static constexpr int kRingCount = 4;
    static constexpr float kRingInsetX = 70.0f;
    static constexpr float kRingWidth = 13.0f;
    static constexpr float kRingProtrudeTop = 26.0f;
    static constexpr float kRingPenetrate = 19.0f;
    static constexpr float kGrommetRadius = 10.5f;
    static constexpr float kGrommetOuterRadius = 12.0f;

    static constexpr float kCloseSize = 28.0f;
    static constexpr float kCloseMargin = 14.0f;
    static constexpr float kCloseCrossInset = 9.0f;

    static constexpr float kPillWidth = 188.0f;
    static constexpr float kPillHeight = 46.0f;
    static constexpr float kPillRadius = 23.0f;
    static constexpr float kPillPressedOffsetY = 1.5f;

    static Gdiplus::RectF CardRect() {
        return {kPadLeft, kPadTop, kCardWidth, kCardHeight};
    }

    static Gdiplus::RectF HeaderRect() {
        return {kPadLeft, kPadTop, kCardWidth, kHeaderHeight};
    }

    static Gdiplus::RectF BodyRect() {
        return {kPadLeft, kPadTop + kHeaderHeight, kCardWidth, kBodyHeight};
    }

    static Gdiplus::RectF ContentRect() {
        return {56.0f, 140.0f, 380.0f, 385.0f};
    }

    static Gdiplus::RectF CloseRect() {
        const auto header = HeaderRect();
        return {
            header.GetRight() - kCloseMargin - kCloseSize,
            header.Y + kCloseMargin,
            kCloseSize,
            kCloseSize
        };
    }

    static Gdiplus::RectF PillRect(float offsetY = 0.0f) {
        const auto card = CardRect();
        const float centerX = card.X + card.Width * 0.5f;
        return {
            centerX - kPillWidth * 0.5f,
            card.GetBottom() - kPillHeight * 0.5f + offsetY,
            kPillWidth,
            kPillHeight
        };
    }

    static float RingCenterX(int index) {
        const float firstRel = kRingInsetX;
        const float lastRel = kCardWidth - kRingInsetX;
        const float step = (lastRel - firstRel) / static_cast<float>(kRingCount - 1);
        return kPadLeft + firstRel + step * static_cast<float>(index);
    }
};

/// Linearly interpolates two GDI+ ARGB colors by t in [0, 1].
inline Gdiplus::Color LerpColor(const Gdiplus::Color& a, const Gdiplus::Color& b, float t) {
    const float clamped = std::clamp(t, 0.0f, 1.0f);
    auto lerpByte = [clamped](BYTE ca, BYTE cb) -> BYTE {
        const float v = static_cast<float>(ca) + (static_cast<float>(cb) - static_cast<float>(ca)) * clamped;
        return static_cast<BYTE>(std::clamp(std::lround(v), 0L, 255L));
    };
    return Gdiplus::Color(
        lerpByte(a.GetA(), b.GetA()),
        lerpByte(a.GetR(), b.GetR()),
        lerpByte(a.GetG(), b.GetG()),
        lerpByte(a.GetB(), b.GetB())
    );
}

/// Builds a closed path with uniform rounded corners.
inline void AddRoundedRectPath(Gdiplus::GraphicsPath& path, const Gdiplus::RectF& rect, float radius) {
    const float maxR = std::min(rect.Width, rect.Height) * 0.5f;
    const float r = std::clamp(radius, 0.0f, maxR);
    if (r <= 0.001f) {
        path.AddRectangle(rect);
        return;
    }
    const float d = r * 2.0f;
    const float right = rect.GetRight();
    const float bottom = rect.GetBottom();

    path.StartFigure();
    path.AddArc(rect.X, rect.Y, d, d, 180.0f, 90.0f);
    path.AddArc(right - d, rect.Y, d, d, 270.0f, 90.0f);
    path.AddArc(right - d, bottom - d, d, d, 0.0f, 90.0f);
    path.AddArc(rect.X, bottom - d, d, d, 90.0f, 90.0f);
    path.CloseFigure();
}

/// Builds a closed path with rounded top corners and square bottom corners.
inline void AddTopRoundedRectPath(Gdiplus::GraphicsPath& path, const Gdiplus::RectF& rect, float radius) {
    const float r = std::clamp(radius, 0.0f, std::min(rect.Width * 0.5f, rect.Height));
    const float d = r * 2.0f;
    const float right = rect.GetRight();
    const float bottom = rect.GetBottom();

    path.StartFigure();
    path.AddArc(rect.X, rect.Y, d, d, 180.0f, 90.0f);
    path.AddArc(right - d, rect.Y, d, d, 270.0f, 90.0f);
    path.AddLine(right, rect.Y + r, right, bottom);
    path.AddLine(right, bottom, rect.X, bottom);
    path.CloseFigure();
}

/// Builds a closed path with square top corners and rounded bottom corners.
inline void AddBottomRoundedRectPath(Gdiplus::GraphicsPath& path, const Gdiplus::RectF& rect, float radius) {
    const float r = std::clamp(radius, 0.0f, std::min(rect.Width * 0.5f, rect.Height));
    const float d = r * 2.0f;
    const float right = rect.GetRight();
    const float bottom = rect.GetBottom();

    path.StartFigure();
    path.AddLine(rect.X, rect.Y, right, rect.Y);
    path.AddLine(right, rect.Y, right, bottom - r);
    path.AddArc(right - d, bottom - d, d, d, 0.0f, 90.0f);
    path.AddArc(rect.X, bottom - d, d, d, 90.0f, 90.0f);
    path.CloseFigure();
}

/// Builds an open stroke path along the top-left arc, top edge, and top-right arc.
inline void AddTopCurveStrokePath(Gdiplus::GraphicsPath& path, const Gdiplus::RectF& rect, float radius) {
    const float r = std::clamp(radius, 0.0f, std::min(rect.Width * 0.5f, rect.Height));
    const float d = r * 2.0f;
    const float right = rect.GetRight();

    path.StartFigure();
    path.AddArc(rect.X, rect.Y, d, d, 180.0f, 90.0f);
    path.AddArc(right - d, rect.Y, d, d, 270.0f, 90.0f);
}

/// Builds an open stroke path along the right edge, bottom rounded corners, and left edge.
inline void AddSideAndBottomStrokePath(Gdiplus::GraphicsPath& path, const Gdiplus::RectF& rect, float radius) {
    const float r = std::clamp(radius, 0.0f, std::min(rect.Width * 0.5f, rect.Height));
    const float d = r * 2.0f;
    const float right = rect.GetRight();
    const float bottom = rect.GetBottom();

    path.StartFigure();
    path.AddLine(right, rect.Y, right, bottom - r);
    path.AddArc(right - d, bottom - d, d, d, 0.0f, 90.0f);
    path.AddArc(rect.X, bottom - d, d, d, 90.0f, 90.0f);
    path.AddLine(rect.X, bottom - r, rect.X, rect.Y);
}

/// Exact hit-test against a circle bounded by rect.
inline bool HitTestCircle(const Gdiplus::RectF& rect, Gdiplus::Point pt) {
    const float cx = rect.X + rect.Width * 0.5f;
    const float cy = rect.Y + rect.Height * 0.5f;
    const float r = std::min(rect.Width, rect.Height) * 0.5f;
    const float dx = static_cast<float>(pt.X) - cx;
    const float dy = static_cast<float>(pt.Y) - cy;
    return (dx * dx + dy * dy) <= (r * r);
}

/// Exact hit-test against a rounded rectangle (such as the pill button).
inline bool HitTestRoundedRect(const Gdiplus::RectF& rect, float radius, Gdiplus::Point pt) {
    const float px = static_cast<float>(pt.X);
    const float py = static_cast<float>(pt.Y);
    if (px < rect.X || px > rect.GetRight() || py < rect.Y || py > rect.GetBottom()) {
        return false;
    }

    const float r = std::clamp(radius, 0.0f, std::min(rect.Width, rect.Height) * 0.5f);
    const float innerLeft = rect.X + r;
    const float innerRight = rect.GetRight() - r;
    const float innerTop = rect.Y + r;
    const float innerBottom = rect.GetBottom() - r;

    // Inside central horizontal or vertical cross bands.
    if ((px >= innerLeft && px <= innerRight) || (py >= innerTop && py <= innerBottom)) {
        return true;
    }

    const float cx = (px < innerLeft) ? innerLeft : innerRight;
    const float cy = (py < innerTop) ? innerTop : innerBottom;
    const float dx = px - cx;
    const float dy = py - cy;
    return (dx * dx + dy * dy) <= (r * r);
}

/// Exact hit-test against a top-rounded, bottom-square rectangle (the red header band).
inline bool HitTestTopRoundedRect(const Gdiplus::RectF& rect, float radius, Gdiplus::Point pt) {
    const float px = static_cast<float>(pt.X);
    const float py = static_cast<float>(pt.Y);
    if (px < rect.X || px > rect.GetRight() || py < rect.Y || py > rect.GetBottom()) {
        return false;
    }

    const float r = std::clamp(radius, 0.0f, std::min(rect.Width * 0.5f, rect.Height));
    const float innerLeft = rect.X + r;
    const float innerRight = rect.GetRight() - r;
    const float innerTop = rect.Y + r;

    if (py >= innerTop || (px >= innerLeft && px <= innerRight)) {
        return true;
    }

    const float cx = (px < innerLeft) ? innerLeft : innerRight;
    const float dx = px - cx;
    const float dy = py - innerTop;
    return (dx * dx + dy * dy) <= (r * r);
}

} // namespace cppgui
