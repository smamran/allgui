#include "CalendarWindow.hpp"
#include "resource.h"

#include <algorithm>
#include <cmath>
#include <cstring>
#include <string>
#include <utility>

namespace cppgui {

namespace {

constexpr float kPi = 3.14159265358979323846f;

const wchar_t* MonthNameUppercase(int month) {
    static constexpr const wchar_t* kMonths[12] = {
        L"JANUARY", L"FEBRUARY", L"MARCH", L"APRIL",
        L"MAY", L"JUNE", L"JULY", L"AUGUST",
        L"SEPTEMBER", L"OCTOBER", L"NOVEMBER", L"DECEMBER"
    };
    return kMonths[std::clamp(month - 1, 0, 11)];
}

const wchar_t* WeekdayName(int col) {
    static constexpr const wchar_t* kDays[7] = {
        L"SUN", L"MON", L"TUE", L"WED", L"THU", L"FRI", L"SAT"
    };
    return kDays[std::clamp(col, 0, 6)];
}

void AddFourPointStarPath(Gdiplus::GraphicsPath& path, float cx, float cy, float outerR, float innerR, float rotationRad) {
    Gdiplus::PointF pts[8]{};
    for (int i = 0; i < 8; ++i) {
        const float angle = rotationRad + static_cast<float>(i) * (kPi * 0.25f);
        const float r = (i % 2 == 0) ? outerR : innerR;
        pts[i].X = cx + std::cos(angle) * r;
        pts[i].Y = cy + std::sin(angle) * r;
    }
    path.AddPolygon(pts, 8);
}

std::uint32_t NextRng(std::uint32_t& state) {
    state = state * 1664525u + 1013904223u;
    return state;
}

float NextUnitFloat(std::uint32_t& state) {
    return static_cast<float>((NextRng(state) >> 8) & 0x00FFFFFFu) / static_cast<float>(0x01000000u);
}

} // namespace

CalendarWindow::CalendarWindow(PopupConfig config)
    : PopupWindow([](PopupConfig cfg) {
          if (cfg.pillLabel.empty()) {
              cfg.pillLabel = L"Today";
          }
          return cfg;
      }(std::move(config))) {
    const YearMonthDay today = QueryLocalToday();
    viewYear_ = today.year;
    viewMonth_ = today.month;
    selectedDay_ = today;
}

CalendarWindow::~CalendarWindow() {
    DestroyCalendarResources();
}

YearMonthDay CalendarWindow::QueryLocalToday() {
    SYSTEMTIME st{};
    GetLocalTime(&st);
    return {
        static_cast<int>(st.wYear),
        static_cast<int>(st.wMonth),
        static_cast<int>(st.wDay)
    };
}

bool CalendarWindow::IsLeapYear(int year) {
    return (year % 4 == 0) && ((year % 100 != 0) || (year % 400 == 0));
}

int CalendarWindow::DaysInMonth(int year, int month) {
    static constexpr int kDays[12] = {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
    const int idx = std::clamp(month - 1, 0, 11);
    if (idx == 1 && IsLeapYear(year)) {
        return 29;
    }
    return kDays[idx];
}

int CalendarWindow::DayOfWeek(int year, int month, int day) {
    static constexpr int kOffsets[12] = {0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4};
    int y = year;
    if (month < 3) {
        y -= 1;
    }
    return (y + y / 4 - y / 100 + y / 400 + kOffsets[month - 1] + day) % 7;
}

Gdiplus::RectF CalendarWindow::PrevArrowRect() {
    return {53.0f, 85.0f, 28.0f, 28.0f};
}

Gdiplus::RectF CalendarWindow::NextArrowRect() {
    return {237.0f, 85.0f, 28.0f, 28.0f};
}

Gdiplus::RectF CalendarWindow::MonthLabelRect() {
    return {83.0f, 80.0f, 152.0f, 38.0f};
}

Gdiplus::RectF CalendarWindow::YearLabelRect() {
    // Right edge at 402 (<= 404), safely left of the close button at x=414.
    return {312.0f, 79.0f, 90.0f, 40.0f};
}

Gdiplus::RectF CalendarWindow::CellSlotRect(int row, int col) {
    constexpr float kGridLeft = 56.0f;
    constexpr float kGridTop = 178.0f;
    constexpr float kColWidth = 380.0f / 7.0f;
    constexpr float kRowHeight = 56.0f;
    return {
        kGridLeft + static_cast<float>(col) * kColWidth,
        kGridTop + static_cast<float>(row) * kRowHeight,
        kColWidth,
        kRowHeight
    };
}

Gdiplus::RectF CalendarWindow::CellPillRect(int row, int col) {
    const Gdiplus::RectF slot = CellSlotRect(row, col);
    constexpr float kPillW = 44.0f;
    constexpr float kPillH = 42.0f;
    return {
        slot.X + (slot.Width - kPillW) * 0.5f,
        slot.Y + (slot.Height - kPillH) * 0.5f,
        kPillW,
        kPillH
    };
}

void CalendarWindow::ClampSelectionToView(int oldYear, int oldMonth) {
    if (selectedDay_.has_value() &&
        selectedDay_->year == oldYear &&
        selectedDay_->month == oldMonth) {
        const int maxDay = DaysInMonth(viewYear_, viewMonth_);
        selectedDay_ = YearMonthDay{
            viewYear_,
            viewMonth_,
            std::clamp(selectedDay_->day, 1, maxDay)
        };
    }
}

void CalendarWindow::NavigateMonth(int delta, bool coalesce) {
    if (delta == 0) {
        return;
    }
    const int oldYear = viewYear_;
    const int oldMonth = viewMonth_;
    int totalMonths = viewYear_ * 12 + (viewMonth_ - 1) + delta;
    totalMonths = std::clamp(totalMonths, 1 * 12, 9999 * 12 + 11);
    viewYear_ = totalMonths / 12;
    viewMonth_ = (totalMonths % 12) + 1;
    ClampSelectionToView(oldYear, oldMonth);
    StopGlitter();
    if (!coalesce || !HasQueuedNavKey()) {
        Invalidate();
    }
}

void CalendarWindow::NavigateYear(int delta, bool coalesce) {
    if (delta == 0) {
        return;
    }
    const int oldYear = viewYear_;
    const int oldMonth = viewMonth_;
    viewYear_ = std::clamp(viewYear_ + delta, 1, 9999);
    ClampSelectionToView(oldYear, oldMonth);
    StopGlitter();
    if (!coalesce || !HasQueuedNavKey()) {
        Invalidate();
    }
}

void CalendarWindow::JumpToTodayAndGlitter() {
    const YearMonthDay today = QueryLocalToday();
    viewYear_ = today.year;
    viewMonth_ = today.month;
    selectedDay_ = today;

    InitGlitterParticles();
    glitterActive_ = true;
    glitterProgress_ = 0.0f;
    glitterStartTick_ = GetTickCount64();

    SyncAnimationTimer();
    Invalidate();
}

void CalendarWindow::OnWindowCreated() {
    EnsureCalendarResources();
    LoadLogoWatermark();
    InvalidateStaticLayer();
}

void CalendarWindow::OnWindowDestroy() {
    glitterActive_ = false;
    glitterProgress_ = 0.0f;
    DestroyCalendarResources();
}

void CalendarWindow::EnsureCalendarResources() {
    if (dayLightBrush_) {
        return;
    }

    segoeFamily_ = std::make_unique<Gdiplus::FontFamily>(L"Segoe UI");
    segoeSemiFamily_ = std::make_unique<Gdiplus::FontFamily>(L"Segoe UI Semibold");
    fallbackFamily_ = std::make_unique<Gdiplus::FontFamily>(L"Arial");

    const Gdiplus::FontFamily* baseFam = (segoeFamily_ && segoeFamily_->GetLastStatus() == Gdiplus::Ok)
        ? segoeFamily_.get()
        : fallbackFamily_.get();
    const bool hasSemi = (segoeSemiFamily_ && segoeSemiFamily_->GetLastStatus() == Gdiplus::Ok);
    const Gdiplus::FontFamily* semiFam = hasSemi ? segoeSemiFamily_.get() : baseFam;
    const int semiStyle = hasSemi ? Gdiplus::FontStyleRegular : Gdiplus::FontStyleBold;

    if (baseFam) {
        monthFont_ = std::make_unique<Gdiplus::Font>(baseFam, 14.5f, Gdiplus::FontStyleBold, Gdiplus::UnitPoint);
        yearFont_ = std::make_unique<Gdiplus::Font>(baseFam, 17.5f, Gdiplus::FontStyleBold, Gdiplus::UnitPoint);
        dayBoldFont_ = std::make_unique<Gdiplus::Font>(baseFam, 11.2f, Gdiplus::FontStyleBold, Gdiplus::UnitPoint);
    }
    if (semiFam) {
        weekdayFont_ = std::make_unique<Gdiplus::Font>(semiFam, 8.5f, semiStyle, Gdiplus::UnitPoint);
        dayNormalFont_ = std::make_unique<Gdiplus::Font>(semiFam, 11.0f, semiStyle, Gdiplus::UnitPoint);
    }

    fmtCenter_ = std::make_unique<Gdiplus::StringFormat>();
    fmtCenter_->SetAlignment(Gdiplus::StringAlignmentCenter);
    fmtCenter_->SetLineAlignment(Gdiplus::StringAlignmentCenter);
    fmtCenter_->SetFormatFlags(Gdiplus::StringFormatFlagsNoWrap);

    fmtFarCenter_ = std::make_unique<Gdiplus::StringFormat>();
    fmtFarCenter_->SetAlignment(Gdiplus::StringAlignmentFar);
    fmtFarCenter_->SetLineAlignment(Gdiplus::StringAlignmentCenter);
    fmtFarCenter_->SetFormatFlags(Gdiplus::StringFormatFlagsNoWrap);

    headerShadowBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(75, 0, 0, 0));
    headerTextBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(250, 255, 255, 255));
    sunBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 0xF8, 0x71, 0x71));
    slateBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 0x98, 0xA0, 0xB3));
    dayLightBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 0xF1, 0xF4, 0xF9));
    weekdayDividerPen_ = std::make_unique<Gdiplus::Pen>(Gdiplus::Color(16, 255, 255, 255), 1.0f);

    dynBrush_ = std::make_unique<Gdiplus::SolidBrush>(Gdiplus::Color(255, 255, 255, 255));
    dynPen_ = std::make_unique<Gdiplus::Pen>(Gdiplus::Color(255, 255, 255, 255), 1.0f);
    reusablePath_ = std::make_unique<Gdiplus::GraphicsPath>();
    glitterAlphaAttrs_ = std::make_unique<Gdiplus::ImageAttributes>();

    BuildGlitterGlowSprite();
}

void CalendarWindow::DestroyCalendarResources() {
    logoBitmap_.reset();
    glitterGlowBitmap_.reset();
    glitterAlphaAttrs_.reset();

    monthFont_.reset();
    yearFont_.reset();
    weekdayFont_.reset();
    dayNormalFont_.reset();
    dayBoldFont_.reset();

    segoeFamily_.reset();
    segoeSemiFamily_.reset();
    fallbackFamily_.reset();

    fmtCenter_.reset();
    fmtFarCenter_.reset();

    headerShadowBrush_.reset();
    headerTextBrush_.reset();
    sunBrush_.reset();
    slateBrush_.reset();
    dayLightBrush_.reset();
    weekdayDividerPen_.reset();
    dynBrush_.reset();
    dynPen_.reset();
    reusablePath_.reset();
}

void CalendarWindow::BuildGlitterGlowSprite() {
    glitterGlowBitmap_.reset();
    auto bmp = std::make_unique<Gdiplus::Bitmap>(kGlowSpriteSize, kGlowSpriteSize, PixelFormat32bppPARGB);
    if (!bmp || bmp->GetLastStatus() != Gdiplus::Ok) {
        return;
    }
    bmp->SetResolution(96.0f, 96.0f);

    std::unique_ptr<Gdiplus::Graphics> sg(Gdiplus::Graphics::FromImage(bmp.get()));
    if (!sg || sg->GetLastStatus() != Gdiplus::Ok) {
        return;
    }
    sg->Clear(Gdiplus::Color(0, 0, 0, 0));
    sg->SetSmoothingMode(Gdiplus::SmoothingModeAntiAlias);
    sg->SetCompositingMode(Gdiplus::CompositingModeSourceOver);
    sg->SetCompositingQuality(Gdiplus::CompositingQualityHighSpeed);

    const float size = static_cast<float>(kGlowSpriteSize);
    Gdiplus::GraphicsPath glowPath;
    glowPath.AddEllipse(0.0f, 0.0f, size, size);

    Gdiplus::PathGradientBrush glowBrush(&glowPath);
    glowBrush.SetCenterPoint(Gdiplus::PointF(size * 0.5f, size * 0.5f));
    const Gdiplus::Color colors[3] = {
        Gdiplus::Color(0, 0xFF, 0xC1, 0x07),
        Gdiplus::Color(115, 0xFF, 0xE2, 0x4D),
        Gdiplus::Color(255, 0xFF, 0xF8, 0xDC)
    };
    const Gdiplus::REAL positions[3] = {0.0f, 0.55f, 1.0f};
    glowBrush.SetInterpolationColors(colors, positions, 3);
    sg->FillPath(&glowBrush, &glowPath);
    sg->Flush(Gdiplus::FlushIntentionSync);

    glitterGlowBitmap_ = std::move(bmp);
}

void CalendarWindow::LoadLogoWatermark() {
    logoBitmap_.reset();
    HINSTANCE instance = Instance();
    if (!instance) {
        instance = GetModuleHandleW(nullptr);
    }

    HRSRC res = FindResourceW(instance, MAKEINTRESOURCEW(IDR_CPPGUI_LOGO_PNG), RT_RCDATA);
    if (!res) {
        return;
    }
    const DWORD byteSize = SizeofResource(instance, res);
    if (byteSize == 0) {
        return;
    }
    HGLOBAL loaded = LoadResource(instance, res);
    if (!loaded) {
        return;
    }
    const void* rawData = LockResource(loaded);
    if (!rawData) {
        return;
    }

    HGLOBAL hMem = GlobalAlloc(GMEM_MOVEABLE, byteSize);
    if (!hMem) {
        return;
    }
    void* dst = GlobalLock(hMem);
    if (!dst) {
        GlobalFree(hMem);
        return;
    }
    std::memcpy(dst, rawData, byteSize);
    GlobalUnlock(hMem);

    IStream* stream = nullptr;
    if (FAILED(CreateStreamOnHGlobal(hMem, TRUE, &stream)) || !stream) {
        GlobalFree(hMem);
        return;
    }

    std::unique_ptr<Gdiplus::Bitmap> decoded(Gdiplus::Bitmap::FromStream(stream));
    stream->Release();

    if (!decoded || decoded->GetLastStatus() != Gdiplus::Ok ||
        decoded->GetWidth() == 0 || decoded->GetHeight() == 0) {
        return;
    }

    // Pre-scale and pre-fade (0.12 alpha) into a cached 32bppPARGB bitmap once at startup.
    constexpr float kWatermarkCenterX = 246.0f;
    constexpr float kWatermarkCenterY = 335.0f;
    constexpr float kTargetBox = 180.0f;
    constexpr float kWatermarkAlpha = 0.12f;

    const float srcW = static_cast<float>(decoded->GetWidth());
    const float srcH = static_cast<float>(decoded->GetHeight());
    const float scale = std::min(kTargetBox / srcW, kTargetBox / srcH);
    const float drawW = srcW * scale;
    const float drawH = srcH * scale;
    const int bmpW = std::max(1, static_cast<int>(std::ceil(drawW)));
    const int bmpH = std::max(1, static_cast<int>(std::ceil(drawH)));

    auto baked = std::make_unique<Gdiplus::Bitmap>(bmpW, bmpH, PixelFormat32bppPARGB);
    if (baked->GetLastStatus() != Gdiplus::Ok) {
        return;
    }
    baked->SetResolution(96.0f, 96.0f);

    Gdiplus::Graphics g(baked.get());
    g.Clear(Gdiplus::Color(0, 0, 0, 0));
    g.SetInterpolationMode(Gdiplus::InterpolationModeHighQualityBicubic);
    g.SetCompositingMode(Gdiplus::CompositingModeSourceOver);
    g.SetCompositingQuality(Gdiplus::CompositingQualityHighQuality);

    Gdiplus::ColorMatrix matrix = {
        1.0f, 0.0f, 0.0f, 0.0f, 0.0f,
        0.0f, 1.0f, 0.0f, 0.0f, 0.0f,
        0.0f, 0.0f, 1.0f, 0.0f, 0.0f,
        0.0f, 0.0f, 0.0f, kWatermarkAlpha, 0.0f,
        0.0f, 0.0f, 0.0f, 0.0f, 1.0f
    };
    Gdiplus::ImageAttributes attrs;
    attrs.SetColorMatrix(&matrix, Gdiplus::ColorMatrixFlagsDefault, Gdiplus::ColorAdjustTypeBitmap);

    g.DrawImage(
        decoded.get(),
        Gdiplus::RectF(0.0f, 0.0f, drawW, drawH),
        0.0f,
        0.0f,
        srcW,
        srcH,
        Gdiplus::UnitPixel,
        &attrs
    );
    g.Flush(Gdiplus::FlushIntentionSync);

    logoDrawRect_ = Gdiplus::RectF(
        kWatermarkCenterX - drawW * 0.5f,
        kWatermarkCenterY - drawH * 0.5f,
        drawW,
        drawH
    );
    logoBitmap_ = std::move(baked);
}

void CalendarWindow::InitGlitterParticles() {
    std::uint32_t rng = 0x9E3779B9u ^ (glitterBurstSeed_ * 0x85EBCA6Bu);
    ++glitterBurstSeed_;

    for (int i = 0; i < kGlitterParticleCount; ++i) {
        GlitterParticle& p = glitterParticles_[static_cast<size_t>(i)];
        const bool isStar = (i < 12);
        const float baseAngle = (static_cast<float>(i % 12) / 12.0f) * (2.0f * kPi);
        p.angleRad = baseAngle + (NextUnitFloat(rng) - 0.5f) * 0.45f;
        p.baseDist = isStar ? (14.0f + NextUnitFloat(rng) * 20.0f) : (10.0f + NextUnitFloat(rng) * 26.0f);
        p.driftDist = isStar ? (10.0f + NextUnitFloat(rng) * 16.0f) : (12.0f + NextUnitFloat(rng) * 18.0f);
        p.size = isStar ? (4.0f + NextUnitFloat(rng) * 5.0f) : (1.3f + NextUnitFloat(rng) * 1.4f);
        p.twinkleSpeed = 7.0f + NextUnitFloat(rng) * 9.0f;
        p.twinklePhase = NextUnitFloat(rng) * 2.0f * kPi;
        p.rotation = NextUnitFloat(rng) * kPi * 0.5f;
        p.spinSpeed = (NextUnitFloat(rng) - 0.5f) * 1.6f;
        p.colorIndex = static_cast<int>(NextRng(rng) % 3u);
        p.isStar = isStar;
    }
}

void CalendarWindow::StopGlitter() {
    glitterActive_ = false;
    glitterProgress_ = 0.0f;
    SyncAnimationTimer();
}

bool CalendarWindow::OnAnimationActive() const {
    return glitterActive_;
}

bool CalendarWindow::OnAnimationTick(ULONGLONG nowTick) {
    if (!glitterActive_) {
        return false;
    }

    const double elapsed = (nowTick >= glitterStartTick_)
        ? static_cast<double>(nowTick - glitterStartTick_)
        : 0.0;
    const double progress = std::clamp(elapsed / kGlitterDurationMs, 0.0, 1.0);
    glitterProgress_ = static_cast<float>(progress);

    if (progress >= 1.0) {
        glitterActive_ = false;
        glitterProgress_ = 0.0f;
    }

    return true;
}

bool CalendarWindow::OnKeyDown(WPARAM virtualKey, LPARAM lParam) {
    const bool isRepeat = (lParam & (static_cast<LPARAM>(1) << 30)) != 0;
    switch (virtualKey) {
        case VK_LEFT:
            NavigateMonth(-1, true);
            return true;
        case VK_RIGHT:
            NavigateMonth(1, true);
            return true;
        case VK_UP:
            NavigateYear(1, true);
            return true;
        case VK_DOWN:
            NavigateYear(-1, true);
            return true;
        case VK_SPACE:
        case VK_HOME:
        case 'T':
            if (!isRepeat) {
                OnPillClick();
            }
            return true;
        default:
            return PopupWindow::OnKeyDown(virtualKey, lParam);
    }
}

int CalendarWindow::HitTestHeader(Gdiplus::Point pt) const {
    if (HitTestCircle(PrevArrowRect(), pt)) {
        return kItemPrevMonth;
    }
    if (HitTestCircle(NextArrowRect(), pt)) {
        return kItemNextMonth;
    }
    return -1;
}

int CalendarWindow::HitTestContent(Gdiplus::Point pt) const {
    const int days = DaysInMonth(viewYear_, viewMonth_);
    const int firstWeekday = DayOfWeek(viewYear_, viewMonth_, 1);

    for (int day = 1; day <= days; ++day) {
        const int index = firstWeekday + (day - 1);
        const int row = index / 7;
        const int col = index % 7;
        Gdiplus::RectF hitRect = CellSlotRect(row, col);
        hitRect.Inflate(-2.0f, -2.0f);
        if (hitRect.Contains(static_cast<float>(pt.X), static_cast<float>(pt.Y))) {
            return kItemDayBase + day;
        }
    }
    return -1;
}

void CalendarWindow::OnContentClick(Gdiplus::Point /*pt*/, int itemId) {
    if (itemId == kItemPrevMonth) {
        NavigateMonth(-1);
        return;
    }
    if (itemId == kItemNextMonth) {
        NavigateMonth(1);
        return;
    }
    if (itemId > kItemDayBase) {
        const int day = itemId - kItemDayBase;
        const int days = DaysInMonth(viewYear_, viewMonth_);
        if (day >= 1 && day <= days) {
            selectedDay_ = YearMonthDay{viewYear_, viewMonth_, day};
            Invalidate();
        }
    }
}

void CalendarWindow::OnPillClick() {
    JumpToTodayAndGlitter();
    PopupWindow::OnPillClick();
}

void CalendarWindow::PaintHeaderContent(Gdiplus::Graphics& g, Gdiplus::RectF /*headerRect*/) {
    PaintNavArrowButton(g, PrevArrowRect(), false, kItemPrevMonth);
    PaintNavArrowButton(g, NextArrowRect(), true, kItemNextMonth);

    // Bold uppercase month name between < and > arrows.
    if (monthFont_ && fmtCenter_ && headerShadowBrush_ && headerTextBrush_) {
        const std::wstring monthText = MonthNameUppercase(viewMonth_);
        Gdiplus::RectF shadowRect = MonthLabelRect();
        shadowRect.Offset(0.0f, 1.0f);
        g.DrawString(monthText.c_str(), static_cast<INT>(monthText.size()), monthFont_.get(), shadowRect, fmtCenter_.get(), headerShadowBrush_.get());
        g.DrawString(monthText.c_str(), static_cast<INT>(monthText.size()), monthFont_.get(), MonthLabelRect(), fmtCenter_.get(), headerTextBrush_.get());
    }

    // Large bold 4-digit year on the right side (left of close button).
    if (yearFont_ && fmtFarCenter_ && headerShadowBrush_ && headerTextBrush_) {
        const std::wstring yearText = std::to_wstring(viewYear_);
        Gdiplus::RectF shadowRect = YearLabelRect();
        shadowRect.Offset(0.0f, 1.0f);
        g.DrawString(yearText.c_str(), static_cast<INT>(yearText.size()), yearFont_.get(), shadowRect, fmtFarCenter_.get(), headerShadowBrush_.get());
        g.DrawString(yearText.c_str(), static_cast<INT>(yearText.size()), yearFont_.get(), YearLabelRect(), fmtFarCenter_.get(), headerTextBrush_.get());
    }
}

void CalendarWindow::PaintNavArrowButton(Gdiplus::Graphics& g, const Gdiplus::RectF& rect, bool isNext, int itemId) const {
    const bool pressed = (PressedItemId() == itemId);
    const bool hovered = (!pressed && PressedItemId() == -1 && HoveredItemId() == itemId);

    if (dynBrush_) {
        if (pressed) {
            dynBrush_->SetColor(Gdiplus::Color(95, 0, 0, 0));
            g.FillEllipse(dynBrush_.get(), rect);
        } else if (hovered) {
            dynBrush_->SetColor(Gdiplus::Color(55, 0, 0, 0));
            g.FillEllipse(dynBrush_.get(), rect);

            if (dynPen_) {
                Gdiplus::RectF borderRect = rect;
                borderRect.Inflate(-0.5f, -0.5f);
                dynPen_->SetColor(Gdiplus::Color(50, 255, 255, 255));
                dynPen_->SetWidth(1.0f);
                g.DrawEllipse(dynPen_.get(), borderRect);
            }
        }
    }

    const float cx = rect.X + rect.Width * 0.5f;
    const float cy = rect.Y + rect.Height * 0.5f + (pressed ? 0.5f : 0.0f);
    const float halfW = 3.2f;
    const float halfH = 5.4f;
    const BYTE alpha = pressed ? 250 : (hovered ? 245 : 210);

    if (dynPen_) {
        dynPen_->SetColor(Gdiplus::Color(alpha, 255, 255, 255));
        dynPen_->SetWidth(2.0f);
        dynPen_->SetStartCap(Gdiplus::LineCapRound);
        dynPen_->SetEndCap(Gdiplus::LineCapRound);
        dynPen_->SetLineJoin(Gdiplus::LineJoinRound);

        Gdiplus::PointF pts[3];
        if (isNext) {
            pts[0] = {cx - halfW * 0.6f, cy - halfH};
            pts[1] = {cx + halfW, cy};
            pts[2] = {cx - halfW * 0.6f, cy + halfH};
        } else {
            pts[0] = {cx + halfW * 0.6f, cy - halfH};
            pts[1] = {cx - halfW, cy};
            pts[2] = {cx + halfW * 0.6f, cy + halfH};
        }
        g.DrawLines(dynPen_.get(), pts, 3);
        dynPen_->SetStartCap(Gdiplus::LineCapFlat);
        dynPen_->SetEndCap(Gdiplus::LineCapFlat);
        dynPen_->SetLineJoin(Gdiplus::LineJoinMiter);
    }
}

void CalendarWindow::PaintStaticBodyContent(Gdiplus::Graphics& g, Gdiplus::RectF /*contentRect*/) {
    // 1. Pre-baked faded project logo watermark behind all calendar text.
    PaintLogoWatermark(g);

    // 2. Weekday header row (SUN - SAT) + subtle divider.
    PaintWeekdayHeader(g);
}

void CalendarWindow::PaintContent(Gdiplus::Graphics& g, Gdiplus::RectF /*contentRect*/) {
    // Monthly day grid + Today golden glitter burst (if active).
    const YearMonthDay today = QueryLocalToday();
    PaintDayGrid(g, today);
}

void CalendarWindow::PaintLogoWatermark(Gdiplus::Graphics& g) const {
    if (!logoBitmap_) {
        return;
    }
    g.DrawImage(logoBitmap_.get(), logoDrawRect_);
}

void CalendarWindow::PaintWeekdayHeader(Gdiplus::Graphics& g) const {
    if (!weekdayFont_ || !fmtCenter_ || !sunBrush_ || !slateBrush_) {
        return;
    }

    constexpr float kGridLeft = 56.0f;
    constexpr float kColWidth = 380.0f / 7.0f;
    constexpr float kHeaderTop = 142.0f;
    constexpr float kHeaderHeight = 26.0f;

    for (int col = 0; col < 7; ++col) {
        const Gdiplus::RectF colRect(
            kGridLeft + static_cast<float>(col) * kColWidth,
            kHeaderTop,
            kColWidth,
            kHeaderHeight
        );
        const wchar_t* label = WeekdayName(col);
        g.DrawString(
            label,
            3,
            weekdayFont_.get(),
            colRect,
            fmtCenter_.get(),
            (col == 0) ? sunBrush_.get() : slateBrush_.get()
        );
    }

    if (weekdayDividerPen_) {
        g.DrawLine(weekdayDividerPen_.get(), 64.0f, 172.0f, 428.0f, 172.0f);
    }
}

void CalendarWindow::PaintDayGrid(Gdiplus::Graphics& g, const YearMonthDay& today) const {
    if (!dayNormalFont_ || !dayBoldFont_ || !fmtCenter_ || !dynBrush_ || !dynPen_ || !reusablePath_) {
        return;
    }

    const int days = DaysInMonth(viewYear_, viewMonth_);
    const int firstWeekday = DayOfWeek(viewYear_, viewMonth_, 1);

    std::optional<Gdiplus::RectF> todayPillRect;

    // Paint glitter glow behind today's cell text if today is visible.
    if (glitterActive_ && viewYear_ == today.year && viewMonth_ == today.month) {
        const int idx = firstWeekday + (today.day - 1);
        todayPillRect = CellPillRect(idx / 7, idx % 7);
    }

    Gdiplus::GraphicsPath& pillPath = *reusablePath_;
    for (int day = 1; day <= days; ++day) {
        const int idx = firstWeekday + (day - 1);
        const int row = idx / 7;
        const int col = idx % 7;
        const int itemId = kItemDayBase + day;

        const Gdiplus::RectF pillRect = CellPillRect(row, col);
        const bool isToday = (viewYear_ == today.year && viewMonth_ == today.month && day == today.day);
        const bool isSelected = selectedDay_.has_value() &&
            selectedDay_->year == viewYear_ &&
            selectedDay_->month == viewMonth_ &&
            selectedDay_->day == day;
        const bool isPressed = (PressedItemId() == itemId);
        const bool isHovered = (!isPressed && PressedItemId() == -1 && HoveredItemId() == itemId);
        const bool isSunday = (col == 0);

        if (isToday || isSelected || isPressed || isHovered) {
            pillPath.Reset();
            AddRoundedRectPath(pillPath, pillRect, 12.0f);

            if (isToday) {
                const BYTE fillAlpha = isSelected ? 48 : (isHovered ? 42 : 30);
                dynBrush_->SetColor(Gdiplus::Color(fillAlpha, 0xFF, 0xC1, 0x07));
                g.FillPath(dynBrush_.get(), &pillPath);

                const BYTE ringAlpha = isSelected ? 245 : 205;
                const float ringWidth = isSelected ? 1.8f : 1.5f;
                dynPen_->SetColor(Gdiplus::Color(ringAlpha, 0xFF, 0xC1, 0x07));
                dynPen_->SetWidth(ringWidth);
                g.DrawPath(dynPen_.get(), &pillPath);
            } else if (isSelected) {
                dynBrush_->SetColor(Gdiplus::Color(isHovered ? 34 : 26, 255, 255, 255));
                g.FillPath(dynBrush_.get(), &pillPath);

                dynPen_->SetColor(Gdiplus::Color(110, 255, 255, 255));
                dynPen_->SetWidth(1.25f);
                g.DrawPath(dynPen_.get(), &pillPath);
            } else if (isPressed) {
                dynBrush_->SetColor(Gdiplus::Color(28, 255, 255, 255));
                g.FillPath(dynBrush_.get(), &pillPath);

                dynPen_->SetColor(Gdiplus::Color(48, 255, 255, 255));
                dynPen_->SetWidth(1.0f);
                g.DrawPath(dynPen_.get(), &pillPath);
            } else {
                dynBrush_->SetColor(Gdiplus::Color(16, 255, 255, 255));
                g.FillPath(dynBrush_.get(), &pillPath);

                dynPen_->SetColor(Gdiplus::Color(28, 255, 255, 255));
                dynPen_->SetWidth(1.0f);
                g.DrawPath(dynPen_.get(), &pillPath);
            }
        }

        if (isToday && glitterActive_ && todayPillRect.has_value()) {
            PaintGlitterEffect(g, *todayPillRect);
        }

        Gdiplus::Brush* useBrush = nullptr;
        if (isToday) {
            dynBrush_->SetColor(isSelected
                ? Gdiplus::Color(255, 0xFF, 0xF8, 0xDC)
                : Gdiplus::Color(255, 0xFF, 0xE2, 0x4D));
            useBrush = dynBrush_.get();
        } else if (isSunday && sunBrush_) {
            useBrush = sunBrush_.get();
        } else if (dayLightBrush_) {
            useBrush = dayLightBrush_.get();
        } else {
            dynBrush_->SetColor(Gdiplus::Color(255, 0xF1, 0xF4, 0xF9));
            useBrush = dynBrush_.get();
        }

        wchar_t dayBuf[8]{};
        const int len = swprintf_s(dayBuf, L"%d", day);
        g.DrawString(
            dayBuf,
            len,
            (isToday || isSelected) ? dayBoldFont_.get() : dayNormalFont_.get(),
            pillRect,
            fmtCenter_.get(),
            useBrush
        );
    }
}

void CalendarWindow::PaintGlitterEffect(Gdiplus::Graphics& g, const Gdiplus::RectF& cellPill) const {
    const float p = std::clamp(glitterProgress_, 0.0f, 1.0f);
    const float fadeOut = std::pow(1.0f - p, 1.45f);
    if (fadeOut <= 0.005f) {
        return;
    }

    const float cx = cellPill.X + cellPill.Width * 0.5f;
    const float cy = cellPill.Y + cellPill.Height * 0.5f;

    // 1. Pre-baked soft pulsing amber radial glow centered on today's cell.
    if (glitterGlowBitmap_ && glitterAlphaAttrs_) {
        const float pulse = 0.86f + 0.14f * std::sin(p * 12.5f);
        const float glowRadius = 46.0f + 14.0f * std::sin(p * kPi * 0.5f);
        const Gdiplus::RectF glowRect(
            cx - glowRadius,
            cy - glowRadius,
            glowRadius * 2.0f,
            glowRadius * 2.0f
        );
        const float alphaScale = (115.0f / 255.0f) * fadeOut * pulse;
        const Gdiplus::ColorMatrix cm = {
            1.0f, 0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 1.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, alphaScale, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f, 1.0f
        };
        glitterAlphaAttrs_->SetColorMatrix(&cm, Gdiplus::ColorMatrixFlagsDefault, Gdiplus::ColorAdjustTypeBitmap);
        g.DrawImage(
            glitterGlowBitmap_.get(),
            glowRect,
            0.0f,
            0.0f,
            static_cast<float>(kGlowSpriteSize),
            static_cast<float>(kGlowSpriteSize),
            Gdiplus::UnitPixel,
            glitterAlphaAttrs_.get()
        );
    }

    // 2. Subtle golden shimmer sweep across today's pill during the first ~1.0s.
    if (p < 0.60f && reusablePath_) {
        const float sweepT = p / 0.60f;
        const float sweepAlphaFactor = std::sin(sweepT * kPi) * fadeOut;
        const BYTE bandAlpha = static_cast<BYTE>(std::clamp(std::lround(125.0f * sweepAlphaFactor), 0L, 255L));
        if (bandAlpha > 0) {
            Gdiplus::GraphicsPath& cellPath = *reusablePath_;
            cellPath.Reset();
            AddRoundedRectPath(cellPath, cellPill, 12.0f);

            const Gdiplus::GraphicsState saved = g.Save();
            g.SetClip(&cellPath, Gdiplus::CombineModeIntersect);

            const float bandWidth = 22.0f;
            const float travel = (cellPill.Width + bandWidth * 2.0f) * sweepT;
            const float xStart = cellPill.X - bandWidth + travel;

            Gdiplus::LinearGradientBrush sweepBrush(
                Gdiplus::PointF(xStart - bandWidth, cellPill.Y),
                Gdiplus::PointF(xStart + bandWidth, cellPill.GetBottom()),
                Gdiplus::Color(0, 0xFF, 0xF8, 0xDC),
                Gdiplus::Color(0, 0xFF, 0xF8, 0xDC)
            );
            const Gdiplus::Color sweepColors[3] = {
                Gdiplus::Color(0, 0xFF, 0xE2, 0x4D),
                Gdiplus::Color(bandAlpha, 0xFF, 0xF8, 0xDC),
                Gdiplus::Color(0, 0xFF, 0xE2, 0x4D)
            };
            const Gdiplus::REAL sweepPositions[3] = {0.0f, 0.5f, 1.0f};
            sweepBrush.SetInterpolationColors(sweepColors, sweepPositions, 3);
            sweepBrush.SetWrapMode(Gdiplus::WrapModeTileFlipXY);
            g.FillPath(&sweepBrush, &cellPath);

            g.Restore(saved);
        }
    }

    // 3. Burst highlight ring around today's pill.
    if (reusablePath_ && dynPen_) {
        Gdiplus::RectF ringRect = cellPill;
        ringRect.Inflate(1.5f * (1.0f - p), 1.5f * (1.0f - p));
        Gdiplus::GraphicsPath& ringPath = *reusablePath_;
        ringPath.Reset();
        AddRoundedRectPath(ringPath, ringRect, 13.0f);

        const BYTE ringAlpha = static_cast<BYTE>(std::clamp(std::lround(210.0f * fadeOut), 0L, 255L));
        dynPen_->SetColor(Gdiplus::Color(ringAlpha, 0xFF, 0xE2, 0x4D));
        dynPen_->SetWidth(2.0f);
        g.DrawPath(dynPen_.get(), &ringPath);
    }

    // 4. Twinkling 4-point star sparkles and golden dust motes.
    if (!dynBrush_ || !reusablePath_) {
        return;
    }

    static const Gdiplus::Color kPalette[3] = {
        Gdiplus::Color(255, 0xFF, 0xF8, 0xDC), // #FFF8DC
        Gdiplus::Color(255, 0xFF, 0xE2, 0x4D), // #FFE24D
        Gdiplus::Color(255, 0xFF, 0xC1, 0x07)  // #FFC107
    };

    const float easeOut = 1.0f - (1.0f - p) * (1.0f - p);
    Gdiplus::GraphicsPath& starPath = *reusablePath_;
    for (const GlitterParticle& particle : glitterParticles_) {
        const float r = particle.baseDist + particle.driftDist * easeOut;
        const float px = cx + std::cos(particle.angleRad) * r;
        const float py = cy + std::sin(particle.angleRad) * r - 5.5f * p;

        const float twinkle = 0.25f + 0.75f * std::abs(std::sin(particle.twinklePhase + p * particle.twinkleSpeed));
        const BYTE alpha = static_cast<BYTE>(std::clamp(std::lround(255.0f * fadeOut * twinkle), 0L, 255L));
        if (alpha <= 2) {
            continue;
        }

        const Gdiplus::Color& baseColor = kPalette[particle.colorIndex];
        const Gdiplus::Color drawColor(alpha, baseColor.GetR(), baseColor.GetG(), baseColor.GetB());

        if (particle.isStar) {
            const float outerR = particle.size * (0.70f + 0.35f * twinkle);
            const float innerR = outerR * 0.24f;
            const float rot = particle.rotation + particle.spinSpeed * p;

            starPath.Reset();
            AddFourPointStarPath(starPath, px, py, outerR, innerR, rot);
            dynBrush_->SetColor(drawColor);
            g.FillPath(dynBrush_.get(), &starPath);

            // Tiny bright #FFF8DC core pinpoint.
            const BYTE coreAlpha = static_cast<BYTE>(std::clamp(std::lround(230.0f * fadeOut * twinkle), 0L, 255L));
            dynBrush_->SetColor(Gdiplus::Color(coreAlpha, 0xFF, 0xF8, 0xDC));
            const float coreR = std::max(0.9f, outerR * 0.16f);
            g.FillEllipse(dynBrush_.get(), px - coreR, py - coreR, coreR * 2.0f, coreR * 2.0f);
        } else {
            const float dotR = particle.size * (0.75f + 0.35f * twinkle);
            dynBrush_->SetColor(drawColor);
            g.FillEllipse(dynBrush_.get(), px - dotR, py - dotR, dotR * 2.0f, dotR * 2.0f);
        }
    }
}

} // namespace cppgui
