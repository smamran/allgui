using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DotGui
{
    /// <summary>
    /// Exact geometry, colors, gradient stops, and path helpers for the frameless calendar popup.
    /// </summary>
    internal static class CalendarPopupTheme
    {
        // Window & padding dimensions
        public const int WindowWidth = 492;
        public const int WindowHeight = 622;

        public const float PadLeft = 36f;
        public const float PadTop = 46f;
        public const float PadRight = 36f;
        public const float PadBottom = 56f;

        // Card geometry
        public const float CardWidth = 420f;
        public const float CardHeight = 520f;
        public const float CardRadius = 22f;
        public const float HeaderHeight = 78f;

        public static readonly RectangleF CardRect = new RectangleF(PadLeft, PadTop, CardWidth, CardHeight);
        public static readonly RectangleF HeaderRect = new RectangleF(PadLeft, PadTop, CardWidth, HeaderHeight);
        public static readonly RectangleF BodyRect = new RectangleF(PadLeft, PadTop + HeaderHeight, CardWidth, CardHeight - HeaderHeight);
        public static readonly RectangleF ContentRect = new RectangleF(56f, 140f, 380f, 385f);

        // Card drop shadow
        public const int CardShadowLayers = 18;
        public const float CardShadowMaxSpread = 24f;
        public const float CardShadowOffsetY = 10f;
        public const float CardShadowBaseAlpha = 26f;

        // Dark body colors
        public static readonly Color BodyGradientTop = Color.FromArgb(0x13, 0x14, 0x18);
        public static readonly Color BodyGradientBottom = Color.FromArgb(0x0B, 0x0C, 0x0F);
        public static readonly Color BodyTopSeamHighlight = Color.FromArgb(14, 255, 255, 255);
        public static readonly Color BodyInnerBorder = Color.FromArgb(20, 255, 255, 255);

        // Red header colors
        public static readonly Color HeaderStop0 = Color.FromArgb(0xE5, 0x39, 0x35);
        public static readonly Color HeaderStop55 = Color.FromArgb(0xC9, 0x23, 0x20);
        public static readonly Color HeaderStop100 = Color.FromArgb(0x9B, 0x15, 0x13);
        public static readonly Color HeaderTopGloss = Color.FromArgb(62, 255, 255, 255);
        public static readonly Color HeaderBottomSeam = Color.FromArgb(165, 0, 0, 0);

        // Binding rings & grommets
        public const int RingCount = 4;
        public const float RingHorizontalInset = 70f;
        public const float RingWidth = 13f;
        public const float RingProtrudeTop = 26f;
        public const float RingPenetrate = 19f;
        public const float GrommetRimRadius = 12f;
        public const float GrommetHoleRadius = 10.5f;

        public static readonly Color RingShadowColor = Color.FromArgb(55, 0, 0, 0);
        public static readonly Color GrommetRimTop = Color.FromArgb(110, 0, 0, 0);
        public static readonly Color GrommetRimBottom = Color.FromArgb(42, 255, 140, 140);
        public static readonly Color HoleCenterColor = Color.FromArgb(0x07, 0x02, 0x03);
        public static readonly Color HoleMidColor = Color.FromArgb(0x10, 0x05, 0x06);
        public static readonly Color HoleEdgeColor = Color.FromArgb(0x29, 0x07, 0x08);

        public static readonly float[] RingCylPositions = { 0.00f, 0.18f, 0.36f, 0.56f, 0.82f, 1.00f };
        public static readonly Color[] RingCylColors =
        {
            Color.FromArgb(0x57, 0x5D, 0x66),
            Color.FromArgb(0xBD, 0xC5, 0xCE),
            Color.FromArgb(0xF4, 0xF7, 0xFA),
            Color.FromArgb(0x9A, 0xA2, 0xAC),
            Color.FromArgb(0x67, 0x6E, 0x78),
            Color.FromArgb(0x3B, 0x40, 0x48)
        };

        public static readonly float[] RingDepthPositions = { 0.00f, 0.22f, 0.72f, 1.00f };
        public static readonly Color[] RingDepthColors =
        {
            Color.FromArgb(65, 255, 255, 255),
            Color.FromArgb(10, 255, 255, 255),
            Color.FromArgb(10, 0, 0, 0),
            Color.FromArgb(125, 0, 0, 0)
        };

        public static readonly Color RingOutlineColor = Color.FromArgb(150, 18, 20, 24);

        // Close button
        public const float CloseButtonSize = 28f;
        public const float CloseButtonMargin = 14f;
        public const float CloseGlyphInset = 9f;
        public const float CloseGlyphStroke = 1.85f;

        public static readonly RectangleF CloseButtonRect = new RectangleF(
            HeaderRect.Right - CloseButtonMargin - CloseButtonSize,
            HeaderRect.Top + CloseButtonMargin,
            CloseButtonSize,
            CloseButtonSize);

        public static readonly Color CloseHoverFill = Color.FromArgb(55, 0, 0, 0);
        public static readonly Color CloseHoverBorder = Color.FromArgb(45, 255, 255, 255);
        public static readonly Color ClosePressedFill = Color.FromArgb(95, 0, 0, 0);

        // Bottom pill button
        public const float PillWidth = 188f;
        public const float PillHeight = 46f;
        public const float PillRadius = 23f;
        public const float PillPressOffsetY = 1.5f;
        public const int HoverAnimationDurationMs = 140;

        public static readonly RectangleF PillRect = new RectangleF(
            CardRect.Left + (CardRect.Width - PillWidth) * 0.5f,
            CardRect.Bottom - PillHeight * 0.5f,
            PillWidth,
            PillHeight);

        public static readonly Color PillNormalStop0 = Color.FromArgb(0xFF, 0xE2, 0x4D);
        public static readonly Color PillNormalStop48 = Color.FromArgb(0xFF, 0xC2, 0x0E);
        public static readonly Color PillNormalStop100 = Color.FromArgb(0xF5, 0x9A, 0x00);

        public static readonly Color PillHoverStop0 = Color.FromArgb(0xFF, 0xEC, 0x75);
        public static readonly Color PillHoverStop48 = Color.FromArgb(0xFF, 0xD0, 0x2E);
        public static readonly Color PillHoverStop100 = Color.FromArgb(0xFF, 0xAA, 0x00);

        public static readonly Color PillPressedStop0 = Color.FromArgb(0xF2, 0xAF, 0x00);
        public static readonly Color PillPressedStop48 = Color.FromArgb(0xE2, 0x93, 0x00);
        public static readonly Color PillPressedStop100 = Color.FromArgb(0xCC, 0x7A, 0x00);

        public static readonly Color PillBorderColor = Color.FromArgb(110, 130, 78, 0);
        public static readonly Color PillTextColor = Color.FromArgb(0x1F, 0x15, 0x00);

        // Header month/year & navigation controls (lower band y = 78..120, clear of rings and close button)
        public static readonly RectangleF PrevButtonRect = new RectangleF(54f, 85f, 28f, 28f);
        public static readonly RectangleF MonthLabelRect = new RectangleF(84f, 82f, 136f, 34f);
        public static readonly RectangleF NextButtonRect = new RectangleF(222f, 85f, 28f, 28f);
        public static readonly RectangleF YearLabelRect = new RectangleF(300f, 82f, 104f, 34f);

        public static readonly Color HeaderTextColor = Color.FromArgb(248, 255, 255, 255);
        public static readonly Color HeaderTextShadowColor = Color.FromArgb(80, 0, 0, 0);
        public static readonly Color NavHoverFill = Color.FromArgb(48, 0, 0, 0);
        public static readonly Color NavHoverBorder = Color.FromArgb(42, 255, 255, 255);
        public static readonly Color NavPressedFill = Color.FromArgb(90, 0, 0, 0);

        // Watermark logo
        public static readonly PointF WatermarkCenter = new PointF(246f, 335f);
        public const float WatermarkSize = 180f;
        public const float WatermarkOpacity = 0.105f;

        // Monthly calendar grid
        public const int GridColumns = 7;
        public const int GridRows = 6;
        public static readonly RectangleF WeekdayHeaderRect = new RectangleF(56f, 142f, 380f, 24f);
        public const float GridDividerY = 171f;
        public static readonly RectangleF DayGridRect = new RectangleF(56f, 178f, 380f, 336f);
        public const float DayCellPillSize = 42f;
        public const float DayCellPillRadius = 12f;

        public static readonly string[] WeekdayNames = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };

        public static readonly Color SundayTextColor = Color.FromArgb(0xF8, 0x71, 0x71);
        public static readonly Color WeekdayLabelColor = Color.FromArgb(0x98, 0xA0, 0xB3);
        public static readonly Color DayTextColor = Color.FromArgb(0xF1, 0xF4, 0xF9);
        public static readonly Color GridDividerColor = Color.FromArgb(18, 255, 255, 255);

        public static readonly Color DayHoverFill = Color.FromArgb(22, 255, 255, 255);
        public static readonly Color DayHoverBorder = Color.FromArgb(42, 255, 255, 255);
        public static readonly Color SundayHoverFill = Color.FromArgb(26, 248, 113, 113);
        public static readonly Color SundayHoverBorder = Color.FromArgb(55, 248, 113, 113);

        public static readonly Color SelectedDayFill = Color.FromArgb(28, 255, 255, 255);
        public static readonly Color SelectedDayBorder = Color.FromArgb(120, 255, 255, 255);

        public static readonly Color TodayAccentColor = Color.FromArgb(0xFF, 0xC1, 0x07);
        public static readonly Color TodayTextColor = Color.FromArgb(0xFF, 0xE2, 0x4D);

        // Glitter burst palette & timing
        public const double GlitterDurationMs = 1800.0;
        public const int GlitterFrameIntervalMs = 16;
        public static readonly Color GlitterCreamColor = Color.FromArgb(0xFF, 0xF8, 0xDC);
        public static readonly Color GlitterBrightGoldColor = Color.FromArgb(0xFF, 0xE2, 0x4D);
        public static readonly Color GlitterAmberColor = Color.FromArgb(0xFF, 0xC1, 0x07);

        /// <summary>
        /// Creates a rounded rectangle path with uniform corner radius.
        /// </summary>
        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            return CreateRoundedRectPath(rect, radius, radius, radius, radius);
        }

        /// <summary>
        /// Creates a rounded rectangle path with independent corner radii.
        /// </summary>
        public static GraphicsPath CreateRoundedRectPath(
            RectangleF rect,
            float topLeftRadius,
            float topRightRadius,
            float bottomRightRadius,
            float bottomLeftRadius)
        {
            var path = new GraphicsPath();
            float left = rect.Left;
            float top = rect.Top;
            float right = rect.Right;
            float bottom = rect.Bottom;

            float maxR = Math.Min(rect.Width, rect.Height) * 0.5f;
            float tl = Math.Min(Math.Max(0f, topLeftRadius), maxR);
            float tr = Math.Min(Math.Max(0f, topRightRadius), maxR);
            float br = Math.Min(Math.Max(0f, bottomRightRadius), maxR);
            float bl = Math.Min(Math.Max(0f, bottomLeftRadius), maxR);

            // Top-left corner -> Top edge -> Top-right corner
            if (tl > 0f)
            {
                path.AddArc(left, top, tl * 2f, tl * 2f, 180f, 90f);
            }
            else
            {
                path.AddLine(left, top, right - tr, top);
            }

            if (tr > 0f)
            {
                path.AddArc(right - tr * 2f, top, tr * 2f, tr * 2f, 270f, 90f);
            }
            else if (tl > 0f)
            {
                path.AddLine(left + tl, top, right, top);
            }

            // Right edge -> Bottom-right corner -> Bottom edge -> Bottom-left corner
            if (br > 0f)
            {
                path.AddArc(right - br * 2f, bottom - br * 2f, br * 2f, br * 2f, 0f, 90f);
            }
            else
            {
                path.AddLine(right, top + tr, right, bottom);
            }

            if (bl > 0f)
            {
                path.AddArc(left, bottom - bl * 2f, bl * 2f, bl * 2f, 90f, 90f);
            }
            else if (br > 0f)
            {
                path.AddLine(right - br, bottom, left, bottom);
            }
            else
            {
                path.AddLine(right, bottom, left, bottom);
            }

            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// Resets an existing GraphicsPath in-place to a uniform rounded rectangle without allocation.
        /// </summary>
        public static void ResetRoundedRectPath(GraphicsPath path, RectangleF rect, float radius)
        {
            path.Reset();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) * 0.5f);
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

        /// <summary>
        /// Linearly interpolates between two colors.
        /// </summary>
        public static Color LerpColor(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;

            int alpha = (int)Math.Round(a.A + (b.A - a.A) * t);
            int red = (int)Math.Round(a.R + (b.R - a.R) * t);
            int green = (int)Math.Round(a.G + (b.G - a.G) * t);
            int blue = (int)Math.Round(a.B + (b.B - a.B) * t);

            return Color.FromArgb(alpha, red, green, blue);
        }
    }
}
