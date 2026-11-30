using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        PillButton
    }

    private readonly LayeredRenderer _renderer;
    private readonly System.Windows.Forms.Timer _hoverTimer;
    private readonly Font _pillFont;
    private readonly Icon _smallIcon;
    private readonly Icon _bigIcon;

    private CaptureTarget _captureTarget;
    private bool _isCloseHovered;
    private bool _isPillHovered;
    private bool _isTrackingMouseLeave;

    private float _pillHoverProgress;
    private float _pillHoverTarget;
    private long _lastAnimationTickMs;

    private NativeMethods.POINT _dragCursorOrigin;
    private Point _dragWindowOrigin;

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
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Calendar Popup";
        KeyPreview = true;

        var fixedSize = new Size(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);
        Size = fixedSize;
        MinimumSize = fixedSize;
        MaximumSize = fixedSize;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.Opaque,
            true);

        _renderer = new LayeredRenderer(CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight);
        _pillFont = CreateActionButtonFont();
        (_smallIcon, _bigIcon) = IconGenerator.LoadWindowIcons();
        Icon = _bigIcon;

        _hoverTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _hoverTimer.Tick += OnHoverTimerTick;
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

        RenderLayeredWindow();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        RenderLayeredWindow();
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

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected virtual void PaintContent(Graphics g, RectangleF contentRect)
    {
        // Intentionally left clean for future calendar grids, dates, or interactive cells.
    }

    protected virtual bool HitTestContent(PointF pt) => false;

    protected virtual void OnActionButtonClicked(EventArgs e)
    {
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
                HandleMouseMove(GetClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_LBUTTONDOWN:
                HandleLeftButtonDown(GetClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_LBUTTONUP:
                HandleLeftButtonUp(GetClientPointFromLParam(m.LParam));
                return;

            case NativeMethods.WM_MOUSELEAVE:
                HandleMouseLeave();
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
        bool pillHot = !closeHot && HitTestPillButton(pt);

        bool closeChanged;
        bool pillPressVisualChanged = false;

        if (_captureTarget == CaptureTarget.CloseButton)
        {
            closeChanged = _isCloseHovered != closeHot;
            _isCloseHovered = closeHot;
            pillHot = false;
        }
        else if (_captureTarget == CaptureTarget.PillButton)
        {
            closeChanged = _isCloseHovered;
            _isCloseHovered = false;
            pillPressVisualChanged = _isPillHovered != pillHot;
            _isPillHovered = pillHot;
        }
        else
        {
            closeChanged = _isCloseHovered != closeHot;
            _isCloseHovered = closeHot;
            _isPillHovered = pillHot;
        }

        UpdateCursor(closeHot, pillHot);
        SetPillHoverTarget(_captureTarget == CaptureTarget.None && pillHot ? 1f : 0f);

        if (closeChanged || pillPressVisualChanged)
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

        if (previous == CaptureTarget.CloseButton)
        {
            bool insideClose = HitTestCloseButton(pt);
            _isCloseHovered = insideClose;
            RenderLayeredWindow();
            if (insideClose)
                Close();
            return;
        }

        if (previous == CaptureTarget.PillButton)
        {
            bool insidePill = HitTestPillButton(pt);
            _isPillHovered = insidePill;
            SetPillHoverTarget(insidePill ? 1f : 0f);
            RenderLayeredWindow();
            if (insidePill)
                OnActionButtonClicked(EventArgs.Empty);
        }
    }

    private void HandleMouseLeave()
    {
        _isTrackingMouseLeave = false;
        if (_captureTarget != CaptureTarget.None)
            return;

        bool needsRender = _isCloseHovered;
        _isCloseHovered = false;
        _isPillHovered = false;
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

    private void UpdateCursor(bool closeHot, bool pillHot)
    {
        bool showHand = _captureTarget switch
        {
            CaptureTarget.CloseButton => closeHot,
            CaptureTarget.PillButton => pillHot,
            CaptureTarget.DragWindow => false,
            _ => closeHot || pillHot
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
        if (!_hoverTimer.Enabled)
            _hoverTimer.Start();
    }

    private void OnHoverTimerTick(object? sender, EventArgs e)
    {
        const float durationMs = 140f;
        long now = Environment.TickCount64;
        float elapsed = Math.Max(1f, now - _lastAnimationTickMs);
        _lastAnimationTickMs = now;

        float step = elapsed / durationMs;
        if (_pillHoverProgress < _pillHoverTarget)
            _pillHoverProgress = Math.Min(_pillHoverTarget, _pillHoverProgress + step);
        else if (_pillHoverProgress > _pillHoverTarget)
            _pillHoverProgress = Math.Max(_pillHoverTarget, _pillHoverProgress - step);

        if (Math.Abs(_pillHoverProgress - _pillHoverTarget) < 0.001f)
        {
            _pillHoverProgress = _pillHoverTarget;
            _hoverTimer.Stop();
        }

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

    private bool HitTestPillButton(PointF pt)
    {
        return CalendarPopupTheme.HitTestRoundedRect(pt, GetCurrentPillRect(), CalendarPopupTheme.PillRadius);
    }

    private static bool HitTestDragHeader(PointF pt)
    {
        RectangleF header = CalendarPopupTheme.HeaderRect;
        if (!header.Contains(pt) || HitTestCloseButton(pt))
            return false;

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

    private static PointF GetClientPointFromLParam(IntPtr lParam)
    {
        long raw = lParam.ToInt64();
        int x = unchecked((short)(raw & 0xFFFF));
        int y = unchecked((short)((raw >> 16) & 0xFFFF));
        return new PointF(x, y);
    }

    private static Font CreateActionButtonFont()
    {
        bool hasSemibold = Array.Exists(
            FontFamily.Families,
            f => f.Name.Equals("Segoe UI Semibold", StringComparison.OrdinalIgnoreCase));

        return hasSemibold
            ? new Font("Segoe UI Semibold", 11f, FontStyle.Regular, GraphicsUnit.Point)
            : new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Point);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hoverTimer.Stop();
            _hoverTimer.Tick -= OnHoverTimerTick;
            _hoverTimer.Dispose();
            _pillFont.Dispose();
            _smallIcon.Dispose();
            _bigIcon.Dispose();
            _renderer.Dispose();
        }
        base.Dispose(disposing);
    }
}
