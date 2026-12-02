#include "PopupWindow.hpp"
#include "resource.h"

#include <mmsystem.h>
#include <windowsx.h>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <utility>

namespace cppgui {

namespace {

constexpr wchar_t kWindowClassName[] = L"CppGuiLayeredPopupClass";
constexpr float kPillSpritePadX = 16.0f;
constexpr float kPillSpritePadY = 8.0f;
constexpr int kPillSpriteW = 220;
constexpr int kPillSpriteH = 76;

std::unique_ptr<Gdiplus::Bitmap> BuildPillShadowSprite(bool pressed) {
    auto bmp = std::make_unique<Gdiplus::Bitmap>(kPillSpriteW, kPillSpriteH, PixelFormat32bppPARGB);
    if (!bmp || bmp->GetLastStatus() != Gdiplus::Ok) {
        return nullptr;
    }
    bmp->SetResolution(96.0f, 96.0f);

    std::unique_ptr<Gdiplus::Graphics> sg(Gdiplus::Graphics::FromImage(bmp.get()));
    if (!sg || sg->GetLastStatus() != Gdiplus::Ok) {
        return nullptr;
    }
    sg->Clear(Gdiplus::Color(0, 0, 0, 0));
    sg->SetSmoothingMode(Gdiplus::SmoothingModeAntiAlias);
    sg->SetCompositingMode(Gdiplus::CompositingModeSourceOver);
    sg->SetCompositingQuality(Gdiplus::CompositingQualityHighSpeed);

    const int layers = pressed ? 8 : 13;
    const float maxSpread = pressed ? 7.0f : 13.0f;
    const float shadowOffsetY = pressed ? 3.0f : 7.0f;
    const float baseAlpha = pressed ? 24.0f : 28.0f;
    const Gdiplus::RectF baseRect(
        kPillSpritePadX,
        kPillSpritePadY,
        LayoutMetrics::kPillWidth,
        LayoutMetrics::kPillHeight
    );

    Gdiplus::GraphicsPath shadowPath;
    Gdiplus::SolidBrush shadowBrush(Gdiplus::Color(0, 0, 0, 0));
    for (int i = layers; i >= 1; --i) {
        const float ratio = static_cast<float>(i) / static_cast<float>(layers);
        const float spread = maxSpread * ratio;
        const float oneMinus = 1.0f - ratio;
        const BYTE alpha = static_cast<BYTE>(std::clamp(std::lround(oneMinus * oneMinus * baseAlpha), 0L, 255L));
        if (alpha == 0) {
            continue;
        }

        const Gdiplus::RectF shadowRect(
            baseRect.X - 0.75f * spread,
            baseRect.Y - 0.35f * spread + shadowOffsetY,
            baseRect.Width + 1.50f * spread,
            baseRect.Height + 1.35f * spread
        );
        shadowPath.Reset();
        AddRoundedRectPath(shadowPath, shadowRect, shadowRect.Height * 0.5f);
        shadowBrush.SetColor(Gdiplus::Color(alpha, 0, 0, 0));
        sg->FillPath(&shadowBrush, &shadowPath);
    }

    sg->Flush(Gdiplus::FlushIntentionSync);
    return bmp;
}

ATOM EnsureWindowClassRegistered(HINSTANCE instance, WNDPROC wndProc) {
    WNDCLASSEXW existing{};
    if (GetClassInfoExW(instance, kWindowClassName, &existing)) {
        return 1;
    }

    WNDCLASSEXW wc{};
    wc.cbSize = sizeof(wc);
    wc.style = CS_HREDRAW | CS_VREDRAW;
    wc.lpfnWndProc = wndProc;
    wc.hInstance = instance;
    wc.hIcon = static_cast<HICON>(LoadImageW(
        instance,
        MAKEINTRESOURCEW(IDI_CPPGUI_ICON),
        IMAGE_ICON,
        GetSystemMetrics(SM_CXICON),
        GetSystemMetrics(SM_CYICON),
        LR_DEFAULTCOLOR
    ));
    wc.hIconSm = static_cast<HICON>(LoadImageW(
        instance,
        MAKEINTRESOURCEW(IDI_CPPGUI_ICON),
        IMAGE_ICON,
        GetSystemMetrics(SM_CXSMICON),
        GetSystemMetrics(SM_CYSMICON),
        LR_DEFAULTCOLOR
    ));
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    wc.lpszClassName = kWindowClassName;
    return RegisterClassExW(&wc);
}

POINT ComputeCenteredWorkAreaPosition(int width, int height) {
    RECT workArea{};
    if (!SystemParametersInfoW(SPI_GETWORKAREA, 0, &workArea, 0)) {
        workArea = {0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN)};
    }
    const int x = workArea.left + ((workArea.right - workArea.left) - width) / 2;
    const int y = workArea.top + ((workArea.bottom - workArea.top) - height) / 2;
    return {x, y};
}

} // namespace

PopupWindow::PopupWindow(PopupConfig config)
    : config_(std::move(config)) {}

PopupWindow::~PopupWindow() {
    if (hwnd_) {
        DestroyWindow(hwnd_);
        hwnd_ = nullptr;
    }
    if (animPeriodActive_) {
        timeEndPeriod(1);
        animPeriodActive_ = false;
    }
    DestroyCachedResources();
    surface_.Destroy();
}

bool PopupWindow::Create(HINSTANCE instance, int cmdShow) {
    if (!EnsureWindowClassRegistered(instance, &PopupWindow::WindowProc)) {
        return false;
    }

    if (!surface_.Create(LayoutMetrics::kWindowWidth, LayoutMetrics::kWindowHeight)) {
        return false;
    }

    instance_ = instance;

    const POINT pos = config_.initialPosition.value_or(
        ComputeCenteredWorkAreaPosition(LayoutMetrics::kWindowWidth, LayoutMetrics::kWindowHeight)
    );

    hwnd_ = CreateWindowExW(
        WS_EX_LAYERED,
        kWindowClassName,
        config_.windowTitle.c_str(),
        WS_POPUP,
        pos.x,
        pos.y,
        LayoutMetrics::kWindowWidth,
        LayoutMetrics::kWindowHeight,
        nullptr,
        nullptr,
        instance,
        this
    );

    if (!hwnd_) {
        surface_.Destroy();
        instance_ = nullptr;
        return false;
    }

    OnWindowCreated();

    // Present the initial transparent layered frame before showing to avoid flicker.
    RenderAndPresent(&pos);
    Show(cmdShow);
    return true;
}

void PopupWindow::Show(int cmdShow) {
    if (hwnd_) {
        ShowWindow(hwnd_, cmdShow);
        if (cmdShow != SW_HIDE) {
            SetForegroundWindow(hwnd_);
            SetFocus(hwnd_);
        }
    }
}

void PopupWindow::Close() {
    if (hwnd_) {
        DestroyWindow(hwnd_);
    }
}

void PopupWindow::Invalidate() {
    if (!hwnd_) {
        return;
    }
    dirty_ = true;
    if (!suppressImmediatePresent_) {
        RenderAndPresent();
    }
}

void PopupWindow::InvalidateStaticLayer() {
    staticLayerValid_ = false;
}

void PopupWindow::SetPillLabel(std::wstring label) {
    config_.pillLabel = std::move(label);
    Invalidate();
}

void PopupWindow::OnWindowCreated() {}

void PopupWindow::OnWindowDestroy() {}

void PopupWindow::PaintStaticBodyContent(Gdiplus::Graphics& /*graphics*/, Gdiplus::RectF /*contentRect*/) {}

void PopupWindow::PaintHeaderContent(Gdiplus::Graphics& /*graphics*/, Gdiplus::RectF /*headerRect*/) {}

void PopupWindow::PaintContent(Gdiplus::Graphics& /*graphics*/, Gdiplus::RectF /*contentRect*/) {
    // Intentionally empty by default; override to render calendar grids, dates, or cells.
}

int PopupWindow::HitTestHeader(Gdiplus::Point /*pt*/) const {
    return -1;
}

int PopupWindow::HitTestContent(Gdiplus::Point /*pt*/) const {
    return -1;
}

void PopupWindow::OnContentClick(Gdiplus::Point /*pt*/, int /*itemId*/) {}

void PopupWindow::OnPillClick() {
    if (config_.onPillClick) {
        config_.onPillClick();
    }
}

bool PopupWindow::OnAnimationActive() const {
    return false;
}

bool PopupWindow::OnAnimationTick(ULONGLONG /*nowTick*/) {
    return false;
}

void PopupWindow::SyncAnimationTimer() {
    const bool needAnim = (hwnd_ != nullptr) && (pillAnimActive_ || OnAnimationActive());
    if (needAnim && !animTimerRunning_) {
        if (!animPeriodActive_) {
            timeBeginPeriod(1);
            animPeriodActive_ = true;
        }
        SetTimer(hwnd_, kAnimTimerId, 16, nullptr);
        animTimerRunning_ = true;
    } else if (!needAnim) {
        if (animTimerRunning_ && hwnd_) {
            KillTimer(hwnd_, kAnimTimerId);
        }
        animTimerRunning_ = false;
        if (animPeriodActive_) {
            timeEndPeriod(1);
            animPeriodActive_ = false;
        }
    }
}

bool PopupWindow::HasQueuedNavKey() const {
    if (!hwnd_) {
        return false;
    }
    MSG nextMsg{};
    if (!PeekMessageW(&nextMsg, hwnd_, WM_KEYDOWN, WM_KEYDOWN, PM_NOREMOVE)) {
        return false;
    }
    return nextMsg.wParam == VK_LEFT || nextMsg.wParam == VK_RIGHT ||
           nextMsg.wParam == VK_UP || nextMsg.wParam == VK_DOWN;
}

bool PopupWindow::OnKeyDown(WPARAM virtualKey, LPARAM /*lParam*/) {
    if (virtualKey == VK_ESCAPE) {
        Close();
        return true;
    }
    return false;
}

LRESULT CALLBACK PopupWindow::WindowProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    PopupWindow* self = nullptr;
    if (msg == WM_NCCREATE) {
        const auto* cs = reinterpret_cast<const CREATESTRUCTW*>(lParam);
        self = static_cast<PopupWindow*>(cs->lpCreateParams);
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(self));
        self->hwnd_ = hwnd;
    } else {
        self = reinterpret_cast<PopupWindow*>(GetWindowLongPtrW(hwnd, GWLP_USERDATA));
    }

    if (self) {
        return self->HandleMessage(msg, wParam, lParam);
    }
    return DefWindowProcW(hwnd, msg, wParam, lParam);
}

LRESULT PopupWindow::HandleMessage(UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_MOUSEMOVE: {
            const Gdiplus::Point pt(GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam));
            OnMouseMove(pt);
            return 0;
        }

        case WM_MOUSELEAVE:
            OnMouseLeave();
            return 0;

        case WM_LBUTTONDOWN: {
            const Gdiplus::Point pt(GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam));
            OnLButtonDown(pt);
            return 0;
        }

        case WM_LBUTTONUP: {
            const Gdiplus::Point pt(GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam));
            OnLButtonUp(pt);
            return 0;
        }

        case WM_CAPTURECHANGED:
            OnCaptureChanged();
            return 0;

        case WM_TIMER:
            OnTimer(static_cast<UINT_PTR>(wParam));
            return 0;

        case WM_KEYDOWN:
            if (OnKeyDown(wParam, lParam)) {
                return 0;
            }
            break;

        case WM_SETCURSOR:
            if (LOWORD(lParam) == HTCLIENT) {
                POINT cursorScreen{};
                GetCursorPos(&cursorScreen);
                ScreenToClient(hwnd_, &cursorScreen);
                const HitZone zone = HitTest(Gdiplus::Point(cursorScreen.x, cursorScreen.y));
                const LPCWSTR cursorId = (zone == HitZone::CloseButton ||
                                          zone == HitZone::PillButton ||
                                          zone == HitZone::Content)
                    ? IDC_HAND
                    : IDC_ARROW;
                SetCursor(LoadCursorW(nullptr, cursorId));
                return TRUE;
            }
            break;

        case WM_ERASEBKGND:
            return 1;

        case WM_DESTROY: {
            if (animTimerRunning_) {
                KillTimer(hwnd_, kAnimTimerId);
                animTimerRunning_ = false;
            }
            pillAnimActive_ = false;
            OnWindowDestroy();
            if (animPeriodActive_) {
                timeEndPeriod(1);
                animPeriodActive_ = false;
            }
            DestroyCachedResources();
            surface_.Destroy();
            hwnd_ = nullptr;
            if (config_.onClose) {
                config_.onClose();
            }
            if (config_.quitOnDestroy) {
                PostQuitMessage(0);
            }
            return 0;
        }

        default:
            break;
    }

    return DefWindowProcW(hwnd_, msg, wParam, lParam);
}

PopupWindow::HitZone PopupWindow::HitTest(Gdiplus::Point pt, int* outContentId) const {
    if (outContentId) {
        *outContentId = -1;
    }

    // Check close button first (sits inside the header band).
    if (HitTestCircle(LayoutMetrics::CloseRect(), pt)) {
        return HitZone::CloseButton;
    }

    // Check bottom pill button using its resting/current capsule geometry (excludes drop shadow).
    const float pillOffsetY = (pressedZone_ == HitZone::PillButton && isPressedInside_)
        ? LayoutMetrics::kPillPressedOffsetY
        : 0.0f;
    if (HitTestRoundedRect(LayoutMetrics::PillRect(pillOffsetY), LayoutMetrics::kPillRadius, pt)) {
        return HitZone::PillButton;
    }

    // Check red header interactive controls first, then fallback to header drag region.
    if (HitTestTopRoundedRect(LayoutMetrics::HeaderRect(), LayoutMetrics::kCardRadius, pt)) {
        const int headerItemId = HitTestHeader(pt);
        if (headerItemId >= 0) {
            if (outContentId) {
                *outContentId = headerItemId;
            }
            return HitZone::Content;
        }
        return HitZone::HeaderDrag;
    }

    // Check optional custom content hook inside contentRect.
    const auto contentRect = LayoutMetrics::ContentRect();
    if (static_cast<float>(pt.X) >= contentRect.X &&
        static_cast<float>(pt.X) <= contentRect.GetRight() &&
        static_cast<float>(pt.Y) >= contentRect.Y &&
        static_cast<float>(pt.Y) <= contentRect.GetBottom()) {
        const int contentId = HitTestContent(pt);
        if (contentId >= 0) {
            if (outContentId) {
                *outContentId = contentId;
            }
            return HitZone::Content;
        }
    }

    return HitZone::None;
}

void PopupWindow::OnMouseMove(Gdiplus::Point pt) {
    if (!isTrackingMouse_) {
        TRACKMOUSEEVENT tme{};
        tme.cbSize = sizeof(tme);
        tme.dwFlags = TME_LEAVE;
        tme.hwndTrack = hwnd_;
        if (TrackMouseEvent(&tme)) {
            isTrackingMouse_ = true;
        }
    }

    if (isDragging_) {
        POINT cursorScreen{};
        GetCursorPos(&cursorScreen);
        const int newX = dragWindowStart_.x + (cursorScreen.x - dragCursorStart_.x);
        const int newY = dragWindowStart_.y + (cursorScreen.y - dragCursorStart_.y);
        SetWindowPos(hwnd_, nullptr, newX, newY, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        return;
    }

    int hitId = -1;
    const HitZone hit = HitTest(pt, &hitId);

    if (pressedZone_ != HitZone::None) {
        const bool inside = (hit == pressedZone_) &&
            (pressedZone_ != HitZone::Content || hitId == pressedItemId_);
        if (inside != isPressedInside_) {
            isPressedInside_ = inside;
            RenderAndPresent();
        }
        return;
    }

    const int nextHoverId = (hit == HitZone::Content) ? hitId : -1;
    if (hit != hoveredZone_ || nextHoverId != hoveredItemId_) {
        const HitZone prevHover = hoveredZone_;
        const int prevHoverId = hoveredItemId_;
        hoveredZone_ = hit;
        hoveredItemId_ = nextHoverId;
        UpdatePillAnimation(hoveredZone_ == HitZone::PillButton);
        if (prevHover == HitZone::CloseButton || hoveredZone_ == HitZone::CloseButton ||
            prevHover == HitZone::PillButton || hoveredZone_ == HitZone::PillButton ||
            prevHoverId != hoveredItemId_) {
            MSG nextMove{};
            if (!PeekMessageW(&nextMove, hwnd_, WM_MOUSEMOVE, WM_MOUSEMOVE, PM_NOREMOVE)) {
                RenderAndPresent();
            }
        }
    }
}

void PopupWindow::OnMouseLeave() {
    isTrackingMouse_ = false;
    if (pressedZone_ == HitZone::None && (hoveredZone_ != HitZone::None || hoveredItemId_ != -1)) {
        const HitZone prevHover = hoveredZone_;
        const int prevHoverId = hoveredItemId_;
        hoveredZone_ = HitZone::None;
        hoveredItemId_ = -1;
        UpdatePillAnimation(false);
        if (prevHover == HitZone::CloseButton || prevHover == HitZone::PillButton || prevHoverId != -1) {
            RenderAndPresent();
        }
    }
}

void PopupWindow::OnLButtonDown(Gdiplus::Point pt) {
    int contentId = -1;
    const HitZone hit = HitTest(pt, &contentId);

    if (hit == HitZone::CloseButton || hit == HitZone::PillButton || hit == HitZone::Content) {
        pressedZone_ = hit;
        pressedItemId_ = (hit == HitZone::Content) ? contentId : -1;
        isPressedInside_ = true;
        hoveredZone_ = hit;
        hoveredItemId_ = pressedItemId_;
        SetCapture(hwnd_);
        RenderAndPresent();
        return;
    }

    if (hit == HitZone::HeaderDrag) {
        isDragging_ = true;
        GetCursorPos(&dragCursorStart_);
        RECT wr{};
        GetWindowRect(hwnd_, &wr);
        dragWindowStart_ = {wr.left, wr.top};
        SetCapture(hwnd_);
        return;
    }
}

void PopupWindow::OnLButtonUp(Gdiplus::Point pt) {
    if (isDragging_) {
        isDragging_ = false;
        if (GetCapture() == hwnd_) {
            ReleaseCapture();
        }
        return;
    }

    if (pressedZone_ != HitZone::None) {
        const HitZone releasedFrom = pressedZone_;
        const int releasedItemId = pressedItemId_;
        int hitId = -1;
        const HitZone hit = HitTest(pt, &hitId);
        const bool fireClick = (hit == releasedFrom) &&
            (releasedFrom != HitZone::Content || hitId == releasedItemId);

        pressedZone_ = HitZone::None;
        pressedItemId_ = -1;
        isPressedInside_ = false;
        if (GetCapture() == hwnd_) {
            ReleaseCapture();
        }

        hoveredZone_ = hit;
        hoveredItemId_ = (hit == HitZone::Content) ? hitId : -1;
        UpdatePillAnimation(hoveredZone_ == HitZone::PillButton);

        if (fireClick) {
            if (releasedFrom == HitZone::CloseButton) {
                Close();
                return;
            }
            suppressImmediatePresent_ = true;
            dirty_ = false;
            if (releasedFrom == HitZone::PillButton) {
                OnPillClick();
            } else if (releasedFrom == HitZone::Content && releasedItemId >= 0) {
                OnContentClick(pt, releasedItemId);
            }
            suppressImmediatePresent_ = false;
        }

        if (hwnd_) {
            RenderAndPresent();
        }
    }
}

void PopupWindow::OnCaptureChanged() {
    const bool needsRedraw = (pressedZone_ != HitZone::None && isPressedInside_);
    isDragging_ = false;
    pressedZone_ = HitZone::None;
    pressedItemId_ = -1;
    isPressedInside_ = false;
    if (needsRedraw && hwnd_) {
        RenderAndPresent();
    }
}

void PopupWindow::UpdatePillAnimation(bool targetHovered) {
    const float target = targetHovered ? 1.0f : 0.0f;
    if (std::abs(pillHoverTarget_ - target) < 0.001f && (pillAnimActive_ || std::abs(pillHoverProgress_ - target) < 0.001f)) {
        return;
    }

    pillHoverStart_ = pillHoverProgress_;
    pillHoverTarget_ = target;
    pillAnimStartTick_ = GetTickCount64();

    if (!pillAnimActive_ && hwnd_) {
        pillAnimActive_ = true;
        SyncAnimationTimer();
    }
}

void PopupWindow::OnTimer(UINT_PTR timerId) {
    if (timerId != kAnimTimerId) {
        return;
    }

    const ULONGLONG nowTick = GetTickCount64();
    bool needsRender = false;

    if (pillAnimActive_) {
        const double elapsed = static_cast<double>(nowTick - pillAnimStartTick_);
        const double t = std::clamp(elapsed / kHoverAnimDurationMs, 0.0, 1.0);
        // Smooth ease-out cubic for crisp ~140ms hover transition.
        const double eased = 1.0 - std::pow(1.0 - t, 3.0);
        pillHoverProgress_ = pillHoverStart_ + (pillHoverTarget_ - pillHoverStart_) * static_cast<float>(eased);

        if (t >= 1.0) {
            pillHoverProgress_ = pillHoverTarget_;
            pillAnimActive_ = false;
        }
        needsRender = true;
    }

    if (OnAnimationTick(nowTick)) {
        needsRender = true;
    }

    SyncAnimationTimer();

    if (needsRender) {
        RenderAndPresent();
    }
}

void PopupWindow::EnsureCachedResources() {
    if (pillTextBrush_) {
        return;
    }

    pillSemiboldFamily_ = std::make_unique<Gdiplus::FontFamily>(L"Segoe UI Semibold");
    pillFallbackFamily_ = std::make_unique<Gdiplus::FontFamily>(L"Segoe UI");
    if (pillSemiboldFamily_ && pillSemiboldFamily_->GetLastStatus() == Gdiplus::Ok) {
        pillFont_ = std::make_unique<Gdiplus::Font>(
            pillSemiboldFamily_.get(), 11.0f, Gdiplus::FontStyleRegular, Gdiplus::UnitPoint);
    } else if (pillFallbackFamily_ && pillFallbackFamily_->GetLastStatus() == Gdiplus::Ok) {
        pillFont_ = std::make_unique<Gdiplus::Font>(
            pillFallbackFamily_.get(), 11.0f, Gdiplus::FontStyleBold, Gdiplus::UnitPoint);
    }

    pillStringFormat_ = std::make_unique<Gdiplus::StringFormat>();
    pillStringFormat_->SetAlignment(Gdiplus::StringAlignmentCenter);
    pillStringFormat_->SetLineAlignment(Gdiplus::StringAlignmentCenter);
    pillStringFormat_->SetFormatFlags(Gdiplus::StringFormatFlagsNoWrap);

    pillTextBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 0x1F, 0x15, 0x00));

    bodyClipPath_ = std::make_unique<Gdiplus::GraphicsPath>();
    AddBottomRoundedRectPath(*bodyClipPath_, LayoutMetrics::BodyRect(), LayoutMetrics::kCardRadius);

    headerClipPath_ = std::make_unique<Gdiplus::GraphicsPath>();
    AddTopRoundedRectPath(*headerClipPath_, LayoutMetrics::HeaderRect(), LayoutMetrics::kCardRadius);

    reusablePath_ = std::make_unique<Gdiplus::GraphicsPath>();
    reusableBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 255, 255, 255));
    reusablePen_ = std::make_unique<Gdiplus::Pen>(Gdiplus::Color(255, 255, 255, 255), 1.0f);

    pillShadowNormal_ = BuildPillShadowSprite(false);
    pillShadowPressed_ = BuildPillShadowSprite(true);
}

void PopupWindow::DestroyCachedResources() {
    staticLayerBits_.clear();
    staticLayerValid_ = false;

    pillShadowNormal_.reset();
    pillShadowPressed_.reset();
    pillFont_.reset();
    pillSemiboldFamily_.reset();
    pillFallbackFamily_.reset();
    pillStringFormat_.reset();
    pillTextBrush_.reset();
    bodyClipPath_.reset();
    headerClipPath_.reset();
    reusablePath_.reset();
    reusableBrush_.reset();
    reusablePen_.reset();
}

void PopupWindow::EnsureStaticLayer() {
    EnsureCachedResources();
    if (staticLayerValid_ && staticLayerBits_.size() == surface_.ByteSize()) {
        return;
    }

    Gdiplus::Graphics* g = surface_.ClearAndGetGraphics();
    if (!g || surface_.ByteSize() == 0) {
        return;
    }

    PaintCardShadow(*g);
    PaintBodyStatic(*g);
    PaintHeaderStatic(*g);
    PaintRings(*g);
    surface_.FlushGraphics(Gdiplus::FlushIntentionSync);

    staticLayerBits_.resize(surface_.ByteSize());
    std::memcpy(staticLayerBits_.data(), surface_.Bits(), surface_.ByteSize());
    staticLayerValid_ = true;
}

void PopupWindow::RenderAndPresent(const POINT* dstPos) {
    if (!hwnd_) {
        return;
    }
    dirty_ = false;

    EnsureStaticLayer();

    Gdiplus::Graphics* g = staticLayerValid_
        ? surface_.CopyStaticAndGetGraphics(staticLayerBits_.data(), staticLayerBits_.size())
        : surface_.ClearAndGetGraphics();
    if (!g) {
        return;
    }

    if (bodyClipPath_) {
        const Gdiplus::GraphicsState saved = g->Save();
        g->SetClip(bodyClipPath_.get());
        PaintContent(*g, LayoutMetrics::ContentRect());
        g->Restore(saved);
    }

    if (headerClipPath_) {
        const Gdiplus::GraphicsState saved = g->Save();
        g->SetClip(headerClipPath_.get());
        PaintHeaderContent(*g, LayoutMetrics::HeaderRect());
        g->Restore(saved);
    }

    PaintCloseButton(*g);
    PaintPillButton(*g);

    surface_.FlushGraphics(Gdiplus::FlushIntentionSync);
    surface_.Present(hwnd_, dstPos);
}

void PopupWindow::PaintCardShadow(Gdiplus::Graphics& g) const {
    const auto card = LayoutMetrics::CardRect();
    constexpr int kLayers = 18;
    constexpr float kMaxSpread = 24.0f;
    constexpr float kOffsetY = 10.0f;

    for (int i = kLayers; i >= 1; --i) {
        const float ratio = static_cast<float>(i) / static_cast<float>(kLayers);
        const float spread = kMaxSpread * ratio;
        const float oneMinus = 1.0f - ratio;
        const BYTE alpha = static_cast<BYTE>(std::clamp(std::lround(oneMinus * oneMinus * 26.0f), 0L, 255L));
        if (alpha == 0) {
            continue;
        }

        const Gdiplus::RectF rect(
            card.X - 0.85f * spread,
            card.Y - 0.45f * spread + kOffsetY,
            card.Width + 1.70f * spread,
            card.Height + 1.45f * spread
        );
        const float radius = LayoutMetrics::kCardRadius + 0.45f * spread;

        Gdiplus::GraphicsPath path;
        AddRoundedRectPath(path, rect, radius);
        Gdiplus::SolidBrush brush(Gdiplus::Color(alpha, 0, 0, 0));
        g.FillPath(&brush, &path);
    }
}

void PopupWindow::PaintBodyStatic(Gdiplus::Graphics& g) {
    const auto body = LayoutMetrics::BodyRect();

    Gdiplus::GraphicsPath bodyPath;
    AddBottomRoundedRectPath(bodyPath, body, LayoutMetrics::kCardRadius);

    // Vertical linear gradient: #131418 (top) -> #0B0C0F (bottom).
    Gdiplus::LinearGradientBrush bgBrush(
        Gdiplus::PointF(0.0f, body.Y),
        Gdiplus::PointF(0.0f, body.GetBottom()),
        Gdiplus::Color(255, 0x13, 0x14, 0x18),
        Gdiplus::Color(255, 0x0B, 0x0C, 0x0F)
    );
    bgBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
    g.FillPath(&bgBrush, &bodyPath);

    // 1px subtle top seam highlight at y = 124.5 with RGBA(255, 255, 255, 14).
    Gdiplus::Pen topSeamPen(Gdiplus::Color(14, 255, 255, 255), 1.0f);
    g.DrawLine(&topSeamPen, body.X + 0.6f, body.Y + 0.5f, body.GetRight() - 0.6f, body.Y + 0.5f);

    // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset).
    const Gdiplus::RectF borderRect(
        body.X + 0.6f,
        body.Y,
        body.Width - 1.2f,
        body.Height - 0.6f
    );
    Gdiplus::GraphicsPath borderPath;
    AddSideAndBottomStrokePath(borderPath, borderRect, LayoutMetrics::kCardRadius - 0.6f);
    Gdiplus::Pen borderPen(Gdiplus::Color(20, 255, 255, 255), 1.0f);
    g.DrawPath(&borderPen, &borderPath);

    const Gdiplus::GraphicsState saved = g.Save();
    g.SetClip(&bodyPath);
    PaintStaticBodyContent(g, LayoutMetrics::ContentRect());
    g.Restore(saved);
}

void PopupWindow::PaintHeaderStatic(Gdiplus::Graphics& g) const {
    const auto header = LayoutMetrics::HeaderRect();

    Gdiplus::GraphicsPath headerPath;
    AddTopRoundedRectPath(headerPath, header, LayoutMetrics::kCardRadius);

    // Vertical linear gradient: 0.00 #E53935, 0.55 #C92320, 1.00 #9B1513.
    Gdiplus::LinearGradientBrush gradBrush(
        Gdiplus::PointF(0.0f, header.Y),
        Gdiplus::PointF(0.0f, header.GetBottom()),
        Gdiplus::Color(255, 0xE5, 0x39, 0x35),
        Gdiplus::Color(255, 0x9B, 0x15, 0x13)
    );
    const Gdiplus::Color colors[3] = {
        Gdiplus::Color(255, 0xE5, 0x39, 0x35),
        Gdiplus::Color(255, 0xC9, 0x23, 0x20),
        Gdiplus::Color(255, 0x9B, 0x15, 0x13)
    };
    const Gdiplus::REAL positions[3] = {0.0f, 0.55f, 1.0f};
    gradBrush.SetInterpolationColors(colors, positions, 3);
    gradBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
    g.FillPath(&gradBrush, &headerPath);

    // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke).
    const Gdiplus::RectF glossRect(
        header.X + 0.75f,
        header.Y + 0.75f,
        header.Width - 1.5f,
        header.Height - 0.75f
    );
    Gdiplus::GraphicsPath glossPath;
    AddTopCurveStrokePath(glossPath, glossRect, LayoutMetrics::kCardRadius - 0.75f);
    Gdiplus::Pen glossPen(Gdiplus::Color(62, 255, 255, 255), 1.3f);
    glossPen.SetStartCap(Gdiplus::LineCapRound);
    glossPen.SetEndCap(Gdiplus::LineCapRound);
    g.DrawPath(&glossPen, &glossPath);

    // Bottom divider seam at y = 123.5 (1.2px stroke) in RGBA(0, 0, 0, 165).
    Gdiplus::Pen seamPen(Gdiplus::Color(165, 0, 0, 0), 1.2f);
    g.DrawLine(&seamPen, header.X, header.GetBottom() - 0.5f, header.GetRight(), header.GetBottom() - 0.5f);
}

void PopupWindow::PaintRings(Gdiplus::Graphics& g) const {
    const auto card = LayoutMetrics::CardRect();
    const float ringTop = card.Y - LayoutMetrics::kRingProtrudeTop;   // 20.0
    const float grommetY = card.Y + LayoutMetrics::kRingPenetrate;    // 65.0
    const float ringBottom = grommetY + 2.5f;                         // 67.5

    for (int i = 0; i < LayoutMetrics::kRingCount; ++i) {
        const float cx = LayoutMetrics::RingCenterX(i);

        // 1. Cast shadow onto header: capsule (cx - 8.5, cardTop + 1.0, 18.0, 24.0).
        {
            const Gdiplus::RectF shadowRect(cx - 8.5f, card.Y + 1.0f, 18.0f, 24.0f);
            Gdiplus::GraphicsPath shadowPath;
            AddRoundedRectPath(shadowPath, shadowRect, 9.0f);
            Gdiplus::SolidBrush shadowBrush(Gdiplus::Color(55, 0, 0, 0));
            g.FillPath(&shadowBrush, &shadowPath);
        }

        // 2. Grommet outer recessed rim: circle at (cx, grommetY), r = 12.0.
        {
            const float r = LayoutMetrics::kGrommetOuterRadius;
            const Gdiplus::RectF rimRect(cx - r, grommetY - r, r * 2.0f, r * 2.0f);
            Gdiplus::LinearGradientBrush rimBrush(
                Gdiplus::PointF(0.0f, rimRect.Y),
                Gdiplus::PointF(0.0f, rimRect.GetBottom()),
                Gdiplus::Color(110, 0, 0, 0),
                Gdiplus::Color(42, 255, 140, 140)
            );
            rimBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
            g.FillEllipse(&rimBrush, rimRect);
        }

        // 3. Dark hole interior: circle at (cx, grommetY), r = 10.5, radial center (cx, grommetY + 1.5).
        // Note: GDI+ PathGradientBrush positions map 0.0 -> boundary and 1.0 -> center.
        {
            const float r = LayoutMetrics::kGrommetRadius;
            const Gdiplus::RectF holeRect(cx - r, grommetY - r, r * 2.0f, r * 2.0f);
            Gdiplus::GraphicsPath holePath;
            holePath.AddEllipse(holeRect);

            Gdiplus::PathGradientBrush holeBrush(&holePath);
            holeBrush.SetCenterPoint(Gdiplus::PointF(cx, grommetY + 1.5f));
            const Gdiplus::Color colors[3] = {
                Gdiplus::Color(255, 0x29, 0x07, 0x08), // 1.0 outer edge
                Gdiplus::Color(255, 0x10, 0x05, 0x06), // 0.75 mid
                Gdiplus::Color(255, 0x07, 0x02, 0x03)  // 0.0 center
            };
            Gdiplus::REAL positions[3] = {0.0f, 0.25f, 1.0f};
            holeBrush.SetInterpolationColors(colors, positions, 3);
            g.FillPath(&holeBrush, &holePath);
        }

        // 4. Vertical metallic ring capsule.
        {
            const float ringLeft = cx - LayoutMetrics::kRingWidth * 0.5f;
            const Gdiplus::RectF ringRect(
                ringLeft,
                ringTop,
                LayoutMetrics::kRingWidth,
                ringBottom - ringTop
            );
            const float capsuleRadius = LayoutMetrics::kRingWidth * 0.5f;

            Gdiplus::GraphicsPath ringPath;
            AddRoundedRectPath(ringPath, ringRect, capsuleRadius);

            // Horizontal cylindrical gradient.
            Gdiplus::LinearGradientBrush cylBrush(
                Gdiplus::PointF(ringLeft, 0.0f),
                Gdiplus::PointF(ringLeft + LayoutMetrics::kRingWidth, 0.0f),
                Gdiplus::Color(255, 0x57, 0x5D, 0x66),
                Gdiplus::Color(255, 0x3B, 0x40, 0x48)
            );
            const Gdiplus::Color cylColors[6] = {
                Gdiplus::Color(255, 0x57, 0x5D, 0x66),
                Gdiplus::Color(255, 0xBD, 0xC5, 0xCE),
                Gdiplus::Color(255, 0xF4, 0xF7, 0xFA),
                Gdiplus::Color(255, 0x9A, 0xA2, 0xAC),
                Gdiplus::Color(255, 0x67, 0x6E, 0x78),
                Gdiplus::Color(255, 0x3B, 0x40, 0x48)
            };
            const Gdiplus::REAL cylPositions[6] = {0.00f, 0.18f, 0.36f, 0.56f, 0.82f, 1.00f};
            cylBrush.SetInterpolationColors(cylColors, cylPositions, 6);
            cylBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
            g.FillPath(&cylBrush, &ringPath);

            // Vertical depth overlay.
            Gdiplus::LinearGradientBrush depthBrush(
                Gdiplus::PointF(0.0f, ringTop),
                Gdiplus::PointF(0.0f, ringBottom),
                Gdiplus::Color(65, 255, 255, 255),
                Gdiplus::Color(125, 0, 0, 0)
            );
            const Gdiplus::Color depthColors[4] = {
                Gdiplus::Color(65, 255, 255, 255),
                Gdiplus::Color(10, 255, 255, 255),
                Gdiplus::Color(10, 0, 0, 0),
                Gdiplus::Color(125, 0, 0, 0)
            };
            const Gdiplus::REAL depthPositions[4] = {0.00f, 0.22f, 0.72f, 1.00f};
            depthBrush.SetInterpolationColors(depthColors, depthPositions, 4);
            depthBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
            g.FillPath(&depthBrush, &ringPath);

            // Specular highlight line clipped inside capsule.
            {
                const Gdiplus::GraphicsState saved = g.Save();
                g.SetClip(&ringPath);

                const float specX = ringLeft + LayoutMetrics::kRingWidth * 0.34f;
                const float specY0 = ringTop + 3.5f;
                const float specY1 = ringBottom - 4.0f;

                Gdiplus::LinearGradientBrush specBrush(
                    Gdiplus::PointF(0.0f, specY0),
                    Gdiplus::PointF(0.0f, specY1),
                    Gdiplus::Color(200, 255, 255, 255),
                    Gdiplus::Color(20, 255, 255, 255)
                );
                const Gdiplus::Color specColors[3] = {
                    Gdiplus::Color(200, 255, 255, 255),
                    Gdiplus::Color(130, 255, 255, 255),
                    Gdiplus::Color(20, 255, 255, 255)
                };
                const Gdiplus::REAL specPositions[3] = {0.0f, 0.5f, 1.0f};
                specBrush.SetInterpolationColors(specColors, specPositions, 3);
                specBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);

                Gdiplus::Pen specPen(&specBrush, 1.4f);
                specPen.SetStartCap(Gdiplus::LineCapRound);
                specPen.SetEndCap(Gdiplus::LineCapRound);
                g.DrawLine(&specPen, specX, specY0, specX, specY1);

                g.Restore(saved);
            }

            // Outer contour.
            Gdiplus::Pen contourPen(Gdiplus::Color(150, 18, 20, 24), 0.9f);
            g.DrawPath(&contourPen, &ringPath);
        }
    }
}

void PopupWindow::PaintCloseButton(Gdiplus::Graphics& g) const {
    const auto closeRect = LayoutMetrics::CloseRect();
    const bool pressed = (pressedZone_ == HitZone::CloseButton && isPressedInside_);
    const bool hovered = (!pressed && pressedZone_ == HitZone::None && hoveredZone_ == HitZone::CloseButton);

    if (reusableBrush_) {
        if (pressed) {
            reusableBrush_->SetColor(Gdiplus::Color(95, 0, 0, 0));
            g.FillEllipse(reusableBrush_.get(), closeRect);
        } else if (hovered) {
            reusableBrush_->SetColor(Gdiplus::Color(55, 0, 0, 0));
            g.FillEllipse(reusableBrush_.get(), closeRect);

            if (reusablePen_) {
                Gdiplus::RectF borderRect = closeRect;
                borderRect.Inflate(-0.5f, -0.5f);
                reusablePen_->SetColor(Gdiplus::Color(45, 255, 255, 255));
                reusablePen_->SetWidth(1.0f);
                g.DrawEllipse(reusablePen_.get(), borderRect);
            }
        }
    }

    if (reusablePen_) {
        const BYTE crossAlpha = pressed ? 245 : (hovered ? 235 : 170);
        const float yShift = pressed ? 0.5f : 0.0f;
        const float inset = LayoutMetrics::kCloseCrossInset;

        const float x0 = closeRect.X + inset;
        const float x1 = closeRect.GetRight() - inset;
        const float y0 = closeRect.Y + inset + yShift;
        const float y1 = closeRect.GetBottom() - inset + yShift;

        reusablePen_->SetColor(Gdiplus::Color(crossAlpha, 255, 255, 255));
        reusablePen_->SetWidth(1.85f);
        reusablePen_->SetStartCap(Gdiplus::LineCapRound);
        reusablePen_->SetEndCap(Gdiplus::LineCapRound);
        g.DrawLine(reusablePen_.get(), x0, y0, x1, y1);
        g.DrawLine(reusablePen_.get(), x1, y0, x0, y1);
        reusablePen_->SetStartCap(Gdiplus::LineCapFlat);
        reusablePen_->SetEndCap(Gdiplus::LineCapFlat);
    }
}

void PopupWindow::PaintPillButton(Gdiplus::Graphics& g) const {
    const bool pressed = (pressedZone_ == HitZone::PillButton && isPressedInside_);
    const float offsetY = pressed ? LayoutMetrics::kPillPressedOffsetY : 0.0f;
    const auto pillRect = LayoutMetrics::PillRect(offsetY);

    // 1. Pre-baked multi-layer drop shadow sprite underneath pill.
    Gdiplus::Bitmap* shadowSprite = pressed ? pillShadowPressed_.get() : pillShadowNormal_.get();
    if (shadowSprite) {
        g.DrawImage(
            shadowSprite,
            pillRect.X - kPillSpritePadX,
            pillRect.Y - kPillSpritePadY,
            static_cast<float>(kPillSpriteW),
            static_cast<float>(kPillSpriteH)
        );
    }

    if (!reusablePath_) {
        return;
    }

    // 2. Pill vertical fill gradient (Normal <-> Hover animated ~140ms, or Pressed).
    Gdiplus::GraphicsPath& pillPath = *reusablePath_;
    pillPath.Reset();
    AddRoundedRectPath(pillPath, pillRect, LayoutMetrics::kPillRadius);

    Gdiplus::Color stop0, stop1, stop2;
    if (pressed) {
        stop0 = Gdiplus::Color(255, 0xF2, 0xAF, 0x00);
        stop1 = Gdiplus::Color(255, 0xE2, 0x93, 0x00);
        stop2 = Gdiplus::Color(255, 0xCC, 0x7A, 0x00);
    } else {
        const float t = pillHoverProgress_;
        stop0 = LerpColor(Gdiplus::Color(255, 0xFF, 0xE2, 0x4D), Gdiplus::Color(255, 0xFF, 0xEC, 0x75), t);
        stop1 = LerpColor(Gdiplus::Color(255, 0xFF, 0xC2, 0x0E), Gdiplus::Color(255, 0xFF, 0xD0, 0x2E), t);
        stop2 = LerpColor(Gdiplus::Color(255, 0xF5, 0x9A, 0x00), Gdiplus::Color(255, 0xFF, 0xAA, 0x00), t);
    }

    Gdiplus::LinearGradientBrush fillBrush(
        Gdiplus::PointF(0.0f, pillRect.Y),
        Gdiplus::PointF(0.0f, pillRect.GetBottom()),
        stop0,
        stop2
    );
    const Gdiplus::Color fillColors[3] = {stop0, stop1, stop2};
    const Gdiplus::REAL fillPositions[3] = {0.00f, 0.48f, 1.00f};
    fillBrush.SetInterpolationColors(fillColors, fillPositions, 3);
    fillBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
    g.FillPath(&fillBrush, &pillPath);

    // 3. Outer border: 1.0px RGBA(130, 78, 0, 110) before resetting reusablePath_.
    if (reusablePen_) {
        reusablePen_->SetColor(Gdiplus::Color(110, 130, 78, 0));
        reusablePen_->SetWidth(1.0f);
        g.DrawPath(reusablePen_.get(), &pillPath);
    }

    // 4. Top inner specular rim (1px inset, 1.4px stroke): 0.0 RGBA(255,255,255,145/80) -> 0.45 0.
    {
        Gdiplus::RectF rimRect = pillRect;
        rimRect.Inflate(-1.0f, -1.0f);
        pillPath.Reset();
        AddRoundedRectPath(pillPath, rimRect, LayoutMetrics::kPillRadius - 1.0f);

        const BYTE rimAlpha = pressed ? 80 : 145;
        Gdiplus::LinearGradientBrush rimBrush(
            Gdiplus::PointF(0.0f, rimRect.Y),
            Gdiplus::PointF(0.0f, rimRect.GetBottom()),
            Gdiplus::Color(rimAlpha, 255, 255, 255),
            Gdiplus::Color(0, 255, 255, 255)
        );
        const Gdiplus::Color rimColors[3] = {
            Gdiplus::Color(rimAlpha, 255, 255, 255),
            Gdiplus::Color(0, 255, 255, 255),
            Gdiplus::Color(0, 255, 255, 255)
        };
        const Gdiplus::REAL rimPositions[3] = {0.00f, 0.45f, 1.00f};
        rimBrush.SetInterpolationColors(rimColors, rimPositions, 3);
        rimBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);

        Gdiplus::Pen rimPen(&rimBrush, 1.4f);
        g.DrawPath(&rimPen, &pillPath);
    }

    // 5. Centered label text: Segoe UI 11pt DemiBold (600), #1F1500.
    if (!config_.pillLabel.empty() && pillFont_ && pillStringFormat_ && pillTextBrush_) {
        g.DrawString(
            config_.pillLabel.c_str(),
            static_cast<INT>(config_.pillLabel.size()),
            pillFont_.get(),
            pillRect,
            pillStringFormat_.get(),
            pillTextBrush_.get()
        );
    }
}

} // namespace cppgui
