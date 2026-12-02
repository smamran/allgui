using System.Drawing;
using System.Drawing.Drawing2D;

namespace DotWinFormGui;

/// <summary>
/// Centralizes exact geometry constants, color palettes, gradients, and rounded-shape helpers
/// for the layered calendar popup window.
/// </summary>
internal static class CalendarPopupTheme
{
    public const int WindowWidth = 492;
    public const int WindowHeight = 622;

    public const float PadLeft = 36f;
    public const float PadTop = 46f;
    public const float PadRight = 36f;
    public const float PadBottom = 56f;

    public const float CardWidth = 420f;
    public const float CardHeight = 520f;
    public const float CardCornerRadius = 22f;

    public const float HeaderHeight = 78f;
    public const float BodyHeight = 442f; // 520 - 78

    public static readonly RectangleF CardRect = new(PadLeft, PadTop, CardWidth, CardHeight);
    public static readonly RectangleF HeaderRect = new(PadLeft, PadTop, CardWidth, HeaderHeight);
    public static readonly RectangleF BodyRect = new(PadLeft, PadTop + HeaderHeight, CardWidth, BodyHeight);
    public static readonly RectangleF ContentRect = new(56f, 140f, 380f, 385f);

    // Header navigation & title band (cleanly below rings y<=77 and clear of close button x>=414)
    public const float HeaderNavButtonSize = 28f;
    public static readonly RectangleF PrevMonthButtonRect = new(52f, 87f, HeaderNavButtonSize, HeaderNavButtonSize);
    public static readonly RectangleF MonthTitleRect = new(82f, 84f, 142f, 34f);
    public static readonly RectangleF NextMonthButtonRect = new(226f, 87f, HeaderNavButtonSize, HeaderNavButtonSize);
    public static readonly RectangleF YearTitleRect = new(308f, 83f, 96f, 36f);

    // Watermark logo placement inside dark body
    public const float WatermarkCenterX = 246f;
    public const float WatermarkCenterY = 335f;
    public const float WatermarkSize = 180f;
    public const float WatermarkOpacity = 0.12f;

    // Calendar grid geometry inside ContentRect (x = 56..436, y = 140..518, clear of Today pill at y = 543)
    public const int GridColumns = 7;
    public const int GridRows = 6;
    public static readonly RectangleF WeekdayHeaderRect = new(56f, 142f, 380f, 26f);
    public const float GridDividerY = 173f;
    public static readonly RectangleF DayGridRect = new(56f, 180f, 380f, 336f);
    public const float DayCellPillSize = 40f;
    public const float DayCellPillRadius = 12f;

    // Card outer shadow
    public const int CardShadowLayers = 18;
    public const double CardShadowMaxSpread = 24.0;
    public const double CardShadowOffsetY = 10.0;
    public const double CardShadowBaseAlpha = 26.0;

    // Body colors & strokes
    public static readonly Color BodyTopColor = Color.FromArgb(0x13, 0x14, 0x18);
    public static readonly Color BodyBottomColor = Color.FromArgb(0x0B, 0x0C, 0x0F);
    public static readonly Color BodyTopSeamHighlightColor = Color.FromArgb(14, 255, 255, 255);
    public static readonly Color BodyInnerBorderColor = Color.FromArgb(20, 255, 255, 255);

    // Header gradient & strokes
    public static readonly Color HeaderTopColor = Color.FromArgb(0xE5, 0x39, 0x35);
    public static readonly Color HeaderMidColor = Color.FromArgb(0xC9, 0x23, 0x20);
    public static readonly Color HeaderBottomColor = Color.FromArgb(0x9B, 0x15, 0x13);
    public static readonly Color HeaderTopHighlightColor = Color.FromArgb(62, 255, 255, 255);
    public static readonly Color HeaderBottomDividerColor = Color.FromArgb(165, 0, 0, 0);

    // Binding rings & grommets
    public const int RingCount = 4;
    public const float RingHorizontalInset = 70f;
    public const float RingWidth = 13f;
    public const float RingProtrudeTop = 26f;
    public const float RingPenetrate = 19f;
    public const float GrommetOuterRadius = 12f;
    public const float GrommetRadius = 10.5f;
    public const float RingBottomOverhang = 2.5f;

    public static readonly Color RingCastShadowColor = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color GrommetRimTopColor = Color.FromArgb(110, 0, 0, 0);
    public static readonly Color GrommetRimBottomColor = Color.FromArgb(42, 255, 140, 140);
    public static readonly Color GrommetHoleCenterColor = Color.FromArgb(0x07, 0x02, 0x03);
    public static readonly Color GrommetHoleMidColor = Color.FromArgb(0x10, 0x05, 0x06);
    public static readonly Color GrommetHoleEdgeColor = Color.FromArgb(0x29, 0x07, 0x08);
    public static readonly Color RingOuterContourColor = Color.FromArgb(150, 18, 20, 24);

    public static readonly float[] RingHorizontalPositions = [0.00f, 0.18f, 0.36f, 0.56f, 0.82f, 1.00f];
    public static readonly Color[] RingHorizontalColors =
    [
        Color.FromArgb(0x57, 0x5D, 0x66),
        Color.FromArgb(0xBD, 0xC5, 0xCE),
        Color.FromArgb(0xF4, 0xF7, 0xFA),
        Color.FromArgb(0x9A, 0xA2, 0xAC),
        Color.FromArgb(0x67, 0x6E, 0x78),
        Color.FromArgb(0x3B, 0x40, 0x48)
    ];

    public static readonly float[] RingVerticalOverlayPositions = [0.00f, 0.22f, 0.72f, 1.00f];
    public static readonly Color[] RingVerticalOverlayColors =
    [
        Color.FromArgb(65, 255, 255, 255),
        Color.FromArgb(10, 255, 255, 255),
        Color.FromArgb(10, 0, 0, 0),
        Color.FromArgb(125, 0, 0, 0)
    ];

    // Close button
    public const float CloseButtonSize = 28f;
    public const float CloseButtonMargin = 14f;
    public static readonly RectangleF CloseButtonRect = new(
        HeaderRect.Right - CloseButtonMargin - CloseButtonSize,
        HeaderRect.Top + CloseButtonMargin,
        CloseButtonSize,
        CloseButtonSize);

    public static readonly Color CloseHoverFill = Color.FromArgb(55, 0, 0, 0);
    public static readonly Color CloseHoverBorder = Color.FromArgb(45, 255, 255, 255);
    public static readonly Color ClosePressedFill = Color.FromArgb(95, 0, 0, 0);
    public static readonly Color CloseIconNormal = Color.FromArgb(170, 255, 255, 255);
    public static readonly Color CloseIconHover = Color.FromArgb(235, 255, 255, 255);
    public static readonly Color CloseIconPressed = Color.FromArgb(245, 255, 255, 255);

    // Header month/year typography & nav buttons
    public static readonly Color HeaderTitleColor = Color.FromArgb(255, 255, 255, 255);
    public static readonly Color HeaderTitleShadowColor = Color.FromArgb(90, 0, 0, 0);
    public static readonly Color NavHoverFill = Color.FromArgb(52, 0, 0, 0);
    public static readonly Color NavHoverBorder = Color.FromArgb(42, 255, 255, 255);
    public static readonly Color NavPressedFill = Color.FromArgb(90, 0, 0, 0);
    public static readonly Color NavIconNormal = Color.FromArgb(215, 255, 255, 255);
    public static readonly Color NavIconHover = Color.FromArgb(255, 255, 255, 255);
    public static readonly Color NavIconPressed = Color.FromArgb(255, 255, 240, 200);

    // Calendar grid & cell states
    public static readonly string[] WeekdayNames = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];
    public static readonly Color SundayColor = Color.FromArgb(0xF8, 0x71, 0x71);
    public static readonly Color WeekdayMutedColor = Color.FromArgb(0x98, 0xA0, 0xB3);
    public static readonly Color DayTextColor = Color.FromArgb(0xF1, 0xF4, 0xF9);
    public static readonly Color GridDividerColor = Color.FromArgb(20, 255, 255, 255);

    public static readonly Color DayHoverFill = Color.FromArgb(22, 255, 255, 255);
    public static readonly Color DayHoverBorder = Color.FromArgb(38, 255, 255, 255);
    public static readonly Color DaySelectedFill = Color.FromArgb(26, 255, 255, 255);
    public static readonly Color DaySelectedBorder = Color.FromArgb(95, 241, 244, 249);

    // Today highlight & focus ring (#FFC107 / #FFE24D / #FFF8DC)
    public static readonly Color TodayAmber = Color.FromArgb(0xFF, 0xC1, 0x07);
    public static readonly Color TodayBrightGold = Color.FromArgb(0xFF, 0xE2, 0x4D);
    public static readonly Color TodayCornsilk = Color.FromArgb(0xFF, 0xF8, 0xDC);
    public static readonly Color TodaySubtleFill = Color.FromArgb(28, 0xFF, 0xC1, 0x07);
    public static readonly Color TodaySubtleBorder = Color.FromArgb(185, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayFocusedFill = Color.FromArgb(48, 0xFF, 0xC1, 0x07);
    public static readonly Color TodayFocusedBorder = Color.FromArgb(245, 0xFF, 0xC1, 0x07);

    // Today golden glitter burst
    public const float GlitterDurationMs = 1800f;

    // Bottom overlapping pill button
    public const float PillWidth = 188f;
    public const float PillHeight = 46f;
    public const float PillRadius = 23f;
    public const float PillPressedOffsetY = 1.5f;

    public static readonly RectangleF PillButtonRect = new(
        CardRect.Left + (CardRect.Width - PillWidth) / 2f,
        CardRect.Bottom - PillHeight / 2f,
        PillWidth,
        PillHeight);

    public static readonly Color PillNormalTop = Color.FromArgb(0xFF, 0xE2, 0x4D);
    public static readonly Color PillNormalMid = Color.FromArgb(0xFF, 0xC2, 0x0E);
    public static readonly Color PillNormalBottom = Color.FromArgb(0xF5, 0x9A, 0x00);

    public static readonly Color PillHoverTop = Color.FromArgb(0xFF, 0xEC, 0x75);
    public static readonly Color PillHoverMid = Color.FromArgb(0xFF, 0xD0, 0x2E);
    public static readonly Color PillHoverBottom = Color.FromArgb(0xFF, 0xAA, 0x00);

    public static readonly Color PillPressedTop = Color.FromArgb(0xF2, 0xAF, 0x00);
    public static readonly Color PillPressedMid = Color.FromArgb(0xE2, 0x93, 0x00);
    public static readonly Color PillPressedBottom = Color.FromArgb(0xCC, 0x7A, 0x00);

    public static readonly Color PillOuterBorderColor = Color.FromArgb(110, 130, 78, 0);
    public static readonly Color PillTextColor = Color.FromArgb(0x1F, 0x15, 0x00);

    public static float GetRingCenterX(int index)
    {
        float span = CardWidth - 2f * RingHorizontalInset;
        return CardRect.Left + RingHorizontalInset + index * (span / (RingCount - 1));
    }

    public static RectangleF GetDayCellRect(int row, int col)
    {
        float cellW = DayGridRect.Width / GridColumns;
        float cellH = DayGridRect.Height / GridRows;
        return new RectangleF(
            DayGridRect.Left + col * cellW,
            DayGridRect.Top + row * cellH,
            cellW,
            cellH);
    }

    public static RectangleF GetDayCellPillRect(int row, int col)
    {
        RectangleF cell = GetDayCellRect(row, col);
        return new RectangleF(
            cell.Left + (cell.Width - DayCellPillSize) / 2f,
            cell.Top + (cell.Height - DayCellPillSize) / 2f,
            DayCellPillSize,
            DayCellPillSize);
    }

    public static Color LerpColor(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        int alpha = (int)Math.Round(a.A + (b.A - a.A) * t);
        int red = (int)Math.Round(a.R + (b.R - a.R) * t);
        int green = (int)Math.Round(a.G + (b.G - a.G) * t);
        int blue = (int)Math.Round(a.B + (b.B - a.B) * t);
        return Color.FromArgb(alpha, red, green, blue);
    }

    public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
        if (r <= 0.01f)
        {
            path.AddRectangle(rect);
            return path;
        }

        float d = r * 2f;
        path.AddArc(rect.Left, rect.Top, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270f, 90f);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    public static void ResetRoundedRectPath(GraphicsPath path, RectangleF rect, float radius)
    {
        path.Reset();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
        if (r <= 0.01f)
        {
            path.AddRectangle(rect);
            return;
        }

        float d = r * 2f;
        path.AddArc(rect.Left, rect.Top, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270f, 90f);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
    }

    public static GraphicsPath CreateTopRoundedRectPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width / 2f, rect.Height)));
        float d = r * 2f;

        path.AddArc(rect.Left, rect.Top, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270f, 90f);
        path.AddLine(rect.Right, rect.Bottom, rect.Left, rect.Bottom);
        path.CloseFigure();
        return path;
    }

    public static GraphicsPath CreateBottomRoundedRectPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width / 2f, rect.Height)));
        float d = r * 2f;

        path.AddLine(rect.Left, rect.Top, rect.Right, rect.Top);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    public static bool HitTestRoundedRect(PointF pt, RectangleF rect, float radius)
    {
        if (!rect.Contains(pt))
            return false;

        float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
        float innerLeft = rect.Left + r;
        float innerRight = rect.Right - r;
        float innerTop = rect.Top + r;
        float innerBottom = rect.Bottom - r;

        // Inside central cross regions
        if ((pt.X >= innerLeft && pt.X <= innerRight) ||
            (pt.Y >= innerTop && pt.Y <= innerBottom))
        {
            return true;
        }

        // Check nearest corner circle
        float cx = pt.X < innerLeft ? innerLeft : innerRight;
        float cy = pt.Y < innerTop ? innerTop : innerBottom;
        float dx = pt.X - cx;
        float dy = pt.Y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    public static bool HitTestCircle(PointF pt, RectangleF bounds)
    {
        float radius = Math.Min(bounds.Width, bounds.Height) / 2f;
        float cx = bounds.Left + bounds.Width / 2f;
        float cy = bounds.Top + bounds.Height / 2f;
        float dx = pt.X - cx;
        float dy = pt.Y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }
}
