#pragma once

#include <QColor>
#include <QMargins>
#include <QSize>

namespace CalendarShellTheme {

// Default card geometry (excluding transparent outer padding)
inline constexpr QSize DefaultCardSize(420, 520);
inline constexpr qreal CardCornerRadius = 22.0;

// Transparent outer padding around the card so top rings, drop shadows,
// and the bottom overlapping pill button are never clipped.
inline constexpr int OuterPaddingLeft   = 36;
inline constexpr int OuterPaddingTop    = 46;
inline constexpr int OuterPaddingRight  = 36;
inline constexpr int OuterPaddingBottom = 56;

inline constexpr QMargins OuterMargins(
    OuterPaddingLeft,
    OuterPaddingTop,
    OuterPaddingRight,
    OuterPaddingBottom
);

// Red header & metallic binding rings
inline constexpr int HeaderHeight        = 78;
inline constexpr int RingCount           = 4;
inline constexpr qreal RingWidth         = 13.0;
inline constexpr qreal RingProtrudeTop   = 26.0; // Above card top edge
inline constexpr qreal RingPenetrate     = 19.0; // Below card top edge into grommet
inline constexpr qreal RingHorizontalInset = 70.0;
inline constexpr qreal GrommetRadius     = 10.5;

// Close ("X") button in top-right of red header
inline constexpr int CloseButtonSize     = 28;
inline constexpr int CloseButtonMargin   = 14;

// Bottom overlapping yellow pill button
inline constexpr QSize PillButtonSize(188, 46);
inline constexpr int PillShadowPadX      = 18;
inline constexpr int PillShadowPadTop    = 10;
inline constexpr int PillShadowPadBottom = 24;
// How many pixels the pill center sits relative to the card's bottom edge
// (0 = centered right on the bottom border, half inside / half outside).
inline constexpr int PillVerticalOffsetFromBottom = 0;

// Clean content canvas padding inside the dark body
inline constexpr int ContentPaddingLeft   = 20;
inline constexpr int ContentPaddingTop    = 16;
inline constexpr int ContentPaddingRight  = 20;
inline constexpr int ContentPaddingBottom = 18;

// Header month/year navigation bar (lower band of crimson header, clear of rings & close button)
inline constexpr int HeaderNavTopOffset       = 35; // Below grommets (~y=31 in card coords)
inline constexpr int HeaderNavHeight          = 36;
inline constexpr int HeaderNavLeftMargin      = 14;
inline constexpr int HeaderNavButtonSize      = 26;
inline constexpr int HeaderNavGap             = 6;
inline constexpr int HeaderYearRightEdgeInCard = 368; // 36 + 368 = 404 in window coords (left of CloseButton)

// Faded project logo watermark inside dark card body
inline constexpr QSize WatermarkSize(180, 180);
inline constexpr qreal WatermarkCenterYInCard = 289.0; // 46 + 289 = 335 in window coords
inline constexpr qreal WatermarkOpacity       = 0.12;

// Calendar grid & glitter timing
inline constexpr int WeekdayHeaderHeight      = 32;
inline constexpr int GridTopGap               = 6;
inline constexpr int GlitterDurationMs        = 1800;
inline constexpr int GlitterTimerIntervalMs   = 16;

// Colors: Red Header
inline const QColor HeaderTopColor("#E53935");
inline const QColor HeaderMidColor("#C92320");
inline const QColor HeaderBottomColor("#9B1513");
inline const QColor HeaderTopHighlight(255, 255, 255, 62);
inline const QColor HeaderBottomSeam(0, 0, 0, 165);
inline const QColor HeaderTextColor("#FFFFFF");
inline const QColor HeaderYearColor(255, 255, 255, 242);

// Colors: Dark Card Body
inline const QColor BodyTopColor("#131418");
inline const QColor BodyBottomColor("#0B0C0F");
inline const QColor BodyInnerStroke(255, 255, 255, 20);
inline const QColor BodyTopSeamHighlight(255, 255, 255, 14);

// Colors: Calendar Grid & Glitter
inline const QColor CalendarSundayColor("#F87171");
inline const QColor CalendarWeekdayColor("#98A0B3");
inline const QColor CalendarDayTextColor("#F1F4F9");
inline const QColor CalendarTodayAccent("#FFC107");
inline const QColor CalendarGlitterCore("#FFF8DC");
inline const QColor CalendarGlitterGold("#FFE24D");
inline const QColor CalendarGlitterAmber("#FFC107");
inline const QColor CalendarDayHoverFill(255, 255, 255, 18);
inline const QColor CalendarDayHoverBorder(255, 255, 255, 36);
inline const QColor CalendarDaySelectedFill(255, 255, 255, 28);
inline const QColor CalendarDaySelectedBorder(255, 255, 255, 72);

// Colors: Metallic Binding Rings & Grommets
inline const QColor RingMetalDark("#3B4048");
inline const QColor RingMetalMid("#9AA2AC");
inline const QColor RingMetalBright("#F4F7FA");
inline const QColor RingMetalEdge("#575D66");
inline const QColor RingOutline(18, 20, 24, 150);
inline const QColor GrommetHoleColor("#100506");
inline const QColor GrommetRimOuter(0, 0, 0, 110);
inline const QColor GrommetRimInner(255, 140, 140, 42);

// Colors: Pill Button (Yellow / Amber)
inline const QColor PillTopNormal("#FFE24D");
inline const QColor PillMidNormal("#FFC20E");
inline const QColor PillBottomNormal("#F59A00");

inline const QColor PillTopHover("#FFEC75");
inline const QColor PillMidHover("#FFD02E");
inline const QColor PillBottomHover("#FFAA00");

inline const QColor PillTopPressed("#F2AF00");
inline const QColor PillMidPressed("#E29300");
inline const QColor PillBottomPressed("#CC7A00");

inline const QColor PillBorderColor(130, 78, 0, 110);
inline const QColor PillTopHighlight(255, 255, 255, 145);
inline const QColor PillTextColor("#1F1500");

} // namespace CalendarShellTheme
