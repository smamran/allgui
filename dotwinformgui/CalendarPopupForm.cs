using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DotWinFormGui;

/// <summary>
/// Frameless, per-pixel transparent layered popup window rendered onto a 32-bit premultiplied
/// ARGB DIB surface via UpdateLayeredWindow.
/// </summary>
public class CalendarPopupForm : Form
{
    private enum CaptureTarget
    {
        None,
        DragWindow,
        CloseButton,
        PrevMonthButton,
        NextMonthButton,
        PillButton,
        DayCell
    }

    private readonly record struct GlitterParticle(
        float Angle,
        float StartRadius,
        float Speed,
        float Size,
        float TwinkleSpeed,
        float Phase,
        float Rotation,
        int ColorIndex);

    private readonly LayeredRenderer _renderer;
    private readonly System.Windows.Forms.Timer _animationTimer;
    private readonly Font _pillFont;
    private readonly Font _monthFont;
    private readonly Font _yearFont;
    private readonly Font _weekdayFont;
    private readonly Font _dayFont;
    private readonly Font _todayDayFont;
    private readonly Bitmap? _watermarkBitmap;
    private readonly Icon _smallIcon;
    private readonly Icon _bigIcon;

    private CaptureTarget _captureTarget;
    private bool _isCloseHovered;
    private bool _isPrevHovered;
    private bool _isNextHovered;
    private bool _isPillHovered;
    private bool _isTrackingMouseLeave;

    private int _displayYear;
    private int _displayMonth;
    private DateOnly _selectedDate;
    private bool _isTodayFocused;
    private int _hoveredDay;
    private int _pressedDay;

    private float _pillHoverProgress;
    private float _pillHoverTarget;
    private long _lastAnimationTickMs;

    private readonly List<GlitterParticle> _glitterParticles = new(24);
    private bool _isGlitterActive;
    private long _glitterStartMs;
    private int _glitterDay;

    private NativeMethods.POINT _dragCursorOrigin;
    private Point _dragWindowOrigin;
    private float _dpiScale = 1.0f;

    private string _actionButtonText = "Today";

    [Category("Appearance")]
    [Description("Text displayed inside the bottom pill action button.")]
    [DefaultValue("Today")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string ActionButtonText
    {
        get => _actionButtonText;
        set
        {
            string normalized = value ?? string.Empty;
            if (string.Equals(_actionButtonText, normalized, StringComparison.Ordinal))
                return;

            _actionButtonText = normalized;
            if (IsHandleCreated)
                RenderLayeredWindow();
        }
    }

    public event EventHandler? ActionButtonClicked;

    public CalendarPopupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        Text = "Calendar Popup";
        KeyPreview = true;

        _dpiScale = GetCurrentDpiScale();
        Size initialSize = ComputePhysicalSize(_dpiScale);
        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;
        Size = initialSize;
        MinimumSize = initialSize;
        MaximumSize = initialSize;
        Location = GetCenteredLocation(initialSize);

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.Opaque,
            true);

        _renderer = new LayeredRenderer(initialSize.Width, initialSize.Height, _dpiScale);
        _pillFont = CreateSegoeFont(11f, preferSemibold: true, FontStyle.Bold);
        _monthFont = CreateSegoeFont(13.5f, preferSemibold: false, FontStyle.Bold);
        _yearFont = CreateSegoeFont(17.5f, preferSemibold: false, FontStyle.Bold);
        _weekdayFont = CreateSegoeFont(9.2f, preferSemibold: true, FontStyle.Bold);
        _dayFont = CreateSegoeFont(11.5f, preferSemibold: true, FontStyle.Bold);
        _todayDayFont = CreateSegoeFont(11.5f, preferSemibold: false, FontStyle.Bold);
        _watermarkBitmap = LoadWatermarkBitmap();
        (_smallIcon, _bigIcon) = IconGenerator.LoadWindowIcons();
        Icon = _bigIcon;

        DateTime today = DateTime.Today;
        _displayYear = today.Year;
        _displayMonth = today.Month;
        _selectedDate = DateOnly.FromDateTime(today);
        _isTodayFocused = true;

        _animationTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animationTimer.Tick += OnAnimationTimerTick;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            const int nonPopupMask = 0x00CF0000; // WS_CAPTION | WS_THICKFRAME | WS_BORDER | WS_DLGFRAME
            cp.Style = (cp.Style & ~nonPopupMask) |
                       NativeMethods.WS_POPUP |
                       NativeMethods.WS_MINIMIZEBOX |
                       NativeMethods.WS_SYSMENU;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_APPWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        NativeMethods.SendMessage(Handle, NativeMethods.WM_SETICON, NativeMethods.ICON_SMALL, _smallIcon.Handle);
        NativeMethods.SendMessage(Handle, NativeMethods.WM_SETICON, NativeMethods.ICON_BIG, _bigIcon.Handle);

        ApplyDpiScale(GetCurrentDpiScale(), centerOnWorkArea: true, targetLocation: null);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        float liveScale = GetCurrentDpiScale();
        if (Math.Abs(liveScale - _dpiScale) > 0.001f)
            ApplyDpiScale(liveScale, centerOnWorkArea: true, targetLocation: null);
        else
            RenderLayeredWindow();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;
        base.OnDpiChanged(e);

        float newScale = e.DeviceDpiNew > 0 ? e.DeviceDpiNew / 96.0f : GetCurrentDpiScale();
        ApplyDpiScale(
            newScale,
            centerOnWorkArea: false,
            targetLocation: new Point(e.SuggestedRectangle.Left, e.SuggestedRectangle.Top));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Layered window contents are managed entirely through UpdateLayeredWindow.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Layered window contents are managed entirely through UpdateLayeredWindow.
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData & Keys.KeyCode) == Keys.Escape)
        {
            Close();
            return true;
        }

        switch (keyData)
        {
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
                    OnActionButtonClicked(EventArgs.Empty);
                }
                return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static bool IsRepeatKeyMessage(Message msg)
    {
        if (msg.Msg is not (NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN))
            return false;

        return (msg.LParam.ToInt64() & 0x40000000L) != 0;
    }

    protected virtual void PaintContent(Graphics g, RectangleF contentRect)
    {
        DrawWatermark(g);
        DrawWeekdayHeader(g);
        DrawCalendarGrid(g);
    }

    protected virtual bool HitTestContent(PointF pt)
    {
        int day = HitTestDayCell(pt);
        if (day <= 0)
            return false;

        _captureTarget = CaptureTarget.DayCell;
        _pressedDay = day;
        _hoveredDay = day;
        NativeMethods.SetCapture(Handle);
        RenderLayeredWindow();
        return true;
    }

    protected virtual void OnActionButtonClicked(EventArgs e)
    {
        JumpToTodayWithGlitter();
        ActionButtonClicked?.Invoke(this, e);
    }

    protected void InvalidateLayered()
    {
        RenderLayeredWindow();
    }

    internal Bitmap CreateDiagnosticsSnapshot()
    {
        _renderer.RenderToSurface(PaintLayeredSurface);
        return _renderer.CreateSnapshotBitmap();
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case NativeMethods.WM_MOUSEMOVE:
                HandleMouseMove(GetLogicalClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_LBUTTONDOWN:
                HandleLeftButtonDown(GetLogicalClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_LBUTTONUP:
                HandleLeftButtonUp(GetLogicalClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_MOUSELEAVE:
                HandleMouseLeave();
                return;

            case NativeMethods.WM_DPICHANGED:
                HandleWmDpiChanged(ref m);
                return;

            case NativeMethods.WM_CAPTURECHANGED:
                if (m.LParam != Handle && _captureTarget != CaptureTarget.None)
                {
                    _captureTarget = CaptureTarget.None;
                    RenderLayeredWindow();
                }
                break;
        }

        base.WndProc(ref m);
    }

    private void HandleMouseMove(PointF pt)
    {
        EnsureMouseLeaveTracking();

        if (_captureTarget == CaptureTarget.DragWindow)
        {
            if (NativeMethods.GetCursorPos(out NativeMethods.POINT cursor))
            {
                int newX = _dragWindowOrigin.X + (cursor.X - _dragCursorOrigin.X);
                int newY = _dragWindowOrigin.Y + (cursor.Y - _dragCursorOrigin.Y);
                NativeMethods.SetWindowPos(
                    Handle,
                    IntPtr.Zero,
                    newX,
                    newY,
                    0,
                    0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
            }
            return;
        }

        bool closeHot = HitTestCloseButton(pt);
        bool prevHot = !closeHot && HitTestPrevMonthButton(pt);
        bool nextHot = !closeHot && !prevHot && HitTestNextMonthButton(pt);
        bool pillHot = !closeHot && !prevHot && !nextHot && HitTestPillButton(pt);
        int dayHot = (!closeHot && !prevHot && !nextHot && !pillHot) ? HitTestDayCell(pt) : 0;

        bool visualChanged = false;

        switch (_captureTarget)
        {
            case CaptureTarget.CloseButton:
                visualChanged = _isCloseHovered != closeHot;
                _isCloseHovered = closeHot;
                prevHot = nextHot = pillHot = false;
                dayHot = 0;
                break;

            case CaptureTarget.PrevMonthButton:
                visualChanged = _isPrevHovered != prevHot;
                _isPrevHovered = prevHot;
                closeHot = nextHot = pillHot = false;
                dayHot = 0;
                break;

            case CaptureTarget.NextMonthButton:
                visualChanged = _isNextHovered != nextHot;
                _isNextHovered = nextHot;
                closeHot = prevHot = pillHot = false;
                dayHot = 0;
                break;

            case CaptureTarget.PillButton:
                visualChanged = _isPillHovered != pillHot;
                _isPillHovered = pillHot;
                closeHot = prevHot = nextHot = false;
                dayHot = 0;
                break;

            case CaptureTarget.DayCell:
                int capturedHotDay = dayHot == _pressedDay ? dayHot : 0;
                visualChanged = _hoveredDay != capturedHotDay;
                _hoveredDay = capturedHotDay;
                closeHot = prevHot = nextHot = pillHot = false;
                dayHot = capturedHotDay;
                break;

            default:
                visualChanged = _isCloseHovered != closeHot ||
                                _isPrevHovered != prevHot ||
                                _isNextHovered != nextHot ||
                                _hoveredDay != dayHot;
                _isCloseHovered = closeHot;
                _isPrevHovered = prevHot;
                _isNextHovered = nextHot;
                _isPillHovered = pillHot;
                _hoveredDay = dayHot;
                break;
        }

        UpdateCursor(closeHot, prevHot, nextHot, pillHot, dayHot > 0);
        SetPillHoverTarget(_captureTarget == CaptureTarget.None && pillHot ? 1f : 0f);

        if (visualChanged)
            RenderLayeredWindow();
    }

    private void HandleLeftButtonDown(PointF pt)
    {
        if (HitTestCloseButton(pt))
        {
            _captureTarget = CaptureTarget.CloseButton;
            _isCloseHovered = true;
            NativeMethods.SetCapture(Handle);
            RenderLayeredWindow();
            return;
        }

        if (HitTestPrevMonthButton(pt))
        {
            _captureTarget = CaptureTarget.PrevMonthButton;
            _isPrevHovered = true;
            NativeMethods.SetCapture(Handle);
            RenderLayeredWindow();
            return;
        }

        if (HitTestNextMonthButton(pt))
        {
            _captureTarget = CaptureTarget.NextMonthButton;
            _isNextHovered = true;
            NativeMethods.SetCapture(Handle);
            RenderLayeredWindow();
            return;
        }

        if (HitTestPillButton(pt))
        {
            _captureTarget = CaptureTarget.PillButton;
            _isPillHovered = true;
            NativeMethods.SetCapture(Handle);
            RenderLayeredWindow();
            return;
        }

        if (HitTestDragHeader(pt))
        {
            if (NativeMethods.GetCursorPos(out _dragCursorOrigin) &&
                NativeMethods.GetWindowRect(Handle, out NativeMethods.RECT winRect))
            {
                _dragWindowOrigin = new Point(winRect.Left, winRect.Top);
                _captureTarget = CaptureTarget.DragWindow;
                NativeMethods.SetCapture(Handle);
            }
            return;
        }

        _ = HitTestContent(pt);
    }

    private void HandleLeftButtonUp(PointF pt)
    {
        CaptureTarget previous = _captureTarget;
        if (previous == CaptureTarget.None)
            return;

        _captureTarget = CaptureTarget.None;
        NativeMethods.ReleaseCapture();

        switch (previous)
        {
            case CaptureTarget.CloseButton:
            {
                bool insideClose = HitTestCloseButton(pt);
                _isCloseHovered = insideClose;
                RenderLayeredWindow();
                if (insideClose)
                    Close();
                break;
            }

            case CaptureTarget.PrevMonthButton:
            {
                bool insidePrev = HitTestPrevMonthButton(pt);
                _isPrevHovered = insidePrev;
                if (insidePrev)
                    NavigateMonth(-1);
                else
                    RenderLayeredWindow();
                break;
            }

            case CaptureTarget.NextMonthButton:
            {
                bool insideNext = HitTestNextMonthButton(pt);
                _isNextHovered = insideNext;
                if (insideNext)
                    NavigateMonth(1);
                else
                    RenderLayeredWindow();
                break;
            }

            case CaptureTarget.PillButton:
            {
                bool insidePill = HitTestPillButton(pt);
                _isPillHovered = insidePill;
                SetPillHoverTarget(insidePill ? 1f : 0f);
                if (insidePill)
                    OnActionButtonClicked(EventArgs.Empty);
                else
                    RenderLayeredWindow();
                break;
            }

            case CaptureTarget.DayCell:
            {
                int clickedDay = HitTestDayCell(pt);
                int pressedDay = _pressedDay;
                _pressedDay = 0;
                _hoveredDay = clickedDay;
                if (clickedDay > 0 && clickedDay == pressedDay)
                {
                    var clickedDate = new DateOnly(_displayYear, _displayMonth, clickedDay);
                    _selectedDate = clickedDate;
                    _isTodayFocused = clickedDate == DateOnly.FromDateTime(DateTime.Today);
                }
                RenderLayeredWindow();
                break;
            }
        }
    }

    private void HandleMouseLeave()
    {
        _isTrackingMouseLeave = false;
        if (_captureTarget != CaptureTarget.None)
            return;

        bool needsRender = _isCloseHovered || _isPrevHovered || _isNextHovered || _hoveredDay != 0;
        _isCloseHovered = false;
        _isPrevHovered = false;
        _isNextHovered = false;
        _isPillHovered = false;
        _hoveredDay = 0;
        Cursor = Cursors.Default;
        SetPillHoverTarget(0f);

        if (needsRender)
            RenderLayeredWindow();
    }

    private void EnsureMouseLeaveTracking()
    {
        if (_isTrackingMouseLeave || !IsHandleCreated)
            return;

        var tme = new NativeMethods.TRACKMOUSEEVENT
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.TRACKMOUSEEVENT>(),
            dwFlags = NativeMethods.TME_LEAVE,
            hwndTrack = Handle,
            dwHoverTime = 0
        };

        if (NativeMethods.TrackMouseEvent(ref tme))
            _isTrackingMouseLeave = true;
    }

    private void UpdateCursor(bool closeHot, bool prevHot, bool nextHot, bool pillHot, bool dayHot)
    {
        bool showHand = _captureTarget switch
        {
            CaptureTarget.CloseButton => closeHot,
            CaptureTarget.PrevMonthButton => prevHot,
            CaptureTarget.NextMonthButton => nextHot,
            CaptureTarget.PillButton => pillHot,
            CaptureTarget.DayCell => dayHot,
            CaptureTarget.DragWindow => false,
            _ => closeHot || prevHot || nextHot || pillHot || dayHot
        };

        Cursor target = showHand ? Cursors.Hand : Cursors.Default;
        if (Cursor != target)
            Cursor = target;
    }

    private void SetPillHoverTarget(float target)
    {
        if (Math.Abs(_pillHoverTarget - target) < 0.001f)
            return;

        _pillHoverTarget = target;
        _lastAnimationTickMs = Environment.TickCount64;
        if (!_animationTimer.Enabled)
            _animationTimer.Start();
    }

    private void OnAnimationTimerTick(object? sender, EventArgs e)
    {
        const float hoverDurationMs = 140f;
        long now = Environment.TickCount64;
        float elapsed = Math.Max(1f, now - _lastAnimationTickMs);
        _lastAnimationTickMs = now;

        bool hoverAnimating = Math.Abs(_pillHoverProgress - _pillHoverTarget) >= 0.001f;
        if (hoverAnimating)
        {
            float step = elapsed / hoverDurationMs;
            if (_pillHoverProgress < _pillHoverTarget)
                _pillHoverProgress = Math.Min(_pillHoverTarget, _pillHoverProgress + step);
            else if (_pillHoverProgress > _pillHoverTarget)
                _pillHoverProgress = Math.Max(_pillHoverTarget, _pillHoverProgress - step);

            if (Math.Abs(_pillHoverProgress - _pillHoverTarget) < 0.001f)
            {
                _pillHoverProgress = _pillHoverTarget;
                hoverAnimating = false;
            }
        }

        if (_isGlitterActive)
        {
            if (now - _glitterStartMs >= CalendarPopupTheme.GlitterDurationMs)
                _isGlitterActive = false;
        }

        if (!hoverAnimating && !_isGlitterActive)
            _animationTimer.Stop();

        RenderLayeredWindow();
    }

    private void RenderLayeredWindow()
    {
        if (!IsHandleCreated || IsDisposed)
            return;

        Point location = Location;
        if (NativeMethods.GetWindowRect(Handle, out NativeMethods.RECT rect))
            location = new Point(rect.Left, rect.Top);

        _renderer.RenderAndCommit(Handle, location, PaintLayeredSurface);
    }

    private void PaintLayeredSurface(Graphics g)
    {
        DrawCardDropShadow(g);
        DrawMainBody(g);
        PaintContent(g, CalendarPopupTheme.ContentRect);
        DrawRedHeader(g);
        DrawBindingRings(g);
        DrawHeaderControls(g);
        DrawCloseButton(g);
        DrawPillButton(g);
    }

    private static void DrawCardDropShadow(Graphics g)
    {
        RectangleF card = CalendarPopupTheme.CardRect;
        for (int i = CalendarPopupTheme.CardShadowLayers; i >= 1; i--)
        {
            double ratio = i / (double)CalendarPopupTheme.CardShadowLayers;
            double spread = CalendarPopupTheme.CardShadowMaxSpread * ratio;
            double offsetY = CalendarPopupTheme.CardShadowOffsetY;
            int alpha = (int)Math.Round(Math.Pow(1.0 - ratio, 2) * CalendarPopupTheme.CardShadowBaseAlpha);
            if (alpha <= 0)
                continue;

            var shadowRect = new RectangleF(
                (float)(card.Left - 0.85 * spread),
                (float)(card.Top - 0.45 * spread + offsetY),
                (float)(card.Width + 1.70 * spread),
                (float)(card.Height + 1.45 * spread));

            float cornerRadius = (float)(CalendarPopupTheme.CardCornerRadius + 0.45 * spread);
            using GraphicsPath path = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, cornerRadius);
            using var brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(brush, path);
        }
    }

    private static void DrawMainBody(Graphics g)
    {
        RectangleF body = CalendarPopupTheme.BodyRect;
        float radius = CalendarPopupTheme.CardCornerRadius;

        using (GraphicsPath bodyPath = CalendarPopupTheme.CreateBottomRoundedRectPath(body, radius))
        using (var bodyBrush = new LinearGradientBrush(
            body,
            CalendarPopupTheme.BodyTopColor,
            CalendarPopupTheme.BodyBottomColor,
            LinearGradientMode.Vertical))
        {
            bodyBrush.WrapMode = WrapMode.TileFlipXY;
            g.FillPath(bodyBrush, bodyPath);
        }

        // 1px subtle top seam highlight at y = 124.5
        using (var seamPen = new Pen(CalendarPopupTheme.BodyTopSeamHighlightColor, 1.0f))
        {
            g.DrawLine(seamPen, body.Left + 0.6f, body.Top + 0.5f, body.Right - 0.6f, body.Top + 0.5f);
        }

        // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
        const float inset = 0.6f;
        float innerRadius = radius - inset;
        float d = innerRadius * 2f;
        float left = body.Left + inset;
        float right = body.Right - inset;
        float bottom = body.Bottom - inset;

        using var borderPath = new GraphicsPath();
        borderPath.AddLine(left, body.Top, left, bottom - innerRadius);
        borderPath.AddArc(left, bottom - d, d, d, 180f, -90f);
        borderPath.AddArc(right - d, bottom - d, d, d, 90f, -90f);
        borderPath.AddLine(right, bottom - innerRadius, right, body.Top);

        using var borderPen = new Pen(CalendarPopupTheme.BodyInnerBorderColor, 1.0f);
        g.DrawPath(borderPen, borderPath);
    }

    private static void DrawRedHeader(Graphics g)
    {
        RectangleF header = CalendarPopupTheme.HeaderRect;
        float radius = CalendarPopupTheme.CardCornerRadius;

        using (GraphicsPath headerPath = CalendarPopupTheme.CreateTopRoundedRectPath(header, radius))
        using (var headerBrush = new LinearGradientBrush(
            header,
            CalendarPopupTheme.HeaderTopColor,
            CalendarPopupTheme.HeaderBottomColor,
            LinearGradientMode.Vertical))
        {
            headerBrush.WrapMode = WrapMode.TileFlipXY;
            headerBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.55f, 1.00f],
                Colors =
                [
                    CalendarPopupTheme.HeaderTopColor,
                    CalendarPopupTheme.HeaderMidColor,
                    CalendarPopupTheme.HeaderBottomColor
                ]
            };
            g.FillPath(headerBrush, headerPath);
        }

        // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
        const float inset = 0.75f;
        float innerRadius = radius - inset;
        float d = innerRadius * 2f;
        float left = header.Left + inset;
        float top = header.Top + inset;
        float right = header.Right - inset;

        using (var highlightPath = new GraphicsPath())
        using (var highlightPen = new Pen(CalendarPopupTheme.HeaderTopHighlightColor, 1.3f))
        {
            highlightPath.AddArc(left, top, d, d, 180f, 90f);
            highlightPath.AddArc(right - d, top, d, d, 270f, 90f);
            g.DrawPath(highlightPen, highlightPath);
        }

        // Bottom divider seam at y = 123.5 (1.2px stroke)
        using var dividerPen = new Pen(CalendarPopupTheme.HeaderBottomDividerColor, 1.2f);
        g.DrawLine(dividerPen, header.Left, header.Bottom - 0.5f, header.Right, header.Bottom - 0.5f);
    }

    private static void DrawBindingRings(Graphics g)
    {
        float cardTop = CalendarPopupTheme.CardRect.Top;
        float ringTop = cardTop - CalendarPopupTheme.RingProtrudeTop;
        float grommetY = cardTop + CalendarPopupTheme.RingPenetrate;
        float ringBottom = grommetY + CalendarPopupTheme.RingBottomOverhang;
        float ringHeight = ringBottom - ringTop;

        for (int i = 0; i < CalendarPopupTheme.RingCount; i++)
        {
            float cx = CalendarPopupTheme.GetRingCenterX(i);

            // 1. Cast shadow onto header
            var shadowRect = new RectangleF(cx - 8.5f, cardTop + 1.0f, 18.0f, 24.0f);
            using (GraphicsPath shadowPath = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, 9.0f))
            using (var shadowBrush = new SolidBrush(CalendarPopupTheme.RingCastShadowColor))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            // 2. Grommet outer recessed rim
            float rimR = CalendarPopupTheme.GrommetOuterRadius;
            var rimRect = new RectangleF(cx - rimR, grommetY - rimR, rimR * 2f, rimR * 2f);
            using (var rimBrush = new LinearGradientBrush(
                rimRect,
                CalendarPopupTheme.GrommetRimTopColor,
                CalendarPopupTheme.GrommetRimBottomColor,
                LinearGradientMode.Vertical))
            {
                rimBrush.WrapMode = WrapMode.TileFlipXY;
                g.FillEllipse(rimBrush, rimRect);
            }

            // 3. Dark hole interior (radial gradient with center shifted y + 1.5)
            float holeR = CalendarPopupTheme.GrommetRadius;
            var holeRect = new RectangleF(cx - holeR, grommetY - holeR, holeR * 2f, holeR * 2f);
            using (var holePath = new GraphicsPath())
            {
                holePath.AddEllipse(holeRect);
                using var holeBrush = new PathGradientBrush(holePath)
                {
                    CenterPoint = new PointF(cx, grommetY + 1.5f),
                    InterpolationColors = new ColorBlend
                    {
                        Positions = [0.00f, 0.25f, 1.00f],
                        Colors =
                        [
                            CalendarPopupTheme.GrommetHoleEdgeColor,
                            CalendarPopupTheme.GrommetHoleMidColor,
                            CalendarPopupTheme.GrommetHoleCenterColor
                        ]
                    }
                };
                g.FillPath(holeBrush, holePath);
            }

            // 4. Vertical metallic ring capsule
            float ringLeft = cx - CalendarPopupTheme.RingWidth / 2f;
            var ringRect = new RectangleF(ringLeft, ringTop, CalendarPopupTheme.RingWidth, ringHeight);
            using GraphicsPath ringPath = CalendarPopupTheme.CreateRoundedRectPath(ringRect, CalendarPopupTheme.RingWidth / 2f);

            // Horizontal cylindrical gradient
            using (var cylBrush = new LinearGradientBrush(
                ringRect,
                CalendarPopupTheme.RingHorizontalColors[0],
                CalendarPopupTheme.RingHorizontalColors[^1],
                LinearGradientMode.Horizontal))
            {
                cylBrush.WrapMode = WrapMode.TileFlipXY;
                cylBrush.InterpolationColors = new ColorBlend
                {
                    Positions = CalendarPopupTheme.RingHorizontalPositions,
                    Colors = CalendarPopupTheme.RingHorizontalColors
                };
                g.FillPath(cylBrush, ringPath);
            }

            // Vertical depth overlay
            using (var depthBrush = new LinearGradientBrush(
                ringRect,
                CalendarPopupTheme.RingVerticalOverlayColors[0],
                CalendarPopupTheme.RingVerticalOverlayColors[^1],
                LinearGradientMode.Vertical))
            {
                depthBrush.WrapMode = WrapMode.TileFlipXY;
                depthBrush.InterpolationColors = new ColorBlend
                {
                    Positions = CalendarPopupTheme.RingVerticalOverlayPositions,
                    Colors = CalendarPopupTheme.RingVerticalOverlayColors
                };
                g.FillPath(depthBrush, ringPath);
            }

            // Specular highlight line clipped inside capsule
            GraphicsState state = g.Save();
            try
            {
                g.SetClip(ringPath);
                float specX = ringLeft + CalendarPopupTheme.RingWidth * 0.34f;
                float specTop = ringTop + 3.5f;
                float specBottom = ringBottom - 4.0f;
                var specGradientRect = new RectangleF(specX - 1f, specTop, 2f, specBottom - specTop);
                using var specBrush = new LinearGradientBrush(
                    specGradientRect,
                    Color.FromArgb(200, 255, 255, 255),
                    Color.FromArgb(20, 255, 255, 255),
                    LinearGradientMode.Vertical);
                specBrush.WrapMode = WrapMode.TileFlipXY;
                specBrush.InterpolationColors = new ColorBlend
                {
                    Positions = [0.0f, 0.5f, 1.0f],
                    Colors =
                    [
                        Color.FromArgb(200, 255, 255, 255),
                        Color.FromArgb(130, 255, 255, 255),
                        Color.FromArgb(20, 255, 255, 255)
                    ]
                };

                using var specPen = new Pen(specBrush, 1.4f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawLine(specPen, specX, specTop, specX, specBottom);
            }
            finally
            {
                g.Restore(state);
            }

            // Outer contour
            using var contourPen = new Pen(CalendarPopupTheme.RingOuterContourColor, 0.9f);
            g.DrawPath(contourPen, ringPath);
        }
    }

    private void DrawCloseButton(Graphics g)
    {
        RectangleF rect = CalendarPopupTheme.CloseButtonRect;
        bool isPressed = _captureTarget == CaptureTarget.CloseButton && _isCloseHovered;
        bool isHover = !isPressed && _isCloseHovered;

        if (isPressed)
        {
            using var fillBrush = new SolidBrush(CalendarPopupTheme.ClosePressedFill);
            g.FillEllipse(fillBrush, rect);
        }
        else if (isHover)
        {
            using var fillBrush = new SolidBrush(CalendarPopupTheme.CloseHoverFill);
            g.FillEllipse(fillBrush, rect);

            var borderRect = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f);
            using var borderPen = new Pen(CalendarPopupTheme.CloseHoverBorder, 1.0f);
            g.DrawEllipse(borderPen, borderRect);
        }

        Color xColor = isPressed
            ? CalendarPopupTheme.CloseIconPressed
            : isHover
                ? CalendarPopupTheme.CloseIconHover
                : CalendarPopupTheme.CloseIconNormal;

        float yShift = isPressed ? 0.5f : 0f;
        const float inset = 9f;
        float x1 = rect.Left + inset;
        float y1 = rect.Top + inset + yShift;
        float x2 = rect.Right - inset;
        float y2 = rect.Bottom - inset + yShift;

        using var xPen = new Pen(xColor, 1.85f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(xPen, x1, y1, x2, y2);
        g.DrawLine(xPen, x2, y1, x1, y2);
    }

    private void DrawPillButton(Graphics g)
    {
        bool isPressed = _captureTarget == CaptureTarget.PillButton && _isPillHovered;
        RectangleF pillRect = GetCurrentPillRect();

        // Multi-layer drop shadow underneath
        int shadowLayers = isPressed ? 8 : 13;
        double maxSpread = isPressed ? 7.0 : 13.0;
        double offsetY = isPressed ? 3.0 : 7.0;
        double baseAlpha = isPressed ? 24.0 : 28.0;

        for (int i = shadowLayers; i >= 1; i--)
        {
            double ratio = i / (double)shadowLayers;
            double spread = maxSpread * ratio;
            int alpha = (int)Math.Round(Math.Pow(1.0 - ratio, 2) * baseAlpha);
            if (alpha <= 0)
                continue;

            var shadowRect = new RectangleF(
                (float)(pillRect.Left - 0.75 * spread),
                (float)(pillRect.Top - 0.35 * spread + offsetY),
                (float)(pillRect.Width + 1.50 * spread),
                (float)(pillRect.Height + 1.35 * spread));

            float shadowRadius = (float)(CalendarPopupTheme.PillRadius + 0.45 * spread);
            using GraphicsPath shadowPath = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, shadowRadius);
            using var shadowBrush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(shadowBrush, shadowPath);
        }

        // Main pill body fill
        Color topColor;
        Color midColor;
        Color bottomColor;
        if (isPressed)
        {
            topColor = CalendarPopupTheme.PillPressedTop;
            midColor = CalendarPopupTheme.PillPressedMid;
            bottomColor = CalendarPopupTheme.PillPressedBottom;
        }
        else
        {
            topColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalTop, CalendarPopupTheme.PillHoverTop, _pillHoverProgress);
            midColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalMid, CalendarPopupTheme.PillHoverMid, _pillHoverProgress);
            bottomColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalBottom, CalendarPopupTheme.PillHoverBottom, _pillHoverProgress);
        }

        using GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(pillRect, CalendarPopupTheme.PillRadius);
        using (var fillBrush = new LinearGradientBrush(
            pillRect,
            topColor,
            bottomColor,
            LinearGradientMode.Vertical))
        {
            fillBrush.WrapMode = WrapMode.TileFlipXY;
            fillBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.48f, 1.00f],
                Colors = [topColor, midColor, bottomColor]
            };
            g.FillPath(fillBrush, pillPath);
        }

        // Top inner specular rim (1px inset, 1.4px stroke)
        var rimRect = new RectangleF(
            pillRect.X + 1.0f,
            pillRect.Y + 1.0f,
            pillRect.Width - 2.0f,
            pillRect.Height - 2.0f);
        byte rimAlpha = (byte)(isPressed ? 80 : 145);

        using (GraphicsPath rimPath = CalendarPopupTheme.CreateRoundedRectPath(rimRect, CalendarPopupTheme.PillRadius - 1.0f))
        using (var rimBrush = new LinearGradientBrush(
            rimRect,
            Color.FromArgb(rimAlpha, 255, 255, 255),
            Color.FromArgb(0, 255, 255, 255),
            LinearGradientMode.Vertical))
        {
            rimBrush.WrapMode = WrapMode.TileFlipXY;
            rimBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.45f, 1.00f],
                Colors =
                [
                    Color.FromArgb(rimAlpha, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255)
                ]
            };
            using var rimPen = new Pen(rimBrush, 1.4f);
            g.DrawPath(rimPen, rimPath);
        }

        // Outer border
        using (var borderPen = new Pen(CalendarPopupTheme.PillOuterBorderColor, 1.0f))
        {
            g.DrawPath(borderPen, pillPath);
        }

        // Centered label text
        if (!string.IsNullOrEmpty(_actionButtonText))
        {
            using var textBrush = new SolidBrush(CalendarPopupTheme.PillTextColor);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            };
            var textRect = new RectangleF(pillRect.X, pillRect.Y - 0.5f, pillRect.Width, pillRect.Height);
            g.DrawString(_actionButtonText, _pillFont, textBrush, textRect, format);
        }
    }

    private RectangleF GetCurrentPillRect()
    {
        RectangleF rect = CalendarPopupTheme.PillButtonRect;
        if (_captureTarget == CaptureTarget.PillButton && _isPillHovered)
            rect.Y += CalendarPopupTheme.PillPressedOffsetY;
        return rect;
    }

    private static bool HitTestCloseButton(PointF pt)
    {
        return CalendarPopupTheme.HitTestCircle(pt, CalendarPopupTheme.CloseButtonRect);
    }

    private static bool HitTestPrevMonthButton(PointF pt)
    {
        return CalendarPopupTheme.HitTestCircle(pt, CalendarPopupTheme.PrevMonthButtonRect);
    }

    private static bool HitTestNextMonthButton(PointF pt)
    {
        return CalendarPopupTheme.HitTestCircle(pt, CalendarPopupTheme.NextMonthButtonRect);
    }

    private bool HitTestPillButton(PointF pt)
    {
        return CalendarPopupTheme.HitTestRoundedRect(pt, GetCurrentPillRect(), CalendarPopupTheme.PillRadius);
    }

    private static bool HitTestDragHeader(PointF pt)
    {
        RectangleF header = CalendarPopupTheme.HeaderRect;
        if (!header.Contains(pt) ||
            HitTestCloseButton(pt) ||
            HitTestPrevMonthButton(pt) ||
            HitTestNextMonthButton(pt))
        {
            return false;
        }

        float r = CalendarPopupTheme.CardCornerRadius;
        float topCurveBottom = header.Top + r;
        if (pt.Y >= topCurveBottom)
            return true;

        if (pt.X >= header.Left + r && pt.X <= header.Right - r)
            return true;

        float cx = pt.X < header.Left + r ? header.Left + r : header.Right - r;
        float cy = topCurveBottom;
        float dx = pt.X - cx;
        float dy = pt.Y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    private int HitTestDayCell(PointF pt)
    {
        if (!CalendarPopupTheme.DayGridRect.Contains(pt))
            return 0;

        float cellW = CalendarPopupTheme.DayGridRect.Width / CalendarPopupTheme.GridColumns;
        float cellH = CalendarPopupTheme.DayGridRect.Height / CalendarPopupTheme.GridRows;
        int col = Math.Clamp((int)((pt.X - CalendarPopupTheme.DayGridRect.Left) / cellW), 0, CalendarPopupTheme.GridColumns - 1);
        int row = Math.Clamp((int)((pt.Y - CalendarPopupTheme.DayGridRect.Top) / cellH), 0, CalendarPopupTheme.GridRows - 1);

        int firstDayOfWeek = (int)new DateOnly(_displayYear, _displayMonth, 1).DayOfWeek;
        int daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);
        int day = row * CalendarPopupTheme.GridColumns + col - firstDayOfWeek + 1;
        if (day < 1 || day > daysInMonth)
            return 0;

        RectangleF hitRect = CalendarPopupTheme.GetDayCellPillRect(row, col);
        hitRect.Inflate(2f, 2f);
        return CalendarPopupTheme.HitTestRoundedRect(pt, hitRect, CalendarPopupTheme.DayCellPillRadius + 2f) ? day : 0;
    }

    private void NavigateMonth(int delta)
    {
        int totalMonths = (_displayYear * 12 + (_displayMonth - 1)) + delta;
        const int minMonths = 1 * 12;
        const int maxMonths = 9999 * 12 + 11;
        totalMonths = Math.Clamp(totalMonths, minMonths, maxMonths);
        NavigateToMonthYear(totalMonths / 12, (totalMonths % 12) + 1);
    }

    private void NavigateYear(int deltaYears)
    {
        int targetYear = Math.Clamp(_displayYear + deltaYears, 1, 9999);
        NavigateToMonthYear(targetYear, _displayMonth);
    }

    private void NavigateToMonthYear(int targetYear, int targetMonth)
    {
        if (targetYear < 1 || targetYear > 9999 || targetMonth < 1 || targetMonth > 12)
            return;

        if (targetYear == _displayYear && targetMonth == _displayMonth)
            return;

        if (_selectedDate.Year == _displayYear && _selectedDate.Month == _displayMonth)
        {
            int clampedDay = Math.Min(_selectedDate.Day, DateTime.DaysInMonth(targetYear, targetMonth));
            _selectedDate = new DateOnly(targetYear, targetMonth, clampedDay);
            _isTodayFocused = _selectedDate == DateOnly.FromDateTime(DateTime.Today);
        }

        _displayYear = targetYear;
        _displayMonth = targetMonth;
        _hoveredDay = 0;
        _pressedDay = 0;
        _isGlitterActive = false;
        RenderLayeredWindow();
    }

    private void JumpToTodayWithGlitter()
    {
        DateTime today = DateTime.Today;
        _displayYear = today.Year;
        _displayMonth = today.Month;
        _selectedDate = DateOnly.FromDateTime(today);
        _isTodayFocused = true;
        _hoveredDay = 0;
        _pressedDay = 0;

        StartGlitterBurst(today.Day);
        RenderLayeredWindow();
    }

    private void StartGlitterBurst(int todayDay)
    {
        _glitterParticles.Clear();
        const int particleCount = 22;
        for (int i = 0; i < particleCount; i++)
        {
            float baseAngle = (MathF.Tau * i) / particleCount;
            float jitterAngle = (Random.Shared.NextSingle() - 0.5f) * 0.24f;
            float startRadius = 6f + Random.Shared.NextSingle() * 14f;
            float speed = 10f + Random.Shared.NextSingle() * 16f;
            float size = 2.8f + Random.Shared.NextSingle() * 3.8f;
            float twinkleSpeed = 10f + Random.Shared.NextSingle() * 12f;
            float phase = Random.Shared.NextSingle() * MathF.Tau;
            float rotation = Random.Shared.NextSingle() * MathF.PI;
            int colorIndex = i % 3;
            _glitterParticles.Add(new GlitterParticle(
                baseAngle + jitterAngle,
                startRadius,
                speed,
                size,
                twinkleSpeed,
                phase,
                rotation,
                colorIndex));
        }

        _glitterDay = todayDay;
        _glitterStartMs = Environment.TickCount64;
        _isGlitterActive = true;
        _lastAnimationTickMs = _glitterStartMs;
        if (!_animationTimer.Enabled)
            _animationTimer.Start();
    }

    private void DrawHeaderControls(Graphics g)
    {
        bool prevPressed = _captureTarget == CaptureTarget.PrevMonthButton && _isPrevHovered;
        bool prevHover = !prevPressed && _isPrevHovered;
        DrawHeaderNavButton(g, CalendarPopupTheme.PrevMonthButtonRect, isNext: false, prevHover, prevPressed);

        bool nextPressed = _captureTarget == CaptureTarget.NextMonthButton && _isNextHovered;
        bool nextHover = !nextPressed && _isNextHovered;
        DrawHeaderNavButton(g, CalendarPopupTheme.NextMonthButtonRect, isNext: true, nextHover, nextPressed);

        string monthName = CultureInfo.InvariantCulture.DateTimeFormat
            .GetMonthName(_displayMonth)
            .ToUpperInvariant();
        string yearText = _displayYear.ToString("D4", CultureInfo.InvariantCulture);

        using var shadowBrush = new SolidBrush(CalendarPopupTheme.HeaderTitleShadowColor);
        using var titleBrush = new SolidBrush(CalendarPopupTheme.HeaderTitleColor);

        using (var monthFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            RectangleF monthRect = CalendarPopupTheme.MonthTitleRect;
            var monthShadowRect = new RectangleF(monthRect.X, monthRect.Y + 1.0f, monthRect.Width, monthRect.Height);
            g.DrawString(monthName, _monthFont, shadowBrush, monthShadowRect, monthFormat);
            g.DrawString(monthName, _monthFont, titleBrush, monthRect, monthFormat);
        }

        using (var yearFormat = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            RectangleF yearRect = CalendarPopupTheme.YearTitleRect;
            var yearShadowRect = new RectangleF(yearRect.X, yearRect.Y + 1.0f, yearRect.Width, yearRect.Height);
            g.DrawString(yearText, _yearFont, shadowBrush, yearShadowRect, yearFormat);
            g.DrawString(yearText, _yearFont, titleBrush, yearRect, yearFormat);
        }
    }

    private static void DrawHeaderNavButton(Graphics g, RectangleF rect, bool isNext, bool isHover, bool isPressed)
    {
        if (isPressed)
        {
            using var fillBrush = new SolidBrush(CalendarPopupTheme.NavPressedFill);
            g.FillEllipse(fillBrush, rect);
        }
        else if (isHover)
        {
            using var fillBrush = new SolidBrush(CalendarPopupTheme.NavHoverFill);
            g.FillEllipse(fillBrush, rect);

            var borderRect = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f);
            using var borderPen = new Pen(CalendarPopupTheme.NavHoverBorder, 1.0f);
            g.DrawEllipse(borderPen, borderRect);
        }

        Color iconColor = isPressed
            ? CalendarPopupTheme.NavIconPressed
            : isHover
                ? CalendarPopupTheme.NavIconHover
                : CalendarPopupTheme.NavIconNormal;

        float cx = rect.Left + rect.Width / 2f;
        float cy = rect.Top + rect.Height / 2f + (isPressed ? 0.5f : 0f);
        const float halfH = 5.2f;
        const float halfW = 3.2f;
        float dir = isNext ? 1f : -1f;

        using var pen = new Pen(iconColor, 2.0f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        PointF[] chevron =
        [
            new(cx - dir * halfW * 0.6f, cy - halfH),
            new(cx + dir * halfW * 0.9f, cy),
            new(cx - dir * halfW * 0.6f, cy + halfH)
        ];
        g.DrawLines(pen, chevron);
    }

    private void DrawWatermark(Graphics g)
    {
        if (_watermarkBitmap is null)
            return;

        GraphicsState state = g.Save();
        try
        {
            using GraphicsPath bodyClip = CalendarPopupTheme.CreateBottomRoundedRectPath(
                CalendarPopupTheme.BodyRect,
                CalendarPopupTheme.CardCornerRadius);
            g.SetClip(bodyClip);
            g.CompositingQuality = CompositingQuality.Default;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            float half = CalendarPopupTheme.WatermarkSize / 2f;
            var destRect = new RectangleF(
                CalendarPopupTheme.WatermarkCenterX - half,
                CalendarPopupTheme.WatermarkCenterY - half,
                CalendarPopupTheme.WatermarkSize,
                CalendarPopupTheme.WatermarkSize);

            g.DrawImage(
                _watermarkBitmap,
                destRect,
                new RectangleF(0f, 0f, _watermarkBitmap.Width, _watermarkBitmap.Height),
                GraphicsUnit.Pixel);
        }
        finally
        {
            g.Restore(state);
        }
    }

    private void DrawWeekdayHeader(Graphics g)
    {
        float colWidth = CalendarPopupTheme.WeekdayHeaderRect.Width / CalendarPopupTheme.GridColumns;
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };
        using var sundayBrush = new SolidBrush(CalendarPopupTheme.SundayColor);
        using var weekdayBrush = new SolidBrush(CalendarPopupTheme.WeekdayMutedColor);

        for (int col = 0; col < CalendarPopupTheme.GridColumns; col++)
        {
            var rect = new RectangleF(
                CalendarPopupTheme.WeekdayHeaderRect.Left + col * colWidth,
                CalendarPopupTheme.WeekdayHeaderRect.Top,
                colWidth,
                CalendarPopupTheme.WeekdayHeaderRect.Height);

            g.DrawString(
                CalendarPopupTheme.WeekdayNames[col],
                _weekdayFont,
                col == 0 ? sundayBrush : weekdayBrush,
                rect,
                format);
        }

        using var dividerPen = new Pen(CalendarPopupTheme.GridDividerColor, 1.0f);
        g.DrawLine(
            dividerPen,
            CalendarPopupTheme.WeekdayHeaderRect.Left,
            CalendarPopupTheme.GridDividerY,
            CalendarPopupTheme.WeekdayHeaderRect.Right,
            CalendarPopupTheme.GridDividerY);
    }

    private void DrawCalendarGrid(Graphics g)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        bool isCurrentMonth = _displayYear == today.Year && _displayMonth == today.Month;
        int firstDayOfWeek = (int)new DateOnly(_displayYear, _displayMonth, 1).DayOfWeek;
        int daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);

        float glitterProgress = GetGlitterProgress();
        float glitterEnvelope = ComputeGlitterEnvelope(glitterProgress);
        int todayRow = -1;
        int todayCol = -1;

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        for (int day = 1; day <= daysInMonth; day++)
        {
            int cellIndex = firstDayOfWeek + (day - 1);
            int row = cellIndex / CalendarPopupTheme.GridColumns;
            int col = cellIndex % CalendarPopupTheme.GridColumns;
            RectangleF pillRect = CalendarPopupTheme.GetDayCellPillRect(row, col);

            var cellDate = new DateOnly(_displayYear, _displayMonth, day);
            bool isToday = isCurrentMonth && day == today.Day;
            bool isSelected = cellDate == _selectedDate;
            bool isHovered = _hoveredDay == day;
            bool isPressed = _captureTarget == CaptureTarget.DayCell && _pressedDay == day && isHovered;

            if (isToday)
            {
                todayRow = row;
                todayCol = col;

                if (_isGlitterActive && _glitterDay == day && glitterEnvelope > 0.001f)
                    DrawTodayBurstGlow(g, pillRect, glitterProgress, glitterEnvelope);

                bool focused = _isTodayFocused || isSelected;
                Color fill = focused ? CalendarPopupTheme.TodayFocusedFill : CalendarPopupTheme.TodaySubtleFill;
                Color border = focused ? CalendarPopupTheme.TodayFocusedBorder : CalendarPopupTheme.TodaySubtleBorder;
                float strokeWidth = focused ? 1.8f : 1.3f;

                using GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(pillRect, CalendarPopupTheme.DayCellPillRadius);
                using (var fillBrush = new SolidBrush(fill))
                    g.FillPath(fillBrush, pillPath);

                if (isHovered && !isPressed)
                {
                    using var hoverBrush = new SolidBrush(Color.FromArgb(20, 255, 226, 77));
                    g.FillPath(hoverBrush, pillPath);
                }

                if (_isGlitterActive && _glitterDay == day && glitterEnvelope > 0.001f)
                    DrawTodayShimmerSweep(g, pillPath, pillRect, glitterProgress, glitterEnvelope);

                using var borderPen = new Pen(border, strokeWidth);
                g.DrawPath(borderPen, pillPath);
            }
            else if (isSelected || isHovered)
            {
                Color fill = isPressed
                    ? Color.FromArgb(40, 255, 255, 255)
                    : isSelected
                        ? CalendarPopupTheme.DaySelectedFill
                        : CalendarPopupTheme.DayHoverFill;
                Color border = isSelected
                    ? CalendarPopupTheme.DaySelectedBorder
                    : CalendarPopupTheme.DayHoverBorder;

                using GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(pillRect, CalendarPopupTheme.DayCellPillRadius);
                using (var fillBrush = new SolidBrush(fill))
                    g.FillPath(fillBrush, pillPath);
                using var borderPen = new Pen(border, isSelected ? 1.25f : 1.0f);
                g.DrawPath(borderPen, pillPath);
            }

            Color textColor = isToday
                ? ((_isTodayFocused || isSelected) ? CalendarPopupTheme.TodayCornsilk : CalendarPopupTheme.TodayBrightGold)
                : (col == 0 ? CalendarPopupTheme.SundayColor : CalendarPopupTheme.DayTextColor);

            Font font = isToday ? _todayDayFont : _dayFont;
            var textRect = new RectangleF(pillRect.X, pillRect.Y - 0.5f, pillRect.Width, pillRect.Height);
            using var textBrush = new SolidBrush(textColor);
            g.DrawString(day.ToString(CultureInfo.InvariantCulture), font, textBrush, textRect, format);
        }

        if (_isGlitterActive && isCurrentMonth && todayRow >= 0 && glitterEnvelope > 0.001f)
            DrawTodaySparkles(g, CalendarPopupTheme.GetDayCellPillRect(todayRow, todayCol), glitterProgress, glitterEnvelope);
    }

    private float GetGlitterProgress()
    {
        if (!_isGlitterActive)
            return 0f;

        long elapsed = Environment.TickCount64 - _glitterStartMs;
        return Math.Clamp(elapsed / CalendarPopupTheme.GlitterDurationMs, 0f, 1f);
    }

    private static float ComputeGlitterEnvelope(float t)
    {
        if (t <= 0f || t >= 1f)
            return 0f;

        float fadeIn = Math.Clamp(t / 0.08f, 0f, 1f);
        float fadeOut = 1f - Math.Clamp((t - 0.14f) / 0.86f, 0f, 1f);
        return fadeIn * (fadeOut * fadeOut);
    }

    private static void DrawTodayBurstGlow(Graphics g, RectangleF pillRect, float t, float envelope)
    {
        float cx = pillRect.Left + pillRect.Width / 2f;
        float cy = pillRect.Top + pillRect.Height / 2f;
        float pulse = 0.85f + 0.15f * MathF.Sin(t * MathF.Tau * 2.5f);
        float glowRadius = 28f + t * 14f;

        var glowBounds = new RectangleF(cx - glowRadius, cy - glowRadius, glowRadius * 2f, glowRadius * 2f);
        using var glowPath = new GraphicsPath();
        glowPath.AddEllipse(glowBounds);

        int centerAlpha = Math.Clamp((int)Math.Round(135f * envelope * pulse), 0, 255);
        int midAlpha = Math.Clamp((int)Math.Round(68f * envelope * pulse), 0, 255);

        using var glowBrush = new PathGradientBrush(glowPath)
        {
            CenterPoint = new PointF(cx, cy),
            CenterColor = Color.FromArgb(centerAlpha, CalendarPopupTheme.TodayBrightGold),
            SurroundColors = [Color.FromArgb(0, CalendarPopupTheme.TodayAmber)]
        };
        glowBrush.InterpolationColors = new ColorBlend
        {
            Positions = [0.00f, 0.52f, 1.00f],
            Colors =
            [
                Color.FromArgb(0, CalendarPopupTheme.TodayAmber),
                Color.FromArgb(midAlpha, CalendarPopupTheme.TodayAmber),
                Color.FromArgb(centerAlpha, CalendarPopupTheme.TodayBrightGold)
            ]
        };
        g.FillPath(glowBrush, glowPath);
    }

    private static void DrawTodayShimmerSweep(
        Graphics g,
        GraphicsPath pillPath,
        RectangleF pillRect,
        float t,
        float envelope)
    {
        float sweepProgress = Math.Clamp(t / 0.65f, 0f, 1f);
        if (sweepProgress >= 1f)
            return;

        GraphicsState state = g.Save();
        try
        {
            g.SetClip(pillPath);

            float travel = pillRect.Width * 2.2f;
            float bandCenterX = (pillRect.Left - pillRect.Width * 0.6f) + sweepProgress * travel;
            float bandCenterY = pillRect.Top + pillRect.Height * 0.5f;

            g.TranslateTransform(bandCenterX, bandCenterY);
            g.RotateTransform(28f);

            var bandRect = new RectangleF(-12f, -pillRect.Height, 24f, pillRect.Height * 2f);
            int peakAlpha = Math.Clamp((int)Math.Round(165f * envelope * (1f - sweepProgress * 0.35f)), 0, 255);
            using var shimmerBrush = new LinearGradientBrush(
                bandRect,
                Color.FromArgb(0, CalendarPopupTheme.TodayCornsilk),
                Color.FromArgb(0, CalendarPopupTheme.TodayCornsilk),
                LinearGradientMode.Horizontal);
            shimmerBrush.WrapMode = WrapMode.TileFlipXY;
            shimmerBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.50f, 1.00f],
                Colors =
                [
                    Color.FromArgb(0, CalendarPopupTheme.TodayCornsilk),
                    Color.FromArgb(peakAlpha, CalendarPopupTheme.TodayCornsilk),
                    Color.FromArgb(0, CalendarPopupTheme.TodayCornsilk)
                ]
            };

            g.FillRectangle(shimmerBrush, bandRect);
        }
        finally
        {
            g.Restore(state);
        }
    }

    private void DrawTodaySparkles(Graphics g, RectangleF pillRect, float t, float envelope)
    {
        float cx = pillRect.Left + pillRect.Width / 2f;
        float cy = pillRect.Top + pillRect.Height / 2f;
        float easeOut = 1f - MathF.Pow(1f - t, 2.2f);

        foreach (GlitterParticle particle in _glitterParticles)
        {
            float twinkle = 0.30f + 0.70f * (0.5f + 0.5f * MathF.Sin(t * particle.TwinkleSpeed + particle.Phase));
            float alphaFactor = envelope * twinkle;
            int alpha = Math.Clamp((int)Math.Round(245f * alphaFactor), 0, 255);
            if (alpha <= 2)
                continue;

            float distance = particle.StartRadius + particle.Speed * easeOut;
            float px = cx + MathF.Cos(particle.Angle) * distance;
            float py = cy + MathF.Sin(particle.Angle) * distance;
            float radius = particle.Size * (0.65f + 0.35f * twinkle) * (0.70f + 0.30f * envelope);

            Color starColor = particle.ColorIndex switch
            {
                0 => Color.FromArgb(alpha, CalendarPopupTheme.TodayCornsilk),
                1 => Color.FromArgb(alpha, CalendarPopupTheme.TodayBrightGold),
                _ => Color.FromArgb(alpha, CalendarPopupTheme.TodayAmber)
            };

            DrawFourPointStar(g, px, py, radius, particle.Rotation + t * 1.4f, starColor);
        }
    }

    private static void DrawFourPointStar(
        Graphics g,
        float cx,
        float cy,
        float outerRadius,
        float rotationRadians,
        Color color)
    {
        float innerRadius = outerRadius * 0.28f;
        PointF[] pts = new PointF[8];
        for (int i = 0; i < 8; i++)
        {
            float r = (i % 2 == 0) ? outerRadius : innerRadius;
            float angle = rotationRadians + i * (MathF.PI / 4f);
            pts[i] = new PointF(cx + MathF.Cos(angle) * r, cy + MathF.Sin(angle) * r);
        }

        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, pts);
    }

    private float GetCurrentDpiScale()
    {
        if (IsHandleCreated)
        {
            uint windowDpi = NativeMethods.GetDpiForWindow(Handle);
            if (windowDpi > 0)
                return windowDpi / 96.0f;
        }

        if (DeviceDpi > 0)
            return DeviceDpi / 96.0f;

        return 1.0f;
    }

    private static Size ComputePhysicalSize(float scale)
    {
        int physW = (int)Math.Round(CalendarPopupTheme.WindowWidth * scale, MidpointRounding.AwayFromZero);
        int physH = (int)Math.Round(CalendarPopupTheme.WindowHeight * scale, MidpointRounding.AwayFromZero);
        return new Size(Math.Max(1, physW), Math.Max(1, physH));
    }

    private Point GetCenteredLocation(Size physSize)
    {
        Screen screen = IsHandleCreated
            ? Screen.FromHandle(Handle)
            : Screen.FromPoint(Cursor.Position);
        Rectangle workArea = screen.WorkingArea;
        int x = workArea.Left + (workArea.Width - physSize.Width) / 2;
        int y = workArea.Top + (workArea.Height - physSize.Height) / 2;
        return new Point(x, y);
    }

    private void ApplyDpiScale(float scale, bool centerOnWorkArea, Point? targetLocation)
    {
        _dpiScale = scale > 0f && !float.IsNaN(scale) && !float.IsInfinity(scale) ? scale : 1.0f;
        Size physSize = ComputePhysicalSize(_dpiScale);

        Point location;
        if (centerOnWorkArea)
        {
            location = GetCenteredLocation(physSize);
        }
        else if (targetLocation.HasValue)
        {
            location = targetLocation.Value;
        }
        else if (IsHandleCreated && NativeMethods.GetWindowRect(Handle, out NativeMethods.RECT rect))
        {
            location = new Point(rect.Left, rect.Top);
        }
        else
        {
            location = Location;
        }

        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;
        SetBounds(location.X, location.Y, physSize.Width, physSize.Height);
        MinimumSize = physSize;
        MaximumSize = physSize;

        _renderer.Resize(physSize.Width, physSize.Height, _dpiScale);
        RenderLayeredWindow();
    }

    private void HandleWmDpiChanged(ref Message m)
    {
        int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
        float newScale = newDpi > 0 ? newDpi / 96.0f : GetCurrentDpiScale();

        Point? targetLocation = null;
        if (m.LParam != IntPtr.Zero)
        {
            NativeMethods.RECT suggested = Marshal.PtrToStructure<NativeMethods.RECT>(m.LParam);
            targetLocation = new Point(suggested.Left, suggested.Top);

            if (_captureTarget == CaptureTarget.DragWindow &&
                NativeMethods.GetWindowRect(Handle, out NativeMethods.RECT currentRect))
            {
                _dragWindowOrigin.X += suggested.Left - currentRect.Left;
                _dragWindowOrigin.Y += suggested.Top - currentRect.Top;
            }
        }

        ApplyDpiScale(newScale, centerOnWorkArea: false, targetLocation: targetLocation);
        m.Result = IntPtr.Zero;
    }

    private PointF GetLogicalClientPointFromLParam(IntPtr lParam)
    {
        long raw = lParam.ToInt64();
        int x = unchecked((short)(raw & 0xFFFF));
        int y = unchecked((short)((raw >> 16) & 0xFFFF));
        float scale = _dpiScale > 0f ? _dpiScale : 1.0f;
        return new PointF(x / scale, y / scale);
    }

    private static Font CreateSegoeFont(float sizePt, bool preferSemibold, FontStyle fallbackStyle)
    {
        if (preferSemibold)
        {
            bool hasSemibold = Array.Exists(
                FontFamily.Families,
                f => f.Name.Equals("Segoe UI Semibold", StringComparison.OrdinalIgnoreCase));
            if (hasSemibold)
                return new Font("Segoe UI Semibold", sizePt, FontStyle.Regular, GraphicsUnit.Point);
        }

        return new Font("Segoe UI", sizePt, fallbackStyle, GraphicsUnit.Point);
    }

    private static Bitmap? LoadWatermarkBitmap()
    {
        Assembly assembly = typeof(CalendarPopupForm).Assembly;
        string? resourceName = assembly
            .GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("dotwinformgui.png", StringComparison.OrdinalIgnoreCase));

        if (resourceName is not null)
        {
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                using var temp = new Bitmap(stream);
                return CopyToStandaloneBitmap(temp);
            }
        }

        string diskPath = Path.Combine(AppContext.BaseDirectory, "Assets", "dotwinformgui.png");
        if (File.Exists(diskPath))
        {
            using var temp = new Bitmap(diskPath);
            return CopyToStandaloneBitmap(temp);
        }

        return null;
    }

    private static Bitmap CopyToStandaloneBitmap(Bitmap source)
    {
        var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(copy))
        {
            g.Clear(Color.Transparent);
            g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height));
        }

        // Pre-scale alpha in Format32bppArgb so GDI+ composites onto Format32bppPArgb
        // at exact watermark opacity without ColorMatrix premultiplication inflation.
        BitmapData data = copy.LockBits(
            new Rectangle(0, 0, copy.Width, copy.Height),
            ImageLockMode.ReadWrite,
            PixelFormat.Format32bppArgb);
        try
        {
            unsafe
            {
                byte* basePtr = (byte*)data.Scan0;
                for (int y = 0; y < copy.Height; y++)
                {
                    byte* row = basePtr + y * data.Stride;
                    for (int x = 0; x < copy.Width; x++)
                    {
                        byte* px = row + x * 4;
                        px[3] = (byte)Math.Clamp((int)Math.Round(px[3] * CalendarPopupTheme.WatermarkOpacity), 0, 255);
                    }
                }
            }
        }
        finally
        {
            copy.UnlockBits(data);
        }

        return copy;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animationTimer.Stop();
            _animationTimer.Tick -= OnAnimationTimerTick;
            _animationTimer.Dispose();
            _pillFont.Dispose();
            _monthFont.Dispose();
            _yearFont.Dispose();
            _weekdayFont.Dispose();
            _dayFont.Dispose();
            _todayDayFont.Dispose();
            _watermarkBitmap?.Dispose();
            _smallIcon.Dispose();
            _bigIcon.Dispose();
            _renderer.Dispose();
        }
        base.Dispose(disposing);
    }
}
