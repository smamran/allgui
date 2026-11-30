using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DotWpfGui;

/// <summary>
/// High-level WPF <see cref="FrameworkElement"/> that renders the layered calendar-card chrome,
/// performs exact-shape hit-testing (keeping outer transparent padding and shadows click-through),
/// and drives native WPF hover/press/cursor/drag interactions.
/// </summary>
public sealed class CalendarCardSurface : FrameworkElement
{
    private enum HitTarget
    {
        None,
        CloseButton,
        PillButton
    }

    private static readonly Typeface PillTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    // Pre-built static frozen brushes, pens, and geometries
    private readonly Geometry _bodyGeometry;
    private readonly Brush _bodyBrush;
    private readonly Pen _bodyTopSeamPen;
    private readonly Geometry _bodyInnerBorderGeometry;
    private readonly Pen _bodyInnerBorderPen;

    private readonly Geometry _headerGeometry;
    private readonly Brush _headerBrush;
    private readonly Geometry _headerGlossGeometry;
    private readonly Pen _headerGlossPen;
    private readonly Pen _headerBottomSeamPen;

    private readonly Brush _ringCastShadowBrush;
    private readonly Brush _grommetRimBrush;
    private readonly Brush _grommetHoleBrush;
    private readonly Brush _ringMetalBrush;
    private readonly Brush _ringDepthBrush;
    private readonly Brush _ringSpecularBrush;
    private readonly Pen _ringContourPen;
    private readonly Pen _pillOuterBorderPen;
    private readonly Brush _pillTextBrush;

    private readonly DispatcherTimer _pillAnimTimer;

    private bool _closeHovered;
    private bool _pillHovered;
    private HitTarget _pressedTarget = HitTarget.None;

    private double _pillHoverProgress;
    private double _pillHoverStart;
    private double _pillHoverTarget;
    private long _pillAnimStartTicks;

    private string _actionButtonText = "Today";

    public CalendarCardSurface()
    {
        Width = CalendarPopupTheme.WindowWidth;
        Height = CalendarPopupTheme.WindowHeight;
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
        Cursor = Cursors.Arrow;

        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        _bodyGeometry = CreateBottomRoundedRectGeometry(CalendarPopupTheme.BodyRect, CalendarPopupTheme.CardCornerRadius);
        _bodyBrush = Freeze(new LinearGradientBrush(
            CalendarPopupTheme.BodyGradientTop,
            CalendarPopupTheme.BodyGradientBottom,
            new Point(0, 0),
            new Point(0, 1)));
        _bodyTopSeamPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.BodyTopSeamHighlight)),
            1.0));
        _bodyInnerBorderGeometry = CreateBodyInnerBorderGeometry(CalendarPopupTheme.BodyRect, CalendarPopupTheme.CardCornerRadius, 0.6);
        _bodyInnerBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.BodyInnerBorder)),
            1.0));

        _headerGeometry = CreateTopRoundedRectGeometry(CalendarPopupTheme.HeaderRect, CalendarPopupTheme.CardCornerRadius);
        _headerBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.HeaderGradientTop, 0.00),
                new(CalendarPopupTheme.HeaderGradientMid, 0.55),
                new(CalendarPopupTheme.HeaderGradientBottom, 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));
        _headerGlossGeometry = CreateHeaderTopGlossGeometry(CalendarPopupTheme.HeaderRect, CalendarPopupTheme.CardCornerRadius, 0.75);
        _headerGlossPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.HeaderTopGloss)),
            1.3));
        _headerBottomSeamPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.HeaderBottomSeam)),
            1.2));

        _ringCastShadowBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.RingCastShadow));
        _grommetRimBrush = Freeze(new LinearGradientBrush(
            CalendarPopupTheme.GrommetRimTop,
            CalendarPopupTheme.GrommetRimBottom,
            new Point(0, 0),
            new Point(0, 1)));

        double holeCenterOffsetY = 0.5 + (1.5 / (CalendarPopupTheme.GrommetRadius * 2.0));
        _grommetHoleBrush = Freeze(new RadialGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.GrommetHoleCenter, 0.00),
                new(CalendarPopupTheme.GrommetHoleMid, 0.75),
                new(CalendarPopupTheme.GrommetHoleEdge, 1.00)
            })
        {
            Center = new Point(0.5, holeCenterOffsetY),
            GradientOrigin = new Point(0.5, holeCenterOffsetY),
            RadiusX = 0.55,
            RadiusY = 0.55
        });

        _ringMetalBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.RingMetal0, 0.00),
                new(CalendarPopupTheme.RingMetal18, 0.18),
                new(CalendarPopupTheme.RingMetal36, 0.36),
                new(CalendarPopupTheme.RingMetal56, 0.56),
                new(CalendarPopupTheme.RingMetal82, 0.82),
                new(CalendarPopupTheme.RingMetal100, 1.00)
            },
            new Point(0, 0.5),
            new Point(1, 0.5)));

        _ringDepthBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.RingDepth0, 0.00),
                new(CalendarPopupTheme.RingDepth22, 0.22),
                new(CalendarPopupTheme.RingDepth72, 0.72),
                new(CalendarPopupTheme.RingDepth100, 1.00)
            },
            new Point(0.5, 0),
            new Point(0.5, 1)));

        _ringSpecularBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.RingSpecularTop, 0.00),
                new(CalendarPopupTheme.RingSpecularMid, 0.50),
                new(CalendarPopupTheme.RingSpecularBottom, 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));

        _ringContourPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.RingOuterContour)),
            0.9));

        _pillOuterBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.PillOuterBorder)),
            1.0));

        _pillTextBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.PillTextColor));

        _pillAnimTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _pillAnimTimer.Tick += OnPillAnimTick;
    }

    public string ActionButtonText
    {
        get => _actionButtonText;
        set
        {
            string next = value ?? string.Empty;
            if (string.Equals(_actionButtonText, next, StringComparison.Ordinal))
            {
                return;
            }

            _actionButtonText = next;
            InvalidateVisual();
        }
    }

    public Action<DrawingContext, Rect>? PaintContentCallback { get; set; }

    public Func<Point, bool>? HitTestContentCallback { get; set; }

    public event EventHandler? CloseRequested;

    public event EventHandler? DragRequested;

    public event EventHandler? ActionButtonClicked;

    public void StopAnimations()
    {
        _pillAnimTimer.Stop();
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        Point pt = hitTestParameters.HitPoint;
        bool pillPressed = _pressedTarget == HitTarget.PillButton && _pillHovered;

        if (CalendarPopupTheme.HitTestOpaqueVisual(pt, pillPressed)
            || HitTestContentCallback?.Invoke(pt) == true)
        {
            return new PointHitTestResult(this, pt);
        }

        // Outer transparent padding and soft drop shadow remain completely click-through.
        return null;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        DrawCardOuterShadow(dc);
        DrawDarkBody(dc);
        DrawRedHeader(dc);
        DrawBindingRings(dc);
        DrawCloseButton(dc, _closeHovered, _pressedTarget == HitTarget.CloseButton && _closeHovered);
        PaintContentCallback?.Invoke(dc, CalendarPopupTheme.ContentRect);
        DrawBottomPillButton(
            dc,
            _pillHoverProgress,
            _pressedTarget == HitTarget.PillButton && _pillHovered,
            _actionButtonText,
            pixelsPerDip);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point pt = e.GetPosition(this);
        UpdateHoverStates(pt);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_pressedTarget != HitTarget.None)
        {
            return;
        }

        bool dirty = false;
        if (_closeHovered)
        {
            _closeHovered = false;
            dirty = true;
        }

        if (_pillHovered)
        {
            _pillHovered = false;
            StartPillHoverAnimation(0.0);
        }

        Cursor = Cursors.Arrow;

        if (dirty)
        {
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Point pt = e.GetPosition(this);

        if (CalendarPopupTheme.HitTestCloseButton(pt))
        {
            _pressedTarget = HitTarget.CloseButton;
            _closeHovered = true;
            CaptureMouse();
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestPillButton(pt))
        {
            _pressedTarget = HitTarget.PillButton;
            _pillHovered = true;
            CaptureMouse();
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (HitTestContentCallback?.Invoke(pt) == true)
        {
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestHeaderDragArea(pt))
        {
            DragRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_pressedTarget == HitTarget.None)
        {
            return;
        }

        Point pt = e.GetPosition(this);
        HitTarget target = _pressedTarget;
        _pressedTarget = HitTarget.None;

        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        if (target == HitTarget.CloseButton && CalendarPopupTheme.HitTestCloseButton(pt))
        {
            InvalidateVisual();
            CloseRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        if (target == HitTarget.PillButton && CalendarPopupTheme.HitTestPillButton(pt, isPressed: true))
        {
            UpdateHoverStates(pt);
            InvalidateVisual();
            ActionButtonClicked?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        UpdateHoverStates(pt);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_pressedTarget != HitTarget.None)
        {
            _pressedTarget = HitTarget.None;
            InvalidateVisual();
        }
    }

    private void UpdateHoverStates(Point pt)
    {
        bool closeHit = CalendarPopupTheme.HitTestCloseButton(pt);
        bool pillHit = CalendarPopupTheme.HitTestPillButton(
            pt,
            isPressed: _pressedTarget == HitTarget.PillButton && _pillHovered);

        bool needsRender = false;

        if (_pressedTarget == HitTarget.None)
        {
            if (_closeHovered != closeHit)
            {
                _closeHovered = closeHit;
                needsRender = true;
            }

            if (_pillHovered != pillHit)
            {
                _pillHovered = pillHit;
                StartPillHoverAnimation(pillHit ? 1.0 : 0.0);
            }

            Cursor = (closeHit || pillHit) ? Cursors.Hand : Cursors.Arrow;
        }
        else if (_pressedTarget == HitTarget.CloseButton)
        {
            if (_closeHovered != closeHit)
            {
                _closeHovered = closeHit;
                needsRender = true;
            }
            Cursor = Cursors.Hand;
        }
        else if (_pressedTarget == HitTarget.PillButton)
        {
            if (_pillHovered != pillHit)
            {
                _pillHovered = pillHit;
                needsRender = true;
            }
            Cursor = Cursors.Hand;
        }

        if (needsRender)
        {
            InvalidateVisual();
        }
    }

    private void StartPillHoverAnimation(double target)
    {
        if (Math.Abs(_pillHoverProgress - target) < 0.001 && !_pillAnimTimer.IsEnabled)
        {
            return;
        }

        _pillHoverStart = _pillHoverProgress;
        _pillHoverTarget = target;
        _pillAnimStartTicks = Stopwatch.GetTimestamp();

        if (!_pillAnimTimer.IsEnabled)
        {
            _pillAnimTimer.Start();
        }
    }

    private void OnPillAnimTick(object? sender, EventArgs e)
    {
        double elapsedMs = (Stopwatch.GetTimestamp() - _pillAnimStartTicks) * 1000.0 / Stopwatch.Frequency;
        double durationMs = CalendarPopupTheme.PillHoverDuration.TotalMilliseconds;
        double t = durationMs <= 0 ? 1.0 : Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);

        double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        _pillHoverProgress = _pillHoverStart + (_pillHoverTarget - _pillHoverStart) * eased;

        if (t >= 1.0)
        {
            _pillHoverProgress = _pillHoverTarget;
            _pillAnimTimer.Stop();
        }

        InvalidateVisual();
    }

    private static void DrawCardOuterShadow(DrawingContext dc)
    {
        Rect card = CalendarPopupTheme.CardRect;
        for (int i = CalendarPopupTheme.CardShadowLayers; i >= 1; i--)
        {
            double ratio = (double)i / CalendarPopupTheme.CardShadowLayers;
            double spread = CalendarPopupTheme.CardShadowMaxSpread * ratio;
            byte alpha = (byte)Math.Round(Math.Pow(1.0 - ratio, 2) * CalendarPopupTheme.CardShadowBaseAlpha);
            if (alpha == 0)
            {
                continue;
            }

            var shadowRect = new Rect(
                card.Left - 0.85 * spread,
                card.Top - 0.45 * spread + CalendarPopupTheme.CardShadowOffsetY,
                card.Width + 1.70 * spread,
                card.Height + 1.45 * spread);

            double radius = CalendarPopupTheme.CardCornerRadius + 0.45 * spread;
            var brush = Freeze(new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)));
            dc.DrawRoundedRectangle(brush, null, shadowRect, radius, radius);
        }
    }

    private void DrawDarkBody(DrawingContext dc)
    {
        dc.DrawGeometry(_bodyBrush, null, _bodyGeometry);

        double seamY = CalendarPopupTheme.BodyRect.Top + 0.5;
        dc.DrawLine(
            _bodyTopSeamPen,
            new Point(CalendarPopupTheme.BodyRect.Left, seamY),
            new Point(CalendarPopupTheme.BodyRect.Right, seamY));

        dc.DrawGeometry(null, _bodyInnerBorderPen, _bodyInnerBorderGeometry);
    }

    private void DrawRedHeader(DrawingContext dc)
    {
        dc.DrawGeometry(_headerBrush, null, _headerGeometry);
        dc.DrawGeometry(null, _headerGlossPen, _headerGlossGeometry);

        double seamY = CalendarPopupTheme.HeaderRect.Bottom - 0.5;
        dc.DrawLine(
            _headerBottomSeamPen,
            new Point(CalendarPopupTheme.HeaderRect.Left, seamY),
            new Point(CalendarPopupTheme.HeaderRect.Right, seamY));
    }

    private void DrawBindingRings(DrawingContext dc)
    {
        double cardTop = CalendarPopupTheme.CardRect.Top;
        double ringTop = cardTop - CalendarPopupTheme.RingProtrudeTop;
        double grommetY = cardTop + CalendarPopupTheme.RingPenetrate;
        double ringBottom = grommetY + 2.5;
        double halfRingWidth = CalendarPopupTheme.RingWidth * 0.5;

        for (int i = 0; i < CalendarPopupTheme.RingCount; i++)
        {
            double cx = CalendarPopupTheme.GetRingCenterX(i);

            var castShadowRect = new Rect(cx - 8.5, cardTop + 1.0, 18.0, 24.0);
            dc.DrawRoundedRectangle(_ringCastShadowBrush, null, castShadowRect, 9.0, 9.0);

            var grommetCenter = new Point(cx, grommetY);
            dc.DrawEllipse(
                _grommetRimBrush,
                null,
                grommetCenter,
                CalendarPopupTheme.GrommetOuterRimRadius,
                CalendarPopupTheme.GrommetOuterRimRadius);

            dc.DrawEllipse(
                _grommetHoleBrush,
                null,
                grommetCenter,
                CalendarPopupTheme.GrommetRadius,
                CalendarPopupTheme.GrommetRadius);

            double ringLeft = cx - halfRingWidth;
            var ringRect = new Rect(ringLeft, ringTop, CalendarPopupTheme.RingWidth, ringBottom - ringTop);
            var capsuleGeom = new RectangleGeometry(ringRect, halfRingWidth, halfRingWidth);
            capsuleGeom.Freeze();

            dc.DrawGeometry(_ringMetalBrush, null, capsuleGeom);
            dc.DrawGeometry(_ringDepthBrush, null, capsuleGeom);

            dc.PushClip(capsuleGeom);
            double specX = ringLeft + CalendarPopupTheme.RingWidth * 0.34;
            var specPen = new Pen(_ringSpecularBrush, 1.4)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            specPen.Freeze();
            dc.DrawLine(
                specPen,
                new Point(specX, ringTop + 3.5),
                new Point(specX, ringBottom - 4.0));
            dc.Pop();

            dc.DrawGeometry(null, _ringContourPen, capsuleGeom);
        }
    }

    private static void DrawCloseButton(DrawingContext dc, bool hovered, bool pressed)
    {
        Rect rect = CalendarPopupTheme.CloseButtonRect;
        var center = new Point(rect.Left + rect.Width * 0.5, rect.Top + rect.Height * 0.5);
        double radius = rect.Width * 0.5;

        if (pressed)
        {
            var fill = Freeze(new SolidColorBrush(CalendarPopupTheme.ClosePressedFill));
            dc.DrawEllipse(fill, null, center, radius, radius);
        }
        else if (hovered)
        {
            var fill = Freeze(new SolidColorBrush(CalendarPopupTheme.CloseHoverFill));
            var border = Freeze(new Pen(Freeze(new SolidColorBrush(CalendarPopupTheme.CloseHoverBorder)), 1.0));
            dc.DrawEllipse(fill, border, center, radius - 0.5, radius - 0.5);
        }

        Color glyphColor = pressed
            ? CalendarPopupTheme.CloseGlyphPressed
            : hovered
                ? CalendarPopupTheme.CloseGlyphHover
                : CalendarPopupTheme.CloseGlyphNormal;

        var glyphPen = new Pen(Freeze(new SolidColorBrush(glyphColor)), CalendarPopupTheme.CloseButtonStrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        glyphPen.Freeze();

        double inset = CalendarPopupTheme.CloseButtonCrossInset;
        double yShift = pressed ? 0.5 : 0.0;
        double left = rect.Left + inset;
        double right = rect.Right - inset;
        double top = rect.Top + inset + yShift;
        double bottom = rect.Bottom - inset + yShift;

        dc.DrawLine(glyphPen, new Point(left, top), new Point(right, bottom));
        dc.DrawLine(glyphPen, new Point(right, top), new Point(left, bottom));
    }

    private void DrawBottomPillButton(
        DrawingContext dc,
        double hoverProgress,
        bool pressed,
        string actionButtonText,
        double pixelsPerDip)
    {
        double yShift = pressed ? CalendarPopupTheme.PillPressOffsetY : 0.0;
        Rect pillRect = new(
            CalendarPopupTheme.PillRect.Left,
            CalendarPopupTheme.PillRect.Top + yShift,
            CalendarPopupTheme.PillRect.Width,
            CalendarPopupTheme.PillRect.Height);

        int layers = pressed ? 8 : 13;
        double maxSpread = pressed ? 7.0 : 13.0;
        double offsetY = pressed ? 3.0 : 7.0;
        double baseAlpha = pressed ? 24.0 : 28.0;

        for (int i = layers; i >= 1; i--)
        {
            double ratio = (double)i / layers;
            double spread = maxSpread * ratio;
            byte alpha = (byte)Math.Round(Math.Pow(1.0 - ratio, 2) * baseAlpha);
            if (alpha == 0)
            {
                continue;
            }

            var shadowRect = new Rect(
                pillRect.Left - 0.75 * spread,
                pillRect.Top - 0.35 * spread + offsetY,
                pillRect.Width + 1.50 * spread,
                pillRect.Height + 1.35 * spread);

            double radius = CalendarPopupTheme.PillCornerRadius + 0.45 * spread;
            var brush = Freeze(new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)));
            dc.DrawRoundedRectangle(brush, null, shadowRect, radius, radius);
        }

        Color topColor, midColor, bottomColor;
        if (pressed)
        {
            topColor = CalendarPopupTheme.PillPressedTop;
            midColor = CalendarPopupTheme.PillPressedMid;
            bottomColor = CalendarPopupTheme.PillPressedBottom;
        }
        else
        {
            topColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalTop, CalendarPopupTheme.PillHoverTop, hoverProgress);
            midColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalMid, CalendarPopupTheme.PillHoverMid, hoverProgress);
            bottomColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalBottom, CalendarPopupTheme.PillHoverBottom, hoverProgress);
        }

        var pillFillBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(topColor, 0.00),
                new(midColor, 0.48),
                new(bottomColor, 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));

        dc.DrawRoundedRectangle(
            pillFillBrush,
            null,
            pillRect,
            CalendarPopupTheme.PillCornerRadius,
            CalendarPopupTheme.PillCornerRadius);

        byte rimAlpha = pressed ? (byte)80 : (byte)145;
        var rimBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(rimAlpha, 255, 255, 255), 0.00),
                new(Color.FromArgb(0, 255, 255, 255), 0.45),
                new(Color.FromArgb(0, 255, 255, 255), 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));
        var rimPen = Freeze(new Pen(rimBrush, 1.4));
        var rimRect = new Rect(pillRect.Left + 1.0, pillRect.Top + 1.0, pillRect.Width - 2.0, pillRect.Height - 2.0);
        dc.DrawRoundedRectangle(
            null,
            rimPen,
            rimRect,
            CalendarPopupTheme.PillCornerRadius - 1.0,
            CalendarPopupTheme.PillCornerRadius - 1.0);

        var borderRect = new Rect(pillRect.Left + 0.5, pillRect.Top + 0.5, pillRect.Width - 1.0, pillRect.Height - 1.0);
        dc.DrawRoundedRectangle(
            null,
            _pillOuterBorderPen,
            borderRect,
            CalendarPopupTheme.PillCornerRadius - 0.5,
            CalendarPopupTheme.PillCornerRadius - 0.5);

        if (!string.IsNullOrEmpty(actionButtonText))
        {
            double fontSizeDip = 11.0 * 96.0 / 72.0;
            var formattedText = new FormattedText(
                actionButtonText,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                PillTypeface,
                fontSizeDip,
                _pillTextBrush,
                pixelsPerDip);

            double textX = pillRect.Left + (pillRect.Width - formattedText.Width) * 0.5;
            double textY = pillRect.Top + (pillRect.Height - formattedText.Height) * 0.5;
            dc.DrawText(formattedText, new Point(textX, textY));
        }
    }

    private static PathGeometry CreateTopRoundedRectGeometry(Rect rect, double radius)
    {
        var figure = new PathFigure
        {
            StartPoint = new Point(rect.Left, rect.Bottom),
            IsClosed = true
        };
        figure.Segments.Add(new LineSegment(new Point(rect.Left, rect.Top + radius), true));
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Left + radius, rect.Top),
            new Size(radius, radius),
            0,
            false,
            SweepDirection.Clockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(rect.Right - radius, rect.Top), true));
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Right, rect.Top + radius),
            new Size(radius, radius),
            0,
            false,
            SweepDirection.Clockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(rect.Right, rect.Bottom), true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static PathGeometry CreateBottomRoundedRectGeometry(Rect rect, double radius)
    {
        var figure = new PathFigure
        {
            StartPoint = new Point(rect.Left, rect.Top),
            IsClosed = true
        };
        figure.Segments.Add(new LineSegment(new Point(rect.Right, rect.Top), true));
        figure.Segments.Add(new LineSegment(new Point(rect.Right, rect.Bottom - radius), true));
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Right - radius, rect.Bottom),
            new Size(radius, radius),
            0,
            false,
            SweepDirection.Clockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(rect.Left + radius, rect.Bottom), true));
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Left, rect.Bottom - radius),
            new Size(radius, radius),
            0,
            false,
            SweepDirection.Clockwise,
            true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static PathGeometry CreateBodyInnerBorderGeometry(Rect rect, double radius, double inset)
    {
        double innerRadius = Math.Max(0.0, radius - inset);
        double left = rect.Left + inset;
        double right = rect.Right - inset;
        double bottom = rect.Bottom - inset;

        var figure = new PathFigure
        {
            StartPoint = new Point(left, rect.Top),
            IsClosed = false
        };
        figure.Segments.Add(new LineSegment(new Point(left, rect.Bottom - radius), true));
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Left + radius, bottom),
            new Size(innerRadius, innerRadius),
            0,
            false,
            SweepDirection.Counterclockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(rect.Right - radius, bottom), true));
        figure.Segments.Add(new ArcSegment(
            new Point(right, rect.Bottom - radius),
            new Size(innerRadius, innerRadius),
            0,
            false,
            SweepDirection.Counterclockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(right, rect.Top), true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static PathGeometry CreateHeaderTopGlossGeometry(Rect rect, double radius, double inset)
    {
        double innerRadius = Math.Max(0.0, radius - inset);
        double left = rect.Left + inset;
        double top = rect.Top + inset;
        double right = rect.Right - inset;

        var figure = new PathFigure
        {
            StartPoint = new Point(left, rect.Top + radius),
            IsClosed = false
        };
        figure.Segments.Add(new ArcSegment(
            new Point(rect.Left + radius, top),
            new Size(innerRadius, innerRadius),
            0,
            false,
            SweepDirection.Clockwise,
            true));
        figure.Segments.Add(new LineSegment(new Point(rect.Right - radius, top), true));
        figure.Segments.Add(new ArcSegment(
            new Point(right, rect.Top + radius),
            new Size(innerRadius, innerRadius),
            0,
            false,
            SweepDirection.Clockwise,
            true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        if (freezable.CanFreeze)
        {
            freezable.Freeze();
        }
        return freezable;
    }
}
