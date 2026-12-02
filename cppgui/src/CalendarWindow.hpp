#pragma once

#include "PopupWindow.hpp"

#include <array>
#include <memory>
#include <optional>

namespace cppgui {

struct YearMonthDay {
    int year = 2026;
    int month = 1; // 1..12
    int day = 1;   // 1..31

    bool operator==(const YearMonthDay& other) const {
        return year == other.year && month == other.month && day == other.day;
    }
};

/// Interactive monthly calendar built on top of the standardized layered PopupWindow.
class CalendarWindow final : public PopupWindow {
public:
    explicit CalendarWindow(PopupConfig config = {});
    ~CalendarWindow() override;

    CalendarWindow(const CalendarWindow&) = delete;
    CalendarWindow& operator=(const CalendarWindow&) = delete;

    /// Navigates backward (-1) or forward (+1) by one month, wrapping across years.
    void NavigateMonth(int delta, bool coalesce = false);

    /// Navigates backward (-1) or forward (+1) by one year, preserving the displayed month.
    void NavigateYear(int delta, bool coalesce = false);

    /// Jumps to the system's current local month/year, focuses today's cell,
    /// and starts (or restarts) the 1.8s golden glitter burst animation.
    void JumpToTodayAndGlitter();

protected:
    void OnWindowCreated() override;
    void OnWindowDestroy() override;

    void PaintStaticBodyContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect) override;
    void PaintHeaderContent(Gdiplus::Graphics& graphics, Gdiplus::RectF headerRect) override;
    void PaintContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect) override;

    int HitTestHeader(Gdiplus::Point pt) const override;
    int HitTestContent(Gdiplus::Point pt) const override;
    void OnContentClick(Gdiplus::Point pt, int itemId) override;
    void OnPillClick() override;

    bool OnAnimationActive() const override;
    bool OnAnimationTick(ULONGLONG nowTick) override;
    bool OnKeyDown(WPARAM virtualKey, LPARAM lParam) override;

private:
    struct GlitterParticle {
        float angleRad = 0.0f;
        float baseDist = 0.0f;
        float driftDist = 0.0f;
        float size = 4.0f;
        float twinkleSpeed = 8.0f;
        float twinklePhase = 0.0f;
        float rotation = 0.0f;
        float spinSpeed = 0.0f;
        int colorIndex = 0; // 0: #FFF8DC, 1: #FFE24D, 2: #FFC107
        bool isStar = true;
    };

    static constexpr int kItemPrevMonth = 100;
    static constexpr int kItemNextMonth = 101;
    static constexpr int kItemDayBase = 200;

    static constexpr double kGlitterDurationMs = 1800.0;
    static constexpr int kGlitterParticleCount = 24;
    static constexpr int kGlowSpriteSize = 128;

    static YearMonthDay QueryLocalToday();
    static bool IsLeapYear(int year);
    static int DaysInMonth(int year, int month);
    static int DayOfWeek(int year, int month, int day);

    static Gdiplus::RectF PrevArrowRect();
    static Gdiplus::RectF NextArrowRect();
    static Gdiplus::RectF MonthLabelRect();
    static Gdiplus::RectF YearLabelRect();
    static Gdiplus::RectF CellSlotRect(int row, int col);
    static Gdiplus::RectF CellPillRect(int row, int col);

    void EnsureCalendarResources();
    void DestroyCalendarResources();
    void LoadLogoWatermark();
    void BuildGlitterGlowSprite();
    void ClampSelectionToView(int oldYear, int oldMonth);
    void InitGlitterParticles();
    void StopGlitter();

    void PaintNavArrowButton(Gdiplus::Graphics& g, const Gdiplus::RectF& rect, bool isNext, int itemId) const;
    void PaintLogoWatermark(Gdiplus::Graphics& g) const;
    void PaintWeekdayHeader(Gdiplus::Graphics& g) const;
    void PaintDayGrid(Gdiplus::Graphics& g, const YearMonthDay& today) const;
    void PaintGlitterEffect(Gdiplus::Graphics& g, const Gdiplus::RectF& cellPill) const;

    int viewYear_ = 2026;
    int viewMonth_ = 1;
    std::optional<YearMonthDay> selectedDay_;

    std::unique_ptr<Gdiplus::Bitmap> logoBitmap_;
    Gdiplus::RectF logoDrawRect_{};
    std::unique_ptr<Gdiplus::Bitmap> glitterGlowBitmap_;
    mutable std::unique_ptr<Gdiplus::ImageAttributes> glitterAlphaAttrs_;

    // Cached fonts, formats, and reusable drawing objects (families declared before fonts).
    std::unique_ptr<Gdiplus::FontFamily> segoeFamily_;
    std::unique_ptr<Gdiplus::FontFamily> segoeSemiFamily_;
    std::unique_ptr<Gdiplus::FontFamily> fallbackFamily_;
    std::unique_ptr<Gdiplus::Font> monthFont_;
    std::unique_ptr<Gdiplus::Font> yearFont_;
    std::unique_ptr<Gdiplus::Font> weekdayFont_;
    std::unique_ptr<Gdiplus::Font> dayNormalFont_;
    std::unique_ptr<Gdiplus::Font> dayBoldFont_;
    std::unique_ptr<Gdiplus::StringFormat> fmtCenter_;
    std::unique_ptr<Gdiplus::StringFormat> fmtFarCenter_;
    std::unique_ptr<Gdiplus::SolidBrush> headerShadowBrush_;
    std::unique_ptr<Gdiplus::SolidBrush> headerTextBrush_;
    std::unique_ptr<Gdiplus::SolidBrush> sunBrush_;
    std::unique_ptr<Gdiplus::SolidBrush> slateBrush_;
    std::unique_ptr<Gdiplus::SolidBrush> dayLightBrush_;
    std::unique_ptr<Gdiplus::Pen> weekdayDividerPen_;
    mutable std::unique_ptr<Gdiplus::SolidBrush> dynBrush_;
    mutable std::unique_ptr<Gdiplus::Pen> dynPen_;
    mutable std::unique_ptr<Gdiplus::GraphicsPath> reusablePath_;

    bool glitterActive_ = false;
    ULONGLONG glitterStartTick_ = 0;
    float glitterProgress_ = 0.0f;
    std::uint32_t glitterBurstSeed_ = 1;
    std::array<GlitterParticle, kGlitterParticleCount> glitterParticles_{};
};

} // namespace cppgui
