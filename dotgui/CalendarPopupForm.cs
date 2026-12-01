using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DotGui
{
    /// <summary>
    /// Frameless, per-pixel transparent layered popup window implemented with Win32
    /// UpdateLayeredWindow and antialiased GDI+ rendering onto a 32-bit premultiplied DIB section.
    /// </summary>
    public class CalendarPopupForm : Form
    {
        private LayeredRenderer _renderer;
        private Font _pillFont;
        private Font _monthFont;
        private Font _yearFont;
        private Font _weekdayFont;
        private Font _dayFont;
        private Font _dayBoldFont;
        private Bitmap _watermarkBitmap;
        private Icon _ownedIcon;
        private Timer _hoverTimer;
        private Timer _glitterTimer;
        private readonly Stopwatch _hoverStopwatch = new Stopwatch();
        private readonly CalendarGlitterEffect _glitterEffect = new CalendarGlitterEffect();

        private string _actionButtonText = "Today";

        // Calendar display & selection state
        private int _displayYear;
        private int _displayMonth;
        private DateTime _selectedDate;
        private int _hoveredDay;

        // Interaction & animation state
        private bool _isDragging;
        private NativeMethods.POINT _dragStartCursorScreen;
        private Point _dragStartWindowPos;

        private bool _isCloseHovered;
        private bool _isClosePressed;

        private bool _isPrevHovered;
        private bool _isPrevPressed;

        private bool _isNextHovered;
        private bool _isNextPressed;

        private bool _isPillHovered;
        private bool _isPillPressed;
        private float _pillHoverProgress;
        private float _hoverAnimStart;
        private float _hoverAnimTarget;

        private bool _isTrackingMouseLeave;

        /// <summary>
        /// Raised when the user clicks the bottom yellow pill button.
        /// </summary>
        public event EventHandler ActionButtonClicked;

        public CalendarPopupForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            ShowIcon = true;
            KeyPreview = true;
            Text = "dotgui";

            _ownedIcon = TryLoadAppIcon();
            if (_ownedIcon != null)
            {
                Icon = _ownedIcon;
            }

            ClientSize = new Size(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);
            MinimumSize = new Size(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);
            MaximumSize = new Size(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);

            _pillFont = CreatePillFont();
            _monthFont = CreateSegoeFont(14.5f, FontStyle.Bold);
            _yearFont = CreateSegoeFont(16.5f, FontStyle.Bold);
            _weekdayFont = CreateSegoeFont(8.5f, FontStyle.Bold);
            _dayFont = CreateSemiboldOrBoldFont(10.5f, FontStyle.Regular);
            _dayBoldFont = CreateSegoeFont(10.5f, FontStyle.Bold);
            _watermarkBitmap = TryLoadWatermarkBitmap();

            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;
            _selectedDate = today;

            _hoverTimer = new Timer
            {
                Interval = 15
            };
            _hoverTimer.Tick += OnHoverTimerTick;

            _glitterTimer = new Timer
            {
                Interval = CalendarGlitterThemeInterval()
            };
            _glitterTimer.Tick += OnGlitterTimerTick;
        }

        private static int CalendarGlitterThemeInterval()
        {
            return CalendarPopupTheme.GlitterFrameIntervalMs;
        }

        /// <summary>
        /// Gets or sets the text displayed inside the bottom overlapping yellow pill button.
        /// </summary>
        public string ActionButtonText
        {
            get => _actionButtonText;
            set
            {
                string next = value ?? string.Empty;
                if (_actionButtonText == next) return;
                _actionButtonText = next;
                if (IsHandleCreated)
                {
                    Redraw();
                }
            }
        }

        /// <summary>
        /// Bounds of the clean middle content region inside the dark body where custom calendar
        /// grids or interactive cells can be drawn.
        /// </summary>
        public RectangleF ContentBounds => CalendarPopupTheme.ContentRect;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style = (cp.Style & ~(NativeMethods.WS_CAPTION
                                        | NativeMethods.WS_THICKFRAME
                                        | NativeMethods.WS_BORDER
                                        | NativeMethods.WS_DLGFRAME))
                           | NativeMethods.WS_POPUP
                           | NativeMethods.WS_CLIPSIBLINGS
                           | NativeMethods.WS_CLIPCHILDREN;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            if (_renderer == null)
            {
                _renderer = new LayeredRenderer(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);
            }

            Redraw();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Redraw();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Prevent WinForms from painting a solid background over the layered window.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Rendering is performed via UpdateLayeredWindow onto the 32-bit DIB section.
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape:
                    Close();
                    return true;

                case Keys.Left:
                    NavigateMonth(-1);
                    return true;

                case Keys.Right:
                    NavigateMonth(1);
                    return true;

                case Keys.Up:
                    NavigateYear(1);
                    return true;

                case Keys.Down:
                    NavigateYear(-1);
                    return true;

                case Keys.Space:
                case Keys.Home:
                    if (!IsRepeatKeyMessage(msg))
                    {
                        OnActionButtonClick();
                    }
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static bool IsRepeatKeyMessage(Message msg)
        {
            if (msg.Msg != NativeMethods.WM_KEYDOWN && msg.Msg != NativeMethods.WM_SYSKEYDOWN)
            {
                return false;
            }

            return (msg.LParam.ToInt64() & 0x40000000L) != 0;
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case NativeMethods.WM_ERASEBKGND:
                    m.Result = (IntPtr)1;
                    return;

                case NativeMethods.WM_KEYDOWN:
                    if ((int)m.WParam == NativeMethods.VK_ESCAPE)
                    {
                        Close();
                        m.Result = IntPtr.Zero;
                        return;
                    }
                    break;

                case NativeMethods.WM_LBUTTONDOWN:
                    HandleLeftButtonDown(PointFromLParam(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_MOUSEMOVE:
                    HandleMouseMove(PointFromLParam(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_LBUTTONUP:
                    HandleLeftButtonUp(PointFromLParam(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_CAPTURECHANGED:
                    HandleCaptureChanged();
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_MOUSELEAVE:
                    HandleMouseLeave();
                    m.Result = IntPtr.Zero;
                    return;
            }

            base.WndProc(ref m);
        }

        /// <summary>
        /// Renders the middle content region inside the dark body (weekday row, day grid, and glitter).
        /// </summary>
        protected virtual void PaintContent(Graphics g, RectangleF contentRect)
        {
            PaintWeekdayHeader(g);
            PaintGridDivider(g);
            PaintDayGrid(g);
        }

        /// <summary>
        /// Hit-tests custom interactive elements inside the content region.
        /// </summary>
        protected virtual bool HitTestContent(PointF pt)
        {
            if (TryHitTestDayCell(pt, out int day))
            {
                _selectedDate = new DateTime(_displayYear, _displayMonth, day);
                Redraw();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Invoked when the bottom yellow pill button is clicked.
        /// Jumps to the current local month/year, focuses today's date cell, and triggers the glitter burst.
        /// </summary>
        protected virtual void OnActionButtonClick()
        {
            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;
            _selectedDate = today;

            RectangleF todayPillRect = GetDayPillRectForDate(today.Year, today.Month, today.Day);
            _glitterEffect.Start(todayPillRect);
            _glitterTimer.Start();

            Redraw();
            ActionButtonClicked?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Re-renders the popup onto the 32-bit premultiplied ARGB DIB section and updates the window.
        /// </summary>
        protected void Redraw()
        {
            if (_renderer == null || !IsHandleCreated || IsDisposed) return;
            _renderer.RenderAndCommit(Handle, null, PaintPopup);
        }

        /// <summary>
        /// Renders the complete popup visual tree into the supplied high-quality Graphics context.
        /// </summary>
        internal void PaintPopup(Graphics g)
        {
            PaintCardShadow(g);
            PaintMainBody(g);
            PaintContent(g, CalendarPopupTheme.ContentRect);
            PaintHeader(g);
            PaintRingsAndGrommets(g);
            PaintHeaderControls(g);
            PaintCloseButton(g);
            PaintActionPill(g);
        }

        private void PaintCardShadow(Graphics g)
        {
            RectangleF card = CalendarPopupTheme.CardRect;

            for (int i = CalendarPopupTheme.CardShadowLayers; i >= 1; i--)
            {
                double ratio = i / (double)CalendarPopupTheme.CardShadowLayers;
                float spread = (float)(CalendarPopupTheme.CardShadowMaxSpread * ratio);
                int alpha = (int)Math.Round(Math.Pow(1.0 - ratio, 2.0) * CalendarPopupTheme.CardShadowBaseAlpha);
                if (alpha <= 0) continue;

                RectangleF shadowRect = RectangleF.FromLTRB(
                    card.Left - 0.85f * spread,
                    card.Top - 0.45f * spread + CalendarPopupTheme.CardShadowOffsetY,
                    card.Right + 0.85f * spread,
                    card.Bottom + spread + CalendarPopupTheme.CardShadowOffsetY);

                float cornerRadius = CalendarPopupTheme.CardRadius + 0.45f * spread;

                using (GraphicsPath path = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, cornerRadius))
                using (var brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        private void PaintMainBody(Graphics g)
        {
            RectangleF body = CalendarPopupTheme.BodyRect;

            using (GraphicsPath bodyPath = CalendarPopupTheme.CreateRoundedRectPath(
                body,
                0f,
                0f,
                CalendarPopupTheme.CardRadius,
                CalendarPopupTheme.CardRadius))
            {
                using (var bodyBrush = new LinearGradientBrush(
                    new PointF(body.Left, body.Top),
                    new PointF(body.Left, body.Bottom),
                    CalendarPopupTheme.BodyGradientTop,
                    CalendarPopupTheme.BodyGradientBottom))
                {
                    bodyBrush.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(bodyBrush, bodyPath);
                }

                // 1px subtle top seam highlight at y = 124.5 + faded logo watermark behind calendar text
                GraphicsState saved = g.Save();
                g.SetClip(bodyPath);
                using (var seamPen = new Pen(CalendarPopupTheme.BodyTopSeamHighlight, 1.0f))
                {
                    g.DrawLine(seamPen, body.Left, body.Top + 0.5f, body.Right, body.Top + 0.5f);
                }
                PaintWatermark(g);
                g.Restore(saved);
            }

            // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
            const float inset = 0.6f;
            float left = body.Left + inset;
            float right = body.Right - inset;
            float bottom = body.Bottom - inset;
            float radius = CalendarPopupTheme.CardRadius - inset;

            using (var borderPath = new GraphicsPath())
            {
                borderPath.AddLine(right, body.Top, right, bottom - radius);
                borderPath.AddArc(right - radius * 2f, bottom - radius * 2f, radius * 2f, radius * 2f, 0f, 90f);
                borderPath.AddArc(left, bottom - radius * 2f, radius * 2f, radius * 2f, 90f, 90f);
                borderPath.AddLine(left, bottom - radius, left, body.Top);

                using (var borderPen = new Pen(CalendarPopupTheme.BodyInnerBorder, 1.0f))
                {
                    g.DrawPath(borderPen, borderPath);
                }
            }
        }

        private void PaintWatermark(Graphics g)
        {
            if (_watermarkBitmap == null) return;

            float size = CalendarPopupTheme.WatermarkSize;
            var destRect = new Rectangle(
                (int)Math.Round(CalendarPopupTheme.WatermarkCenter.X - size * 0.5f),
                (int)Math.Round(CalendarPopupTheme.WatermarkCenter.Y - size * 0.5f),
                (int)Math.Round(size),
                (int)Math.Round(size));

            var matrix = new ColorMatrix
            {
                Matrix00 = 1f,
                Matrix11 = 1f,
                Matrix22 = 1f,
                Matrix33 = CalendarPopupTheme.WatermarkOpacity,
                Matrix44 = 1f
            };

            using (var attrs = new ImageAttributes())
            {
                attrs.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                g.DrawImage(
                    _watermarkBitmap,
                    destRect,
                    0,
                    0,
                    _watermarkBitmap.Width,
                    _watermarkBitmap.Height,
                    GraphicsUnit.Pixel,
                    attrs);
            }
        }

        private void PaintHeaderControls(Graphics g)
        {
            PaintNavArrowButton(g, CalendarPopupTheme.PrevButtonRect, -1, _isPrevHovered, _isPrevPressed);
            PaintNavArrowButton(g, CalendarPopupTheme.NextButtonRect, 1, _isNextHovered, _isNextPressed);

            string monthName = CultureInfo.InvariantCulture.DateTimeFormat
                .GetMonthName(_displayMonth)
                .ToUpperInvariant();
            string yearText = _displayYear.ToString(CultureInfo.InvariantCulture);

            using (var monthFormat = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                DrawShadowedText(
                    g,
                    monthName,
                    _monthFont,
                    CalendarPopupTheme.HeaderTextColor,
                    CalendarPopupTheme.HeaderTextShadowColor,
                    CalendarPopupTheme.MonthLabelRect,
                    monthFormat);
            }

            using (var yearFormat = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Far,
                LineAlignment = StringAlignment.Center
            })
            {
                DrawShadowedText(
                    g,
                    yearText,
                    _yearFont,
                    CalendarPopupTheme.HeaderTextColor,
                    CalendarPopupTheme.HeaderTextShadowColor,
                    CalendarPopupTheme.YearLabelRect,
                    yearFormat);
            }
        }

        private static void DrawShadowedText(
            Graphics g,
            string text,
            Font font,
            Color textColor,
            Color shadowColor,
            RectangleF bounds,
            StringFormat format)
        {
            RectangleF shadowBounds = bounds;
            shadowBounds.Offset(0f, 1.0f);

            using (var shadowBrush = new SolidBrush(shadowColor))
            using (var textBrush = new SolidBrush(textColor))
            {
                g.DrawString(text, font, shadowBrush, shadowBounds, format);
                g.DrawString(text, font, textBrush, bounds, format);
            }
        }

        private static void PaintNavArrowButton(
            Graphics g,
            RectangleF rc,
            int direction,
            bool isHovered,
            bool isPressed)
        {
            bool isPressedVisual = isPressed && isHovered;

            if (isPressedVisual)
            {
                using (var fillBrush = new SolidBrush(CalendarPopupTheme.NavPressedFill))
                {
                    g.FillEllipse(fillBrush, rc);
                }
            }
            else if (isHovered)
            {
                using (var fillBrush = new SolidBrush(CalendarPopupTheme.NavHoverFill))
                {
                    g.FillEllipse(fillBrush, rc);
                }

                var borderRect = new RectangleF(rc.Left + 0.5f, rc.Top + 0.5f, rc.Width - 1.0f, rc.Height - 1.0f);
                using (var borderPen = new Pen(CalendarPopupTheme.NavHoverBorder, 1.0f))
                {
                    g.DrawEllipse(borderPen, borderRect);
                }
            }

            int glyphAlpha = isPressedVisual ? 250 : (isHovered ? 245 : 210);
            float offsetY = isPressedVisual ? 0.5f : 0f;
            float cx = rc.Left + rc.Width * 0.5f + (direction < 0 ? -0.5f : 0.5f);
            float cy = rc.Top + rc.Height * 0.5f + offsetY;

            const float halfH = 5.0f;
            const float halfW = 3.0f;

            PointF[] chevron = direction < 0
                ? new[]
                {
                    new PointF(cx + halfW, cy - halfH),
                    new PointF(cx - halfW, cy),
                    new PointF(cx + halfW, cy + halfH)
                }
                : new[]
                {
                    new PointF(cx - halfW, cy - halfH),
                    new PointF(cx + halfW, cy),
                    new PointF(cx - halfW, cy + halfH)
                };

            using (var glyphPen = new Pen(Color.FromArgb(glyphAlpha, 255, 255, 255), 2.0f))
            {
                glyphPen.StartCap = LineCap.Round;
                glyphPen.EndCap = LineCap.Round;
                glyphPen.LineJoin = LineJoin.Round;
                g.DrawLines(glyphPen, chevron);
            }
        }

        private void PaintWeekdayHeader(Graphics g)
        {
            RectangleF rowRect = CalendarPopupTheme.WeekdayHeaderRect;
            float colWidth = rowRect.Width / CalendarPopupTheme.GridColumns;

            using (var format = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            using (var sundayBrush = new SolidBrush(CalendarPopupTheme.SundayTextColor))
            using (var weekdayBrush = new SolidBrush(CalendarPopupTheme.WeekdayLabelColor))
            {
                for (int col = 0; col < CalendarPopupTheme.GridColumns; col++)
                {
                    var cellRect = new RectangleF(rowRect.Left + col * colWidth, rowRect.Top, colWidth, rowRect.Height);
                    Brush brush = (col == 0) ? sundayBrush : weekdayBrush;
                    g.DrawString(CalendarPopupTheme.WeekdayNames[col], _weekdayFont, brush, cellRect, format);
                }
            }
        }

        private static void PaintGridDivider(Graphics g)
        {
            using (var dividerPen = new Pen(CalendarPopupTheme.GridDividerColor, 1.0f))
            {
                g.DrawLine(
                    dividerPen,
                    CalendarPopupTheme.DayGridRect.Left + 8f,
                    CalendarPopupTheme.GridDividerY,
                    CalendarPopupTheme.DayGridRect.Right - 8f,
                    CalendarPopupTheme.GridDividerY);
            }
        }

        private void PaintDayGrid(Graphics g)
        {
            DateTime today = DateTime.Today;
            int daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);
            int firstDayColumn = (int)new DateTime(_displayYear, _displayMonth, 1).DayOfWeek;
            bool isCurrentMonth = (_displayYear == today.Year && _displayMonth == today.Month);

            using (var format = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                for (int day = 1; day <= daysInMonth; day++)
                {
                    int cellIndex = firstDayColumn + (day - 1);
                    int row = cellIndex / CalendarPopupTheme.GridColumns;
                    int col = cellIndex % CalendarPopupTheme.GridColumns;
                    RectangleF pillRect = GetDayPillRect(row, col);

                    bool isSunday = (col == 0);
                    bool isToday = isCurrentMonth && (day == today.Day);
                    bool isSelected = (_displayYear == _selectedDate.Year
                                       && _displayMonth == _selectedDate.Month
                                       && day == _selectedDate.Day);
                    bool isHovered = (_hoveredDay == day);

                    if (isToday)
                    {
                        int fillAlpha = isSelected ? 54 : (isHovered ? 42 : 30);
                        int borderAlpha = isSelected ? 245 : (isHovered ? 220 : 185);
                        float borderWidth = isSelected ? 1.8f : 1.5f;

                        using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(
                            pillRect,
                            CalendarPopupTheme.DayCellPillRadius))
                        {
                            using (var fillBrush = new SolidBrush(Color.FromArgb(fillAlpha, CalendarPopupTheme.TodayAccentColor)))
                            {
                                g.FillPath(fillBrush, pillPath);
                            }

                            using (var borderPen = new Pen(Color.FromArgb(borderAlpha, CalendarPopupTheme.TodayAccentColor), borderWidth))
                            {
                                g.DrawPath(borderPen, pillPath);
                            }
                        }

                        if (_glitterEffect.IsActive)
                        {
                            _glitterEffect.PaintGlowAndShimmer(g);
                        }
                    }
                    else if (isSelected)
                    {
                        Color fillColor = isHovered
                            ? Color.FromArgb(40, 255, 255, 255)
                            : CalendarPopupTheme.SelectedDayFill;
                        Color borderColor = isHovered
                            ? Color.FromArgb(155, 255, 255, 255)
                            : CalendarPopupTheme.SelectedDayBorder;

                        using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(
                            pillRect,
                            CalendarPopupTheme.DayCellPillRadius))
                        {
                            using (var fillBrush = new SolidBrush(fillColor))
                            {
                                g.FillPath(fillBrush, pillPath);
                            }

                            using (var borderPen = new Pen(borderColor, 1.35f))
                            {
                                g.DrawPath(borderPen, pillPath);
                            }
                        }
                    }
                    else if (isHovered)
                    {
                        Color fillColor = isSunday ? CalendarPopupTheme.SundayHoverFill : CalendarPopupTheme.DayHoverFill;
                        Color borderColor = isSunday ? CalendarPopupTheme.SundayHoverBorder : CalendarPopupTheme.DayHoverBorder;

                        using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(
                            pillRect,
                            CalendarPopupTheme.DayCellPillRadius))
                        {
                            using (var fillBrush = new SolidBrush(fillColor))
                            {
                                g.FillPath(fillBrush, pillPath);
                            }

                            using (var borderPen = new Pen(borderColor, 1.0f))
                            {
                                g.DrawPath(borderPen, pillPath);
                            }
                        }
                    }

                    Color textColor = isToday
                        ? CalendarPopupTheme.TodayTextColor
                        : (isSunday ? CalendarPopupTheme.SundayTextColor : CalendarPopupTheme.DayTextColor);
                    Font font = (isToday || isSelected) ? _dayBoldFont : _dayFont;

                    using (var textBrush = new SolidBrush(textColor))
                    {
                        g.DrawString(day.ToString(CultureInfo.InvariantCulture), font, textBrush, pillRect, format);
                    }
                }
            }

            if (isCurrentMonth && _glitterEffect.IsActive)
            {
                _glitterEffect.PaintSparkles(g);
            }
        }

        private void PaintHeader(Graphics g)
        {
            RectangleF header = CalendarPopupTheme.HeaderRect;

            using (GraphicsPath headerPath = CalendarPopupTheme.CreateRoundedRectPath(
                header,
                CalendarPopupTheme.CardRadius,
                CalendarPopupTheme.CardRadius,
                0f,
                0f))
            {
                using (var headerBrush = new LinearGradientBrush(
                    new PointF(header.Left, header.Top),
                    new PointF(header.Left, header.Bottom),
                    CalendarPopupTheme.HeaderStop0,
                    CalendarPopupTheme.HeaderStop100))
                {
                    headerBrush.WrapMode = WrapMode.TileFlipXY;
                    headerBrush.InterpolationColors = new ColorBlend
                    {
                        Positions = new[] { 0.00f, 0.55f, 1.00f },
                        Colors = new[]
                        {
                            CalendarPopupTheme.HeaderStop0,
                            CalendarPopupTheme.HeaderStop55,
                            CalendarPopupTheme.HeaderStop100
                        }
                    };
                    g.FillPath(headerBrush, headerPath);
                }

                // Bottom divider seam at y = 123.5
                GraphicsState saved = g.Save();
                g.SetClip(headerPath);
                using (var seamPen = new Pen(CalendarPopupTheme.HeaderBottomSeam, 1.2f))
                {
                    g.DrawLine(seamPen, header.Left, header.Bottom - 0.5f, header.Right, header.Bottom - 0.5f);
                }
                g.Restore(saved);
            }

            // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
            const float inset = 0.75f;
            float left = header.Left + inset;
            float top = header.Top + inset;
            float right = header.Right - inset;
            float radius = CalendarPopupTheme.CardRadius - inset;

            using (var glossPath = new GraphicsPath())
            {
                glossPath.AddArc(left, top, radius * 2f, radius * 2f, 180f, 90f);
                glossPath.AddArc(right - radius * 2f, top, radius * 2f, radius * 2f, 270f, 90f);

                using (var glossPen = new Pen(CalendarPopupTheme.HeaderTopGloss, 1.3f))
                {
                    glossPen.StartCap = LineCap.Round;
                    glossPen.EndCap = LineCap.Round;
                    g.DrawPath(glossPen, glossPath);
                }
            }
        }

        private void PaintRingsAndGrommets(Graphics g)
        {
            RectangleF card = CalendarPopupTheme.CardRect;
            float span = card.Width - 2f * CalendarPopupTheme.RingHorizontalInset;
            float step = span / (CalendarPopupTheme.RingCount - 1);

            float ringTop = card.Top - CalendarPopupTheme.RingProtrudeTop;
            float grommetY = card.Top + CalendarPopupTheme.RingPenetrate;
            float ringBottom = grommetY + 2.5f;

            for (int i = 0; i < CalendarPopupTheme.RingCount; i++)
            {
                float cx = card.Left + CalendarPopupTheme.RingHorizontalInset + i * step;

                // 1. Cast shadow onto header
                var shadowRect = new RectangleF(cx - 8.5f, card.Top + 1.0f, 18.0f, 24.0f);
                using (GraphicsPath shadowPath = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, 9.0f))
                using (var shadowBrush = new SolidBrush(CalendarPopupTheme.RingShadowColor))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }

                // 2. Grommet outer recessed rim
                float rimR = CalendarPopupTheme.GrommetRimRadius;
                var rimRect = new RectangleF(cx - rimR, grommetY - rimR, rimR * 2f, rimR * 2f);
                using (var rimBrush = new LinearGradientBrush(
                    new PointF(cx, grommetY - rimR),
                    new PointF(cx, grommetY + rimR),
                    CalendarPopupTheme.GrommetRimTop,
                    CalendarPopupTheme.GrommetRimBottom))
                {
                    rimBrush.WrapMode = WrapMode.TileFlipXY;
                    g.FillEllipse(rimBrush, rimRect);
                }

                // 3. Dark hole interior with radial gradient (center shifted y + 1.5)
                float holeR = CalendarPopupTheme.GrommetHoleRadius;
                var holeRect = new RectangleF(cx - holeR, grommetY - holeR, holeR * 2f, holeR * 2f);
                using (var holePath = new GraphicsPath())
                {
                    holePath.AddEllipse(holeRect);
                    using (var holeBrush = new PathGradientBrush(holePath))
                    {
                        holeBrush.CenterPoint = new PointF(cx, grommetY + 1.5f);
                        // PathGradientBrush positions map 0.0 (boundary) -> 1.0 (CenterPoint)
                        holeBrush.InterpolationColors = new ColorBlend
                        {
                            Positions = new[] { 0.00f, 0.25f, 1.00f },
                            Colors = new[]
                            {
                                CalendarPopupTheme.HoleEdgeColor,
                                CalendarPopupTheme.HoleMidColor,
                                CalendarPopupTheme.HoleCenterColor
                            }
                        };
                        g.FillPath(holeBrush, holePath);
                    }
                }

                // 4. Vertical metallic ring capsule
                float ringLeft = cx - CalendarPopupTheme.RingWidth * 0.5f;
                var ringRect = new RectangleF(ringLeft, ringTop, CalendarPopupTheme.RingWidth, ringBottom - ringTop);
                using (GraphicsPath ringPath = CalendarPopupTheme.CreateRoundedRectPath(ringRect, CalendarPopupTheme.RingWidth * 0.5f))
                {
                    // 4a. Horizontal cylindrical metallic gradient
                    using (var cylBrush = new LinearGradientBrush(
                        new PointF(ringLeft, ringTop),
                        new PointF(ringLeft + CalendarPopupTheme.RingWidth, ringTop),
                        CalendarPopupTheme.RingCylColors[0],
                        CalendarPopupTheme.RingCylColors[5]))
                    {
                        cylBrush.WrapMode = WrapMode.TileFlipXY;
                        cylBrush.InterpolationColors = new ColorBlend
                        {
                            Positions = CalendarPopupTheme.RingCylPositions,
                            Colors = CalendarPopupTheme.RingCylColors
                        };
                        g.FillPath(cylBrush, ringPath);
                    }

                    // 4b. Vertical depth overlay
                    using (var depthBrush = new LinearGradientBrush(
                        new PointF(ringLeft, ringTop),
                        new PointF(ringLeft, ringBottom),
                        CalendarPopupTheme.RingDepthColors[0],
                        CalendarPopupTheme.RingDepthColors[3]))
                    {
                        depthBrush.WrapMode = WrapMode.TileFlipXY;
                        depthBrush.InterpolationColors = new ColorBlend
                        {
                            Positions = CalendarPopupTheme.RingDepthPositions,
                            Colors = CalendarPopupTheme.RingDepthColors
                        };
                        g.FillPath(depthBrush, ringPath);
                    }

                    // 4c. Specular highlight line clipped inside capsule
                    GraphicsState saved = g.Save();
                    g.SetClip(ringPath);

                    float specX = ringLeft + CalendarPopupTheme.RingWidth * 0.34f;
                    float specTop = ringTop + 3.5f;
                    float specBottom = ringBottom - 4.0f;

                    using (var specBrush = new LinearGradientBrush(
                        new PointF(specX, specTop),
                        new PointF(specX, specBottom),
                        Color.FromArgb(200, 255, 255, 255),
                        Color.FromArgb(20, 255, 255, 255)))
                    {
                        specBrush.WrapMode = WrapMode.TileFlipXY;
                        specBrush.InterpolationColors = new ColorBlend
                        {
                            Positions = new[] { 0.00f, 0.50f, 1.00f },
                            Colors = new[]
                            {
                                Color.FromArgb(200, 255, 255, 255),
                                Color.FromArgb(130, 255, 255, 255),
                                Color.FromArgb(20, 255, 255, 255)
                            }
                        };

                        using (var specPen = new Pen(specBrush, 1.4f))
                        {
                            specPen.StartCap = LineCap.Round;
                            specPen.EndCap = LineCap.Round;
                            g.DrawLine(specPen, specX, specTop, specX, specBottom);
                        }
                    }

                    g.Restore(saved);

                    // 4d. Outer contour
                    using (var contourPen = new Pen(CalendarPopupTheme.RingOutlineColor, 0.9f))
                    {
                        g.DrawPath(contourPen, ringPath);
                    }
                }
            }
        }

        private void PaintCloseButton(Graphics g)
        {
            RectangleF rc = CalendarPopupTheme.CloseButtonRect;
            bool isPressedVisual = _isClosePressed && _isCloseHovered;

            if (isPressedVisual)
            {
                using (var fillBrush = new SolidBrush(CalendarPopupTheme.ClosePressedFill))
                {
                    g.FillEllipse(fillBrush, rc);
                }
            }
            else if (_isCloseHovered)
            {
                using (var fillBrush = new SolidBrush(CalendarPopupTheme.CloseHoverFill))
                {
                    g.FillEllipse(fillBrush, rc);
                }

                var borderRect = new RectangleF(rc.Left + 0.5f, rc.Top + 0.5f, rc.Width - 1.0f, rc.Height - 1.0f);
                using (var borderPen = new Pen(CalendarPopupTheme.CloseHoverBorder, 1.0f))
                {
                    g.DrawEllipse(borderPen, borderRect);
                }
            }

            int glyphAlpha = isPressedVisual ? 245 : (_isCloseHovered ? 235 : 170);
            float offsetY = isPressedVisual ? 0.5f : 0f;

            float x1 = rc.Left + CalendarPopupTheme.CloseGlyphInset;
            float x2 = rc.Right - CalendarPopupTheme.CloseGlyphInset;
            float y1 = rc.Top + CalendarPopupTheme.CloseGlyphInset + offsetY;
            float y2 = rc.Bottom - CalendarPopupTheme.CloseGlyphInset + offsetY;

            using (var glyphPen = new Pen(Color.FromArgb(glyphAlpha, 255, 255, 255), CalendarPopupTheme.CloseGlyphStroke))
            {
                glyphPen.StartCap = LineCap.Round;
                glyphPen.EndCap = LineCap.Round;
                g.DrawLine(glyphPen, x1, y1, x2, y2);
                g.DrawLine(glyphPen, x2, y1, x1, y2);
            }
        }

        private void PaintActionPill(Graphics g)
        {
            bool isPressedVisual = _isPillPressed && _isPillHovered;
            RectangleF pill = CalendarPopupTheme.PillRect;
            if (isPressedVisual)
            {
                pill.Offset(0f, CalendarPopupTheme.PillPressOffsetY);
            }

            // 1. Multi-layer drop shadow underneath
            int layers = isPressedVisual ? 8 : 13;
            float maxSpread = isPressedVisual ? 7.0f : 13.0f;
            float offsetY = isPressedVisual ? 3.0f : 7.0f;
            double baseAlpha = isPressedVisual ? 24.0 : 28.0;

            for (int i = layers; i >= 1; i--)
            {
                double ratio = i / (double)layers;
                float spread = (float)(maxSpread * ratio);
                int alpha = (int)Math.Round(Math.Pow(1.0 - ratio, 2.0) * baseAlpha);
                if (alpha <= 0) continue;

                RectangleF shadowRect = RectangleF.FromLTRB(
                    pill.Left - 0.75f * spread,
                    pill.Top - 0.35f * spread + offsetY,
                    pill.Right + 0.75f * spread,
                    pill.Bottom + spread + offsetY);

                float shadowRadius = CalendarPopupTheme.PillRadius + 0.5f * spread;

                using (GraphicsPath shadowPath = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, shadowRadius))
                using (var shadowBrush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }
            }

            // 2. Pill body gradient fill
            Color stop0;
            Color stop48;
            Color stop100;

            if (isPressedVisual)
            {
                stop0 = CalendarPopupTheme.PillPressedStop0;
                stop48 = CalendarPopupTheme.PillPressedStop48;
                stop100 = CalendarPopupTheme.PillPressedStop100;
            }
            else
            {
                stop0 = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalStop0, CalendarPopupTheme.PillHoverStop0, _pillHoverProgress);
                stop48 = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalStop48, CalendarPopupTheme.PillHoverStop48, _pillHoverProgress);
                stop100 = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalStop100, CalendarPopupTheme.PillHoverStop100, _pillHoverProgress);
            }

            using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(pill, CalendarPopupTheme.PillRadius))
            using (var fillBrush = new LinearGradientBrush(
                new PointF(pill.Left, pill.Top),
                new PointF(pill.Left, pill.Bottom),
                stop0,
                stop100))
            {
                fillBrush.WrapMode = WrapMode.TileFlipXY;
                fillBrush.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0.00f, 0.48f, 1.00f },
                    Colors = new[] { stop0, stop48, stop100 }
                };
                g.FillPath(fillBrush, pillPath);
            }

            // 3. Top inner specular rim (1px inset, 1.4px stroke)
            int specAlpha = isPressedVisual ? 80 : 145;
            var specRect = new RectangleF(pill.Left + 1.0f, pill.Top + 1.0f, pill.Width - 2.0f, pill.Height - 2.0f);
            using (GraphicsPath specPath = CalendarPopupTheme.CreateRoundedRectPath(specRect, CalendarPopupTheme.PillRadius - 1.0f))
            using (var specBrush = new LinearGradientBrush(
                new PointF(specRect.Left, specRect.Top),
                new PointF(specRect.Left, specRect.Bottom),
                Color.FromArgb(specAlpha, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255)))
            {
                specBrush.WrapMode = WrapMode.TileFlipXY;
                specBrush.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0.00f, 0.45f, 1.00f },
                    Colors = new[]
                    {
                        Color.FromArgb(specAlpha, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255)
                    }
                };

                using (var specPen = new Pen(specBrush, 1.4f))
                {
                    g.DrawPath(specPen, specPath);
                }
            }

            // 4. Outer border (1.0px RGBA(130, 78, 0, 110))
            var borderRect = new RectangleF(pill.Left + 0.5f, pill.Top + 0.5f, pill.Width - 1.0f, pill.Height - 1.0f);
            using (GraphicsPath borderPath = CalendarPopupTheme.CreateRoundedRectPath(borderRect, CalendarPopupTheme.PillRadius - 0.5f))
            using (var borderPen = new Pen(CalendarPopupTheme.PillBorderColor, 1.0f))
            {
                g.DrawPath(borderPen, borderPath);
            }

            // 5. Centered label text (Segoe UI, 11pt DemiBold/Bold, #1F1500)
            if (!string.IsNullOrEmpty(_actionButtonText))
            {
                using (var textBrush = new SolidBrush(CalendarPopupTheme.PillTextColor))
                using (var format = new StringFormat(StringFormatFlags.NoWrap)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString(_actionButtonText, _pillFont, textBrush, pill, format);
                }
            }
        }

        private void HandleLeftButtonDown(PointF pt)
        {
            if (HitTestCloseButton(pt))
            {
                _isClosePressed = true;
                _isCloseHovered = true;
                NativeMethods.SetCapture(Handle);
                Redraw();
                return;
            }

            if (HitTestPrevButton(pt))
            {
                _isPrevPressed = true;
                _isPrevHovered = true;
                NativeMethods.SetCapture(Handle);
                Redraw();
                return;
            }

            if (HitTestNextButton(pt))
            {
                _isNextPressed = true;
                _isNextHovered = true;
                NativeMethods.SetCapture(Handle);
                Redraw();
                return;
            }

            if (HitTestPillButton(pt))
            {
                _isPillPressed = true;
                _isPillHovered = true;
                NativeMethods.SetCapture(Handle);
                Redraw();
                return;
            }

            if (HitTestContent(pt))
            {
                return;
            }

            if (HitTestHeaderBand(pt))
            {
                _isDragging = true;
                NativeMethods.GetCursorPos(out _dragStartCursorScreen);
                NativeMethods.GetWindowRect(Handle, out NativeMethods.RECT rect);
                _dragStartWindowPos = new Point(rect.Left, rect.Top);
                NativeMethods.SetCapture(Handle);
            }
        }

        private void HandleMouseMove(PointF pt)
        {
            if (_isDragging)
            {
                NativeMethods.GetCursorPos(out NativeMethods.POINT currentCursor);
                int newX = _dragStartWindowPos.X + (currentCursor.X - _dragStartCursorScreen.X);
                int newY = _dragStartWindowPos.Y + (currentCursor.Y - _dragStartCursorScreen.Y);

                NativeMethods.SetWindowPos(
                    Handle,
                    IntPtr.Zero,
                    newX,
                    newY,
                    0,
                    0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                return;
            }

            EnsureMouseLeaveTracking();

            bool closeHover = HitTestCloseButton(pt);
            bool prevHover = HitTestPrevButton(pt);
            bool nextHover = HitTestNextButton(pt);
            bool pillHover = HitTestPillButton(pt);

            int hoveredDay = 0;
            if (!closeHover && !prevHover && !nextHover && !pillHover)
            {
                TryHitTestDayCell(pt, out hoveredDay);
            }

            bool closeChanged = closeHover != _isCloseHovered;
            bool prevChanged = prevHover != _isPrevHovered;
            bool nextChanged = nextHover != _isNextHovered;
            bool pillChanged = pillHover != _isPillHovered;
            bool dayChanged = hoveredDay != _hoveredDay;

            _isCloseHovered = closeHover;
            _isPrevHovered = prevHover;
            _isNextHovered = nextHover;
            _isPillHovered = pillHover;
            _hoveredDay = hoveredDay;

            bool isInteractive = _isCloseHovered || _isPrevHovered || _isNextHovered || _isPillHovered || _hoveredDay > 0;
            Cursor = isInteractive ? Cursors.Hand : Cursors.Default;

            if (pillChanged)
            {
                StartPillHoverAnimation();
            }

            if (closeChanged || prevChanged || nextChanged || dayChanged || (_isPillPressed && pillChanged))
            {
                Redraw();
            }
        }

        private void HandleLeftButtonUp(PointF pt)
        {
            if (_isDragging)
            {
                _isDragging = false;
                NativeMethods.ReleaseCapture();
                return;
            }

            if (_isClosePressed)
            {
                bool shouldClose = HitTestCloseButton(pt);
                _isClosePressed = false;
                _isCloseHovered = shouldClose;
                NativeMethods.ReleaseCapture();
                Redraw();

                if (shouldClose)
                {
                    Close();
                }
                return;
            }

            if (_isPrevPressed)
            {
                bool shouldNavigate = HitTestPrevButton(pt);
                _isPrevPressed = false;
                _isPrevHovered = shouldNavigate;
                NativeMethods.ReleaseCapture();
                if (shouldNavigate)
                {
                    NavigateMonth(-1);
                }
                else
                {
                    Redraw();
                }
                return;
            }

            if (_isNextPressed)
            {
                bool shouldNavigate = HitTestNextButton(pt);
                _isNextPressed = false;
                _isNextHovered = shouldNavigate;
                NativeMethods.ReleaseCapture();
                if (shouldNavigate)
                {
                    NavigateMonth(1);
                }
                else
                {
                    Redraw();
                }
                return;
            }

            if (_isPillPressed)
            {
                bool shouldInvoke = HitTestPillButton(pt);
                _isPillPressed = false;
                bool hoverChanged = _isPillHovered != shouldInvoke;
                _isPillHovered = shouldInvoke;
                NativeMethods.ReleaseCapture();
                if (hoverChanged)
                {
                    StartPillHoverAnimation();
                }
                Redraw();

                if (shouldInvoke)
                {
                    OnActionButtonClick();
                }
            }
        }

        private void HandleCaptureChanged()
        {
            if (!_isDragging && !_isClosePressed && !_isPrevPressed && !_isNextPressed && !_isPillPressed) return;

            _isDragging = false;
            _isClosePressed = false;
            _isPrevPressed = false;
            _isNextPressed = false;
            _isPillPressed = false;
            Redraw();
        }

        private void HandleMouseLeave()
        {
            _isTrackingMouseLeave = false;

            bool closeChanged = _isCloseHovered;
            bool prevChanged = _isPrevHovered;
            bool nextChanged = _isNextHovered;
            bool pillChanged = _isPillHovered;
            bool dayChanged = _hoveredDay != 0;

            _isCloseHovered = false;
            _isPrevHovered = false;
            _isNextHovered = false;
            _isPillHovered = false;
            _hoveredDay = 0;
            Cursor = Cursors.Default;

            if (pillChanged)
            {
                StartPillHoverAnimation();
            }

            if (closeChanged || prevChanged || nextChanged || dayChanged)
            {
                Redraw();
            }
        }

        private void NavigateMonth(int delta)
        {
            int targetYear = _displayYear;
            int targetMonth = _displayMonth + delta;

            while (targetMonth < 1)
            {
                targetMonth += 12;
                targetYear--;
            }

            while (targetMonth > 12)
            {
                targetMonth -= 12;
                targetYear++;
            }

            NavigateToMonthYear(targetYear, targetMonth);
        }

        private void NavigateYear(int deltaYears)
        {
            int targetYear = Math.Max(1, Math.Min(9999, _displayYear + deltaYears));
            NavigateToMonthYear(targetYear, _displayMonth);
        }

        private void NavigateToMonthYear(int targetYear, int targetMonth)
        {
            if (targetYear < 1 || targetYear > 9999 || targetMonth < 1 || targetMonth > 12)
            {
                return;
            }

            if (targetYear == _displayYear && targetMonth == _displayMonth)
            {
                return;
            }

            if (_selectedDate.Year == _displayYear && _selectedDate.Month == _displayMonth)
            {
                int clampedDay = Math.Min(_selectedDate.Day, DateTime.DaysInMonth(targetYear, targetMonth));
                _selectedDate = new DateTime(targetYear, targetMonth, clampedDay);
            }

            _displayYear = targetYear;
            _displayMonth = targetMonth;
            _hoveredDay = 0;

            DateTime today = DateTime.Today;
            if (_glitterEffect.IsActive && (_displayYear != today.Year || _displayMonth != today.Month))
            {
                _glitterEffect.Stop();
                _glitterTimer.Stop();
            }

            Redraw();
        }

        private void EnsureMouseLeaveTracking()
        {
            if (_isTrackingMouseLeave || !IsHandleCreated) return;

            var tme = new NativeMethods.TRACKMOUSEEVENT
            {
                cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.TRACKMOUSEEVENT)),
                dwFlags = NativeMethods.TME_LEAVE,
                hwndTrack = Handle,
                dwHoverTime = 0
            };

            _isTrackingMouseLeave = NativeMethods.TrackMouseEvent(ref tme);
        }

        private void StartPillHoverAnimation()
        {
            _hoverAnimStart = _pillHoverProgress;
            _hoverAnimTarget = _isPillHovered ? 1.0f : 0.0f;
            _hoverStopwatch.Restart();
            _hoverTimer.Start();
        }

        private void OnHoverTimerTick(object sender, EventArgs e)
        {
            double elapsedMs = _hoverStopwatch.Elapsed.TotalMilliseconds;
            float linearT = Math.Min(1.0f, (float)(elapsedMs / CalendarPopupTheme.HoverAnimationDurationMs));
            float easedT = 1.0f - (1.0f - linearT) * (1.0f - linearT);

            _pillHoverProgress = _hoverAnimStart + (_hoverAnimTarget - _hoverAnimStart) * easedT;

            if (linearT >= 1.0f)
            {
                _pillHoverProgress = _hoverAnimTarget;
                _hoverTimer.Stop();
            }

            Redraw();
        }

        private void OnGlitterTimerTick(object sender, EventArgs e)
        {
            if (!_glitterEffect.Update())
            {
                _glitterTimer.Stop();
            }

            Redraw();
        }

        private static RectangleF GetDayPillRect(int row, int col)
        {
            float colWidth = CalendarPopupTheme.DayGridRect.Width / CalendarPopupTheme.GridColumns;
            float rowHeight = CalendarPopupTheme.DayGridRect.Height / CalendarPopupTheme.GridRows;
            float pillSize = CalendarPopupTheme.DayCellPillSize;

            float cellLeft = CalendarPopupTheme.DayGridRect.Left + col * colWidth;
            float cellTop = CalendarPopupTheme.DayGridRect.Top + row * rowHeight;

            return new RectangleF(
                cellLeft + (colWidth - pillSize) * 0.5f,
                cellTop + (rowHeight - pillSize) * 0.5f,
                pillSize,
                pillSize);
        }

        private static RectangleF GetDayPillRectForDate(int year, int month, int day)
        {
            int firstDayColumn = (int)new DateTime(year, month, 1).DayOfWeek;
            int cellIndex = firstDayColumn + (day - 1);
            int row = cellIndex / CalendarPopupTheme.GridColumns;
            int col = cellIndex % CalendarPopupTheme.GridColumns;
            return GetDayPillRect(row, col);
        }

        private bool TryHitTestDayCell(PointF pt, out int day)
        {
            day = 0;
            RectangleF grid = CalendarPopupTheme.DayGridRect;
            if (!grid.Contains(pt))
            {
                return false;
            }

            float colWidth = grid.Width / CalendarPopupTheme.GridColumns;
            float rowHeight = grid.Height / CalendarPopupTheme.GridRows;
            int col = (int)((pt.X - grid.Left) / colWidth);
            int row = (int)((pt.Y - grid.Top) / rowHeight);

            if (col < 0 || col >= CalendarPopupTheme.GridColumns || row < 0 || row >= CalendarPopupTheme.GridRows)
            {
                return false;
            }

            int firstDayColumn = (int)new DateTime(_displayYear, _displayMonth, 1).DayOfWeek;
            int candidateDay = row * CalendarPopupTheme.GridColumns + col - firstDayColumn + 1;
            int daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);

            if (candidateDay < 1 || candidateDay > daysInMonth)
            {
                return false;
            }

            RectangleF hitRect = GetDayPillRect(row, col);
            hitRect.Inflate(3f, 3f);
            if (!hitRect.Contains(pt))
            {
                return false;
            }

            day = candidateDay;
            return true;
        }

        private static bool HitTestCircle(RectangleF rc, PointF pt)
        {
            float radius = rc.Width * 0.5f;
            float cx = rc.Left + radius;
            float cy = rc.Top + radius;
            float dx = pt.X - cx;
            float dy = pt.Y - cy;
            return (dx * dx + dy * dy) <= (radius * radius);
        }

        /// <summary>
        /// Hit-tests the visible circular shape of the top-right close button.
        /// </summary>
        internal static bool HitTestCloseButton(PointF pt)
        {
            return HitTestCircle(CalendarPopupTheme.CloseButtonRect, pt);
        }

        /// <summary>
        /// Hit-tests the previous-month navigation arrow button in the header.
        /// </summary>
        internal static bool HitTestPrevButton(PointF pt)
        {
            return HitTestCircle(CalendarPopupTheme.PrevButtonRect, pt);
        }

        /// <summary>
        /// Hit-tests the next-month navigation arrow button in the header.
        /// </summary>
        internal static bool HitTestNextButton(PointF pt)
        {
            return HitTestCircle(CalendarPopupTheme.NextButtonRect, pt);
        }

        /// <summary>
        /// Hit-tests the visible rounded stadium shape of the bottom pill button (excluding shadow padding).
        /// </summary>
        internal static bool HitTestPillButton(PointF pt)
        {
            RectangleF pill = CalendarPopupTheme.PillRect;
            float radius = CalendarPopupTheme.PillRadius;

            if (pt.X < pill.Left || pt.X > pill.Right || pt.Y < pill.Top || pt.Y > pill.Bottom)
            {
                return false;
            }

            float leftCenter = pill.Left + radius;
            float rightCenter = pill.Right - radius;
            if (pt.X >= leftCenter && pt.X <= rightCenter)
            {
                return true;
            }

            float cx = pt.X < leftCenter ? leftCenter : rightCenter;
            float cy = pill.Top + radius;
            float dx = pt.X - cx;
            float dy = pt.Y - cy;
            return (dx * dx + dy * dy) <= (radius * radius);
        }

        /// <summary>
        /// Hit-tests the visible red header band (rounded top corners, excluding close and navigation buttons).
        /// </summary>
        internal static bool HitTestHeaderBand(PointF pt)
        {
            RectangleF header = CalendarPopupTheme.HeaderRect;
            if (pt.X < header.Left || pt.X > header.Right || pt.Y < header.Top || pt.Y > header.Bottom)
            {
                return false;
            }

            if (HitTestCloseButton(pt) || HitTestPrevButton(pt) || HitTestNextButton(pt))
            {
                return false;
            }

            float r = CalendarPopupTheme.CardRadius;
            if (pt.Y < header.Top + r)
            {
                if (pt.X < header.Left + r)
                {
                    float dx = pt.X - (header.Left + r);
                    float dy = pt.Y - (header.Top + r);
                    return (dx * dx + dy * dy) <= (r * r);
                }

                if (pt.X > header.Right - r)
                {
                    float dx = pt.X - (header.Right - r);
                    float dy = pt.Y - (header.Top + r);
                    return (dx * dx + dy * dy) <= (r * r);
                }
            }

            return true;
        }

        private static PointF PointFromLParam(IntPtr lParam)
        {
            long raw = lParam.ToInt64();
            int x = unchecked((short)(raw & 0xFFFF));
            int y = unchecked((short)((raw >> 16) & 0xFFFF));
            return new PointF(x, y);
        }

        private static Font CreatePillFont()
        {
            return CreateSemiboldOrBoldFont(11f, FontStyle.Bold);
        }

        private static Font CreateSegoeFont(float sizePt, FontStyle style)
        {
            return new Font("Segoe UI", sizePt, style, GraphicsUnit.Point);
        }

        private static Font CreateSemiboldOrBoldFont(float sizePt, FontStyle fallbackStyle)
        {
            try
            {
                using (var family = new FontFamily("Segoe UI Semibold"))
                {
                    if (family.IsStyleAvailable(FontStyle.Regular))
                    {
                        return new Font("Segoe UI Semibold", sizePt, FontStyle.Regular, GraphicsUnit.Point);
                    }
                }
            }
            catch
            {
                // Fall back to Segoe UI if Segoe UI Semibold is unavailable.
            }

            return new Font("Segoe UI", sizePt, fallbackStyle, GraphicsUnit.Point);
        }

        private static Bitmap TryLoadWatermarkBitmap()
        {
            try
            {
                Assembly assembly = typeof(CalendarPopupForm).Assembly;
                using (Stream stream = assembly.GetManifestResourceStream("DotGui.Assets.dotgui.png"))
                {
                    if (stream != null)
                    {
                        using (var loaded = new Bitmap(stream))
                        {
                            return new Bitmap(loaded);
                        }
                    }
                }
            }
            catch
            {
                // Ignore resource loading failures; calendar text remains crisp without watermark.
            }

            return null;
        }

        private static Icon TryLoadAppIcon()
        {
            try
            {
                string assemblyPath = typeof(CalendarPopupForm).Assembly.Location;
                if (!string.IsNullOrEmpty(assemblyPath))
                {
                    return Icon.ExtractAssociatedIcon(assemblyPath);
                }
            }
            catch
            {
                // Ignore icon extraction errors when running from non-file hosts.
            }

            return null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_hoverTimer != null)
                {
                    _hoverTimer.Stop();
                    _hoverTimer.Dispose();
                    _hoverTimer = null;
                }

                if (_glitterTimer != null)
                {
                    _glitterTimer.Stop();
                    _glitterTimer.Dispose();
                    _glitterTimer = null;
                }

                if (_pillFont != null)
                {
                    _pillFont.Dispose();
                    _pillFont = null;
                }

                if (_monthFont != null)
                {
                    _monthFont.Dispose();
                    _monthFont = null;
                }

                if (_yearFont != null)
                {
                    _yearFont.Dispose();
                    _yearFont = null;
                }

                if (_weekdayFont != null)
                {
                    _weekdayFont.Dispose();
                    _weekdayFont = null;
                }

                if (_dayFont != null)
                {
                    _dayFont.Dispose();
                    _dayFont = null;
                }

                if (_dayBoldFont != null)
                {
                    _dayBoldFont.Dispose();
                    _dayBoldFont = null;
                }

                if (_watermarkBitmap != null)
                {
                    _watermarkBitmap.Dispose();
                    _watermarkBitmap = null;
                }

                if (_ownedIcon != null)
                {
                    _ownedIcon.Dispose();
                    _ownedIcon = null;
                }

                if (_renderer != null)
                {
                    _renderer.Dispose();
                    _renderer = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}
