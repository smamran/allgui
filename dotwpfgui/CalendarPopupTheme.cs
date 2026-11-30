using System.Windows;
using System.Windows.Media;

namespace DotWpfGui;

/// <summary>
/// Central geometry, color palette, and hit-test constants for the layered calendar-card popup.
/// All layout coordinates are expressed in device-independent pixels (96 DPI).
/// </summary>
public static class CalendarPopupTheme
{
    // Window & outer transparent shadow/ring padding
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

    // Header band (top red section)
    public const double HeaderHeight = 78.0;
    public static readonly Rect HeaderRect = new(CardRect.Left, CardRect.Top, CardWidth, HeaderHeight);

    // Dark lower body
    public static readonly Rect BodyRect = new(
        CardRect.Left,
        HeaderRect.Bottom,
        CardWidth,
        CardRect.Bottom - HeaderRect.Bottom);

    // Clean inner content area reserved for extensible custom content
    public static readonly Rect ContentRect = new(56.0, 140.0, 380.0, 385.0);

    // Card outer drop shadow
    public const int CardShadowLayers = 18;
    public const double CardShadowMaxSpread = 24.0;
    public const double CardShadowOffsetY = 10.0;
    public const double CardShadowBaseAlpha = 26.0;

    // Metallic binding rings & grommets
    public const int RingCount = 4;
    public const double RingEdgeInset = 70.0;
    public const double RingWidth = 13.0;
    public const double RingProtrudeTop = 26.0;
    public const double RingPenetrate = 19.0;
    public const double GrommetRadius = 10.5;
    public const double GrommetOuterRimRadius = 12.0;

    // Top-right subtle close ("X") button
    public const double CloseButtonSize = 28.0;
    public const double CloseButtonMargin = 14.0;
    public const double CloseButtonCrossInset = 9.0;
    public const double CloseButtonStrokeThickness = 1.85;

    public static readonly Rect CloseButtonRect = new(
        HeaderRect.Right - CloseButtonMargin - CloseButtonSize,
        HeaderRect.Top + CloseButtonMargin,
        CloseButtonSize,
        CloseButtonSize);

    // Header navigation controls in the lower band of the crimson header (below rings at y <= 77)
    public const double HeaderNavButtonSize = 28.0;
    public const double HeaderControlsCenterY = 99.0;
    public const double HeaderNavPressOffsetY = 0.5;
    public const double HeaderYearRightX = 404.0;

    public static readonly Rect PrevButtonRect = new(
        ContentRect.Left,
        HeaderControlsCenterY - HeaderNavButtonSize * 0.5,
        HeaderNavButtonSize,
        HeaderNavButtonSize);

    public static readonly Rect HeaderMonthRect = new(
        PrevButtonRect.Right + 4.0,
        HeaderControlsCenterY - 18.0,
        132.0,
        36.0);

    public static readonly Rect NextButtonRect = new(
        HeaderMonthRect.Right + 4.0,
        HeaderControlsCenterY - HeaderNavButtonSize * 0.5,
        HeaderNavButtonSize,
        HeaderNavButtonSize);

    // Faded logo watermark centered inside the dark card body
    public static readonly Rect WatermarkRect = new(156.0, 245.0, 180.0, 180.0);
    public const double WatermarkOpacity = 0.12;

    // Monthly calendar grid inside the dark card body (x = 56..436, above Today pill at y = 543)
    public const int CalendarColumns = 7;
    public const int CalendarRows = 6;
    public const double WeekdayHeaderTop = 140.0;
    public const double WeekdayHeaderHeight = 28.0;
    public const double GridDividerY = 173.0;
    public const double GridTop = 180.0;
    public const double GridColumnWidth = 380.0 / CalendarColumns;
    public const double GridRowHeight = 54.0;
    public const double DayPillWidth = 46.0;
    public const double DayPillHeight = 44.0;
    public const double DayPillCornerRadius = 12.0;

    // Bottom overlapping yellow pill button
    public const double PillWidth = 188.0;
    public const double PillHeight = 46.0;
    public const double PillCornerRadius = 23.0;
    public const double PillPressOffsetY = 1.5;

    public static readonly Rect PillRect = new(
        CardRect.Left + (CardRect.Width - PillWidth) * 0.5,
        CardRect.Bottom - PillHeight * 0.5,
        PillWidth,
        PillHeight);

    // Animation durations
    public static readonly TimeSpan PillHoverDuration = TimeSpan.FromMilliseconds(140);
    public static readonly TimeSpan GlitterDuration = TimeSpan.FromMilliseconds(1800);

    // Colors: Dark body
    public static readonly Color BodyGradientTop = Color.FromRgb(0x13, 0x14, 0x18);
    public static readonly Color BodyGradientBottom = Color.FromRgb(0x0B, 0x0C, 0x0F);
    public static readonly Color BodyTopSeamHighlight = Color.FromArgb(14, 255, 255, 255);
    public static readonly Color BodyInnerBorder = Color.FromArgb(20, 255, 255, 255);

    // Colors: Red header
    public static readonly Color HeaderGradientTop = Color.FromRgb(0xE5, 0x39, 0x35);
    public static readonly Color HeaderGradientMid = Color.FromRgb(0xC9, 0x23, 0x20);
    public static readonly Color HeaderGradientBottom = Color.FromRgb(0x9B, 0x15, 0x13);
    public static readonly Color HeaderTopGloss = Color.FromArgb(62, 255, 255, 255);
    public static readonly Color HeaderBottomSeam = Color.FromArgb(165, 0, 0, 0);

    // Colors: Rings & grommets
    public static readonly Color RingCastShadow = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color GrommetRimTop = Color.FromArgb(110, 0, 0, 0);
    public static readonly Color GrommetRimBottom = Color.FromArgb(42, 255, 140, 140);
    public static readonly Color GrommetHoleCenter = Color.FromRgb(0x07, 0x02, 0x03);
    public static readonly Color GrommetHoleMid = Color.FromRgb(0x10, 0x05, 0x06);
    public static readonly Color GrommetHoleEdge = Color.FromRgb(0x29, 0x07, 0x08);

    public static readonly Color RingMetal0 = Color.FromRgb(0x57, 0x5D, 0x66);
    public static readonly Color RingMetal18 = Color.FromRgb(0xBD, 0xC5, 0xCE);
    public static readonly Color RingMetal36 = Color.FromRgb(0xF4, 0xF7, 0xFA);
    public static readonly Color RingMetal56 = Color.FromRgb(0x9A, 0xA2, 0xAC);
    public static readonly Color RingMetal82 = Color.FromRgb(0x67, 0x6E, 0x78);
    public static readonly Color RingMetal100 = Color.FromRgb(0x3B, 0x40, 0x48);

    public static readonly Color RingDepth0 = Color.FromArgb(65, 255, 255, 255);
    public static readonly Color RingDepth22 = Color.FromArgb(10, 255, 255, 255);
    public static readonly Color RingDepth72 = Color.FromArgb(10, 0, 0, 0);
    public static readonly Color RingDepth100 = Color.FromArgb(125, 0, 0, 0);

    public static readonly Color RingSpecularTop = Color.FromArgb(200, 255, 255, 255);
    public static readonly Color RingSpecularMid = Color.FromArgb(130, 255, 255, 255);
    public static readonly Color RingSpecularBottom = Color.FromArgb(20, 255, 255, 255);
    public static readonly Color RingOuterContour = Color.FromArgb(150, 18, 20, 24);

    // Colors: Close button
    public static readonly Color CloseHoverFill = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color CloseHoverBorder = Color.FromArgb(45, 255, 255, 255);
    public static readonly Color ClosePressedFill = Color.FromArgb(95, 0, 0, 0);
    public static readonly Color CloseGlyphNormal = Color.FromArgb(170, 255, 255, 255);
    public static readonly Color CloseGlyphHover = Color.FromArgb(235, 255, 255, 255);
    public static readonly Color CloseGlyphPressed = Color.FromArgb(245, 255, 255, 255);

    // Colors: Yellow pill button
    public static readonly Color PillNormalTop = Color.FromRgb(0xFF, 0xE2, 0x4D);
    public static readonly Color PillNormalMid = Color.FromRgb(0xFF, 0xC2, 0x0E);
    public static readonly Color PillNormalBottom = Color.FromRgb(0xF5, 0x9A, 0x00);

    public static readonly Color PillHoverTop = Color.FromRgb(0xFF, 0xEC, 0x75);
    public static readonly Color PillHoverMid = Color.FromRgb(0xFF, 0xD0, 0x2E);
    public static readonly Color PillHoverBottom = Color.FromRgb(0xFF, 0xAA, 0x00);

    public static readonly Color PillPressedTop = Color.FromRgb(0xF2, 0xAF, 0x00);
    public static readonly Color PillPressedMid = Color.FromRgb(0xE2, 0x93, 0x00);
    public static readonly Color PillPressedBottom = Color.FromRgb(0xCC, 0x7A, 0x00);

    public static readonly Color PillOuterBorder = Color.FromArgb(110, 130, 78, 0);
    public static readonly Color PillTextColor = Color.FromRgb(0x1F, 0x15, 0x00);

    // Colors: Header month/year typography & navigation arrows
    public static readonly Color HeaderTextColor = Colors.White;
    public static readonly Color HeaderTextShadowColor = Color.FromArgb(72, 0, 0, 0);
    public static readonly Color NavHoverFill = Color.FromArgb(52, 0, 0, 0);
    public static readonly Color NavHoverBorder = Color.FromArgb(48, 255, 255, 255);
    public static readonly Color NavPressedFill = Color.FromArgb(92, 0, 0, 0);
    public static readonly Color NavGlyphNormal = Color.FromArgb(220, 255, 255, 255);
    public static readonly Color NavGlyphHover = Color.FromArgb(255, 255, 255, 255);
    public static readonly Color NavGlyphPressed = Color.FromArgb(240, 255, 255, 255);

    // Colors: Calendar grid & Today glitter accents
    public static readonly Color WeekdaySundayColor = Color.FromRgb(0xF8, 0x71, 0x71);
    public static readonly Color WeekdayDefaultColor = Color.FromRgb(0x98, 0xA0, 0xB3);
    public static readonly Color GridDividerColor = Color.FromArgb(18, 255, 255, 255);
    public static readonly Color DaySundayColor = Color.FromRgb(0xF8, 0x71, 0x71);
    public static readonly Color DayDefaultColor = Color.FromRgb(0xF1, 0xF4, 0xF9);
    public static readonly Color DayHoverFill = Color.FromArgb(22, 255, 255, 255);
    public static readonly Color DayHoverBorder = Color.FromArgb(42, 255, 255, 255);
    public static readonly Color DayPressedFill = Color.FromArgb(36, 255, 255, 255);
    public static readonly Color DaySelectedFill = Color.FromArgb(30, 255, 255, 255);
    public static readonly Color DaySelectedBorder = Color.FromArgb(165, 241, 244, 249);
    public static readonly Color TodayAccentColor = Color.FromRgb(0xFF, 0xC1, 0x07);
    public static readonly Color TodayBrightGoldColor = Color.FromRgb(0xFF, 0xE2, 0x4D);
    public static readonly Color TodayCreamWhiteColor = Color.FromRgb(0xFF, 0xF8, 0xDC);
    public static readonly Color TodayFocusFillTop = Color.FromArgb(52, 255, 226, 77);
    public static readonly Color TodayFocusFillBottom = Color.FromArgb(26, 255, 193, 7);
    public static readonly Color TodaySubtleFill = Color.FromArgb(20, 255, 193, 7);
    public static readonly Color TodaySubtleBorder = Color.FromArgb(190, 255, 193, 7);

    /// <summary>
    /// Computes the horizontal center X coordinate for ring index <paramref name="index"/> in [0..3].
    /// </summary>
    public static double GetRingCenterX(int index)
    {
        double first = CardRect.Left + RingEdgeInset;
        double last = CardRect.Right - RingEdgeInset;
        return first + (last - first) * index / (RingCount - 1);
    }

    /// <summary>
    /// Computes the visual pill rectangle for a calendar grid cell at (<paramref name="row"/>, <paramref name="col"/>).
    /// </summary>
    public static Rect GetDayPillRect(int row, int col)
    {
        double slotLeft = ContentRect.Left + col * GridColumnWidth;
        double slotTop = GridTop + row * GridRowHeight;
        double x = slotLeft + (GridColumnWidth - DayPillWidth) * 0.5;
        double y = slotTop + (GridRowHeight - DayPillHeight) * 0.5;
        return new Rect(x, y, DayPillWidth, DayPillHeight);
    }

    /// <summary>
    /// Hit-tests the circular visual area of the top-right close button.
    /// </summary>
    public static bool HitTestCloseButton(Point pt) => HitTestCircle(pt, CloseButtonRect);

    /// <summary>
    /// Hit-tests the circular visual area of the previous-month arrow button.
    /// </summary>
    public static bool HitTestPrevButton(Point pt) => HitTestCircle(pt, PrevButtonRect);

    /// <summary>
    /// Hit-tests the circular visual area of the next-month arrow button.
    /// </summary>
    public static bool HitTestNextButton(Point pt) => HitTestCircle(pt, NextButtonRect);

    /// <summary>
    /// Hit-tests a calendar day cell pill, returning its flat cell index [0..41] or -1 if none.
    /// </summary>
    public static int HitTestDayCellIndex(Point pt)
    {
        for (int row = 0; row < CalendarRows; row++)
        {
            for (int col = 0; col < CalendarColumns; col++)
            {
                if (HitTestRoundedRect(pt, GetDayPillRect(row, col), DayPillCornerRadius))
                {
                    return row * CalendarColumns + col;
                }
            }
        }

        return -1;
    }

    private static bool HitTestCircle(Point pt, Rect rect)
    {
        double cx = rect.Left + rect.Width * 0.5;
        double cy = rect.Top + rect.Height * 0.5;
        double r = rect.Width * 0.5;
        double dx = pt.X - cx;
        double dy = pt.Y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// Hit-tests the visible stadium/pill shape of the bottom action button (excluding shadow padding).
    /// </summary>
    public static bool HitTestPillButton(Point pt, bool isPressed = false)
    {
        Rect rect = isPressed
            ? new Rect(PillRect.Left, PillRect.Top + PillPressOffsetY, PillRect.Width, PillRect.Height)
            : PillRect;

        if (!rect.Contains(pt))
        {
            return false;
        }

        double r = PillCornerRadius;
        double leftCapX = rect.Left + r;
        double rightCapX = rect.Right - r;
        double cy = rect.Top + r;

        if (pt.X >= leftCapX && pt.X <= rightCapX)
        {
            return true;
        }

        double capX = pt.X < leftCapX ? leftCapX : rightCapX;
        double dx = pt.X - capX;
        double dy = pt.Y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// Hit-tests the red header drag band (including its rounded top corners, excluding interactive buttons).
    /// </summary>
    public static bool HitTestHeaderDragArea(Point pt)
    {
        if (!HeaderRect.Contains(pt)
            || HitTestCloseButton(pt)
            || HitTestPrevButton(pt)
            || HitTestNextButton(pt))
        {
            return false;
        }

        double r = CardCornerRadius;
        double topY = HeaderRect.Top + r;
        if (pt.Y >= topY)
        {
            return true;
        }

        double leftX = HeaderRect.Left + r;
        double rightX = HeaderRect.Right - r;
        if (pt.X >= leftX && pt.X <= rightX)
        {
            return true;
        }

        double cx = pt.X < leftX ? leftX : rightX;
        double dx = pt.X - cx;
        double dy = pt.Y - topY;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// Hit-tests the visible opaque card geometry (rounded card body, binding rings, and bottom pill),
    /// excluding outer transparent padding and soft drop-shadow halos.
    /// </summary>
    public static bool HitTestOpaqueVisual(Point pt, bool pillPressed = false)
    {
        if (HitTestRoundedRect(pt, CardRect, CardCornerRadius))
        {
            return true;
        }

        if (HitTestPillButton(pt, pillPressed))
        {
            return true;
        }

        double ringTop = CardRect.Top - RingProtrudeTop;
        double ringBottom = CardRect.Top + RingPenetrate + 2.5;
        double halfRing = RingWidth * 0.5;
        for (int i = 0; i < RingCount; i++)
        {
            double cx = GetRingCenterX(i);
            var ringRect = new Rect(cx - halfRing, ringTop, RingWidth, ringBottom - ringTop);
            if (HitTestRoundedRect(pt, ringRect, halfRing))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HitTestRoundedRect(Point pt, Rect rect, double radius)
    {
        if (!rect.Contains(pt))
        {
            return false;
        }

        double r = Math.Min(radius, Math.Min(rect.Width, rect.Height) * 0.5);
        double innerLeft = rect.Left + r;
        double innerRight = rect.Right - r;
        double innerTop = rect.Top + r;
        double innerBottom = rect.Bottom - r;

        if ((pt.X >= innerLeft && pt.X <= innerRight) || (pt.Y >= innerTop && pt.Y <= innerBottom))
        {
            return true;
        }

        double cx = pt.X < innerLeft ? innerLeft : innerRight;
        double cy = pt.Y < innerTop ? innerTop : innerBottom;
        double dx = pt.X - cx;
        double dy = pt.Y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// Linearly interpolates between two colors channel-by-channel.
    /// </summary>
    public static Color LerpColor(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return Color.FromArgb(
            (byte)Math.Round(a.A + (b.A - a.A) * t),
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }
}
