using Microsoft.UI;
using Windows.Foundation;
using Windows.UI;

namespace dotwinuigui;

/// <summary>
/// Centralizes exact geometry, colors, gradients, shadow parameters, and hit-testing helpers
/// for the frameless calendar popup card.
/// </summary>
public static class CalendarPopupTheme
{
    // Window & card dimensions (in DIPs at 96 DPI)
    public const double WindowWidth = 492.0;
    public const double WindowHeight = 622.0;

    public const double PaddingLeft = 36.0;
    public const double PaddingTop = 46.0;
    public const double PaddingRight = 36.0;
    public const double PaddingBottom = 56.0;

    public const double CardWidth = 420.0;
    public const double CardHeight = 520.0;
    public const double CardCornerRadius = 22.0;

    public static readonly Rect CardRect = new(PaddingLeft, PaddingTop, CardWidth, CardHeight);
    public static double CardRight => CardRect.X + CardRect.Width;   // 456
    public static double CardBottom => CardRect.Y + CardRect.Height; // 566
    public static double CardCenterX => CardRect.X + CardRect.Width * 0.5; // 246

    // Header band (top 78px of cardRect)
    public const double HeaderHeight = 78.0;
    public static readonly Rect HeaderRect = new(PaddingLeft, PaddingTop, CardWidth, HeaderHeight);
    public static double HeaderBottom => HeaderRect.Y + HeaderRect.Height; // 124

    // Main dark body (y: 124 .. 566, height: 442)
    public static readonly Rect BodyRect = new(PaddingLeft, PaddingTop + HeaderHeight, CardWidth, CardHeight - HeaderHeight);
    public static readonly Rect BodyContentRect = new(56.0, 140.0, 380.0, 385.0);

    // Card outer drop shadow
    public const int CardShadowLayers = 18;
    public const double CardShadowMaxSpread = 24.0;
    public const double CardShadowOffsetY = 10.0;
    public const double CardShadowBaseAlpha = 26.0;

    // Four metallic binding rings & grommets
    public const int RingCount = 4;
    public const double RingInsetX = 70.0;
    public const double RingWidth = 13.0;
    public const double RingCornerRadius = 6.5;
    public const double RingProtrudeTop = 26.0;
    public const double RingPenetrate = 19.0;
    public const double GrommetRadius = 10.5;
    public const double GrommetOuterRadius = 12.0;

    public static double RingTop => CardRect.Y - RingProtrudeTop;       // 20.0
    public static double GrommetY => CardRect.Y + RingPenetrate;        // 65.0
    public static double RingBottom => GrommetY + 2.5;                  // 67.5

    // Top-right close ("X") button
    public const double CloseButtonSize = 28.0;
    public const double CloseButtonMargin = 14.0;
    public const double CloseCrossInset = 9.0;
    public const double CloseCrossStrokeWidth = 1.85;
    public static readonly Rect CloseButtonRect = new(
        PaddingLeft + CardWidth - CloseButtonMargin - CloseButtonSize, // 414
        PaddingTop + CloseButtonMargin,                                // 60
        CloseButtonSize,
        CloseButtonSize);

    // Header lower band: month navigation (< MONTH >) on left, 4-digit year on right
    public const double HeaderNavButtonSize = 28.0;
    public static readonly Rect PrevMonthButtonRect = new(54.0, 86.0, HeaderNavButtonSize, HeaderNavButtonSize);
    public static readonly Rect MonthLabelRect = new(84.0, 84.0, 136.0, 32.0);
    public static readonly Rect NextMonthButtonRect = new(222.0, 86.0, HeaderNavButtonSize, HeaderNavButtonSize);
    public static readonly Rect YearLabelRect = new(320.0, 82.0, 84.0, 36.0);

    // Centered body watermark
    public const double WatermarkCenterX = 246.0;
    public const double WatermarkCenterY = 335.0;
    public const double WatermarkSize = 180.0;
    public const double WatermarkOpacity = 0.12;

    // Calendar grid geometry inside BodyContentArea (380 x 385)
    public const int CalendarColumns = 7;
    public const int CalendarRows = 6;
    public const double WeekdayHeaderHeight = 30.0;
    public const double WeekdayDividerGap = 6.0;
    public const double DayCellHeight = 56.0;
    public const double DayCellPillWidth = 44.0;
    public const double DayCellPillHeight = 42.0;
    public const double DayCellPillRadius = 13.0;
    public const double GlitterDurationSeconds = 1.80;

    // Bottom overlapping yellow pill button
    public const double PillWidth = 188.0;
    public const double PillHeight = 46.0;
    public const double PillRadius = 23.0;
    public const double PillPressedOffsetY = 1.5;
    public const double PillHoverAnimationMs = 140.0;
    public static readonly Rect PillRect = new(
        (PaddingLeft + CardWidth * 0.5) - PillWidth * 0.5, // 152
        (PaddingTop + CardHeight) - PillHeight * 0.5,      // 543
        PillWidth,
        PillHeight);

    // Pill shadow parameters
    public const int PillNormalShadowLayers = 13;
    public const double PillNormalShadowMaxSpread = 13.0;
    public const double PillNormalShadowOffsetY = 7.0;
    public const double PillNormalShadowBaseAlpha = 28.0;

    public const int PillPressedShadowLayers = 8;
    public const double PillPressedShadowMaxSpread = 7.0;
    public const double PillPressedShadowOffsetY = 3.0;
    public const double PillPressedShadowBaseAlpha = 24.0;

    // Palette colors
    public static readonly Color BodyGradientTop = Color.FromArgb(255, 0x13, 0x14, 0x18);
    public static readonly Color BodyGradientBottom = Color.FromArgb(255, 0x0B, 0x0C, 0x0F);
    public static readonly Color BodyTopSeamColor = Color.FromArgb(14, 255, 255, 255);
    public static readonly Color BodyInnerBorderColor = Color.FromArgb(20, 255, 255, 255);

    public static readonly Color HeaderStop0 = Color.FromArgb(255, 0xE5, 0x39, 0x35);
    public static readonly Color HeaderStop55 = Color.FromArgb(255, 0xC9, 0x23, 0x20);
    public static readonly Color HeaderStop100 = Color.FromArgb(255, 0x9B, 0x15, 0x13);
    public static readonly Color HeaderGlossColor = Color.FromArgb(62, 255, 255, 255);
    public static readonly Color HeaderBottomSeamColor = Color.FromArgb(165, 0, 0, 0);

    public static readonly Color RingCastShadowColor = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color GrommetRimTop = Color.FromArgb(110, 0, 0, 0);
    public static readonly Color GrommetRimBottom = Color.FromArgb(42, 255, 140, 140);
    public static readonly Color GrommetHoleStop0 = Color.FromArgb(255, 0x07, 0x02, 0x03);
    public static readonly Color GrommetHoleStop75 = Color.FromArgb(255, 0x10, 0x05, 0x06);
    public static readonly Color GrommetHoleStop100 = Color.FromArgb(255, 0x29, 0x07, 0x08);

    public static readonly Color RingMetalStop0 = Color.FromArgb(255, 0x57, 0x5D, 0x66);
    public static readonly Color RingMetalStop18 = Color.FromArgb(255, 0xBD, 0xC5, 0xCE);
    public static readonly Color RingMetalStop36 = Color.FromArgb(255, 0xF4, 0xF7, 0xFA);
    public static readonly Color RingMetalStop56 = Color.FromArgb(255, 0x9A, 0xA2, 0xAC);
    public static readonly Color RingMetalStop82 = Color.FromArgb(255, 0x67, 0x6E, 0x78);
    public static readonly Color RingMetalStop100 = Color.FromArgb(255, 0x3B, 0x40, 0x48);

    public static readonly Color RingDepthStop0 = Color.FromArgb(65, 255, 255, 255);
    public static readonly Color RingDepthStop22 = Color.FromArgb(10, 255, 255, 255);
    public static readonly Color RingDepthStop72 = Color.FromArgb(10, 0, 0, 0);
    public static readonly Color RingDepthStop100 = Color.FromArgb(125, 0, 0, 0);

    public static readonly Color RingSpecularTop = Color.FromArgb(200, 255, 255, 255);
    public static readonly Color RingSpecularMid = Color.FromArgb(130, 255, 255, 255);
    public static readonly Color RingSpecularBottom = Color.FromArgb(20, 255, 255, 255);
    public static readonly Color RingContourColor = Color.FromArgb(150, 18, 20, 24);

    public static readonly Color CloseHoverFill = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color CloseHoverBorder = Color.FromArgb(45, 255, 255, 255);
    public static readonly Color ClosePressedFill = Color.FromArgb(95, 0, 0, 0);
    public static readonly Color CloseStrokeNormal = Color.FromArgb(170, 255, 255, 255);
    public static readonly Color CloseStrokeHover = Color.FromArgb(235, 255, 255, 255);
    public static readonly Color CloseStrokePressed = Color.FromArgb(245, 255, 255, 255);

    public static readonly Color NavHoverFill = Color.FromArgb(52, 0, 0, 0);
    public static readonly Color NavHoverBorder = Color.FromArgb(48, 255, 255, 255);
    public static readonly Color NavPressedFill = Color.FromArgb(92, 0, 0, 0);
    public static readonly Color NavStrokeNormal = Color.FromArgb(225, 255, 255, 255);
    public static readonly Color NavStrokeHover = Color.FromArgb(255, 255, 255, 255);
    public static readonly Color NavStrokePressed = Color.FromArgb(235, 255, 255, 255);
    public static readonly Color HeaderTextColor = Color.FromArgb(255, 255, 255, 255);

    public static readonly Color SundayCoralColor = Color.FromArgb(255, 0xF8, 0x71, 0x71);
    public static readonly Color WeekdayMutedColor = Color.FromArgb(255, 0x98, 0xA0, 0xB3);
    public static readonly Color DayRegularTextColor = Color.FromArgb(255, 0xF1, 0xF4, 0xF9);
    public static readonly Color GridDividerColor = Color.FromArgb(20, 255, 255, 255);
    public static readonly Color DayHoverFill = Color.FromArgb(24, 255, 255, 255);
    public static readonly Color DayHoverBorder = Color.FromArgb(40, 255, 255, 255);
    public static readonly Color DaySelectedFill = Color.FromArgb(34, 255, 255, 255);
    public static readonly Color DaySelectedBorder = Color.FromArgb(145, 255, 255, 255);
    public static readonly Color TodayAccentColor = Color.FromArgb(255, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayGoldHighlight = Color.FromArgb(255, 0xFF, 0xE2, 0x4D);
    public static readonly Color TodaySparkleCream = Color.FromArgb(255, 0xFF, 0xF8, 0xDC);
    public static readonly Color TodayCellFill = Color.FromArgb(30, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayCellBorder = Color.FromArgb(185, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayFocusedFill = Color.FromArgb(54, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayFocusedBorder = Color.FromArgb(255, 0xFF, 0xC1, 0x07);

    public static readonly Color PillNormalTop = Color.FromArgb(255, 0xFF, 0xE2, 0x4D);
    public static readonly Color PillNormalMid = Color.FromArgb(255, 0xFF, 0xC2, 0x0E);
    public static readonly Color PillNormalBottom = Color.FromArgb(255, 0xF5, 0x9A, 0x00);

    public static readonly Color PillHoverTop = Color.FromArgb(255, 0xFF, 0xEC, 0x75);
    public static readonly Color PillHoverMid = Color.FromArgb(255, 0xFF, 0xD0, 0x2E);
    public static readonly Color PillHoverBottom = Color.FromArgb(255, 0xFF, 0xAA, 0x00);

    public static readonly Color PillPressedTop = Color.FromArgb(255, 0xF2, 0xAF, 0x00);
    public static readonly Color PillPressedMid = Color.FromArgb(255, 0xE2, 0x93, 0x00);
    public static readonly Color PillPressedBottom = Color.FromArgb(255, 0xCC, 0x7A, 0x00);

    public static readonly Color PillBorderColor = Color.FromArgb(110, 130, 78, 0);
    public static readonly Color PillTextColor = Color.FromArgb(255, 0x1F, 0x15, 0x00);

    /// <summary>
    /// Computes the horizontal center of binding ring <paramref name="index"/> (0..3) in window coordinates.
    /// </summary>
    public static double GetRingCenterX(int index)
    {
        double firstX = CardRect.X + RingInsetX;
        double lastX = CardRight - RingInsetX;
        return firstX + (lastX - firstX) * (index / (double)(RingCount - 1));
    }

    /// <summary>
    /// Exact geometric hit test against a rounded rectangle (strictly inside the shape, excluding shadow padding).
    /// </summary>
    public static bool HitTestRoundedRect(Point p, Rect rect, double cornerRadius)
    {
        if (p.X < rect.X || p.X > rect.X + rect.Width || p.Y < rect.Y || p.Y > rect.Y + rect.Height)
        {
            return false;
        }

        double r = Math.Min(cornerRadius, Math.Min(rect.Width, rect.Height) * 0.5);
        double left = rect.X + r;
        double right = rect.X + rect.Width - r;
        double top = rect.Y + r;
        double bottom = rect.Y + rect.Height - r;

        if (p.X >= left && p.X <= right) return true;
        if (p.Y >= top && p.Y <= bottom) return true;

        double cornerX = p.X < left ? left : right;
        double cornerY = p.Y < top ? top : bottom;
        double dx = p.X - cornerX;
        double dy = p.Y - cornerY;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// Exact geometric hit test against a circle.
    /// </summary>
    public static bool HitTestCircle(Point p, double centerX, double centerY, double radius)
    {
        double dx = p.X - centerX;
        double dy = p.Y - centerY;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>
    /// Strict geometric hit test for the top-right close button (28x28 circular hit target).
    /// </summary>
    public static bool HitTestCloseButton(Point p)
    {
        double cx = CloseButtonRect.X + CloseButtonRect.Width * 0.5;
        double cy = CloseButtonRect.Y + CloseButtonRect.Height * 0.5;
        return HitTestCircle(p, cx, cy, CloseButtonSize * 0.5);
    }

    /// <summary>
    /// Strict geometric hit test for the previous-month (&lt;) button (28x28 circular hit target).
    /// </summary>
    public static bool HitTestPrevMonthButton(Point p)
    {
        double cx = PrevMonthButtonRect.X + PrevMonthButtonRect.Width * 0.5;
        double cy = PrevMonthButtonRect.Y + PrevMonthButtonRect.Height * 0.5;
        return HitTestCircle(p, cx, cy, HeaderNavButtonSize * 0.5);
    }

    /// <summary>
    /// Strict geometric hit test for the next-month (&gt;) button (28x28 circular hit target).
    /// </summary>
    public static bool HitTestNextMonthButton(Point p)
    {
        double cx = NextMonthButtonRect.X + NextMonthButtonRect.Width * 0.5;
        double cy = NextMonthButtonRect.Y + NextMonthButtonRect.Height * 0.5;
        return HitTestCircle(p, cx, cy, HeaderNavButtonSize * 0.5);
    }

    /// <summary>
    /// Strict geometric hit test for the bottom overlapping yellow pill button.
    /// </summary>
    public static bool HitTestPillButton(Point p, bool isPressed = false)
    {
        Rect rect = isPressed
            ? new Rect(PillRect.X, PillRect.Y + PillPressedOffsetY, PillRect.Width, PillRect.Height)
            : PillRect;
        return HitTestRoundedRect(p, rect, PillRadius);
    }

    /// <summary>
    /// Strict geometric hit test for the draggable red header band (rounded top corners, square bottom,
    /// excluding close button and month navigation buttons).
    /// </summary>
    public static bool HitTestHeaderDragArea(Point p)
    {
        if (HitTestCloseButton(p) || HitTestPrevMonthButton(p) || HitTestNextMonthButton(p))
        {
            return false;
        }

        if (p.X < HeaderRect.X || p.X > HeaderRect.X + HeaderRect.Width ||
            p.Y < HeaderRect.Y || p.Y > HeaderRect.Y + HeaderRect.Height)
        {
            return false;
        }

        // Bottom part of header has square corners; top part has 22px rounded corners
        if (p.Y >= HeaderRect.Y + CardCornerRadius)
        {
            return true;
        }

        return HitTestRoundedRect(p, CardRect, CardCornerRadius);
    }

    /// <summary>
    /// Returns true if <paramref name="p"/> lies inside any solid interactive chrome shape
    /// (card body, protruding metallic rings, or overlapping bottom pill). Outer transparent padding returns false.
    /// </summary>
    public static bool IsInsidePopupChrome(Point p, bool pillPressed = false)
    {
        if (HitTestRoundedRect(p, CardRect, CardCornerRadius))
        {
            return true;
        }

        if (HitTestPillButton(p, pillPressed))
        {
            return true;
        }

        double ringHeight = RingBottom - RingTop;
        for (int i = 0; i < RingCount; i++)
        {
            double cx = GetRingCenterX(i);
            var ringRect = new Rect(cx - RingWidth * 0.5, RingTop, RingWidth, ringHeight);
            if (HitTestRoundedRect(p, ringRect, RingCornerRadius))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Linearly interpolates between two colors.
    /// </summary>
    public static Color LerpColor(Color from, Color to, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return Color.FromArgb(
            (byte)Math.Round(from.A + (to.A - from.A) * t),
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));
    }
}
