using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DotWpfGui;

/// <summary>
/// High-level WPF <see cref="FrameworkElement"/> that renders the layered calendar-card chrome,
/// faded logo watermark, interactive monthly calendar grid, header month/year navigation,
/// and golden glitter "Today" animation, while keeping outer transparent padding click-through.
/// </summary>
public sealed class CalendarCardSurface : FrameworkElement
{
    private enum HitTarget
    {
        None,
        CloseButton,
        PrevButton,
        NextButton,
        DayCell,
        PillButton
    }

    private static readonly string[] WeekdayLabels = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];

    private static readonly Typeface PillTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private static readonly Typeface HeaderMonthTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    private static readonly Typeface HeaderYearTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    private static readonly Typeface WeekdayTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private static readonly Typeface DayNormalTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private static readonly Typeface DayBoldTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.Bold,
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

    private readonly Brush _headerTextBrush;
    private readonly Brush _headerTextShadowBrush;
    private readonly Brush _weekdaySundayBrush;
    private readonly Brush _weekdayDefaultBrush;
    private readonly Pen _gridDividerPen;
    private readonly Brush _daySundayBrush;
    private readonly Brush _dayDefaultBrush;
    private readonly Brush _dayHoverFillBrush;
    private readonly Pen _dayHoverBorderPen;
    private readonly Brush _dayPressedFillBrush;
    private readonly Brush _daySelectedFillBrush;
    private readonly Pen _daySelectedBorderPen;
    private readonly Brush _todayFocusFillBrush;
    private readonly Brush _todaySubtleFillBrush;
    private readonly Pen _todaySubtleBorderPen;
    private readonly Brush _todayBrightGoldBrush;
    private readonly Brush _todayCreamWhiteBrush;

    private const double PillShadowPadX = 16.0;
    private const double PillShadowPadY = 8.0;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMsg
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(
        out NativeMsg lpMsg,
        IntPtr hWnd,
        uint wMsgFilterMin,
        uint wMsgFilterMax,
        uint wRemoveMsg);

    private const uint PmNoRemove = 0x0000;
    private const uint WmKeyDown = 0x0100;
    private const uint WmMouseMove = 0x0200;
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;

    private readonly Brush _pillPressedFillBrush;
    private readonly Pen _pillRimNormalPen;
    private readonly Pen _pillRimPressedPen;
    private readonly Brush _closePressedFillBrush;
    private readonly Brush _closeHoverFillBrush;
    private readonly Pen _closeHoverBorderPen;
    private readonly Pen _closeGlyphNormalPen;
    private readonly Pen _closeGlyphHoverPen;
    private readonly Pen _closeGlyphPressedPen;
    private readonly Brush _navPressedFillBrush;
    private readonly Brush _navHoverFillBrush;
    private readonly Pen _navHoverBorderPen;
    private readonly Pen _navGlyphNormalPen;
    private readonly Pen _navGlyphHoverPen;
    private readonly Pen _navGlyphPressedPen;
    private readonly Geometry _prevChevronGeometry;
    private readonly Geometry _nextChevronGeometry;
    private readonly Pen _todayFocusStaticBorderPen;

    private readonly ImageSource? _watermarkImage;
    private readonly CalendarGlitterEffect _glitterEffect = new();

    private double _cachedStaticDpi = -1.0;
    private BitmapSource? _cachedStaticChrome;
    private BitmapSource? _cachedPillShadowNormal;
    private BitmapSource? _cachedPillShadowPressed;

    private readonly FormattedText?[,] _dayTextCache = new FormattedText?[32, 6];
    private string? _cachedMonthKey;
    private FormattedText? _cachedMonthFormatted;
    private int _cachedYearKey = -1;
    private FormattedText? _cachedYearFormatted;
    private string? _cachedPillKey;
    private FormattedText? _cachedPillFormatted;
    private double _cachedPillHoverBrushProgress = double.NaN;
    private Brush? _cachedPillHoverFillBrush;

    private bool _renderLoopAttached;
    private bool _isPillHoverAnimating;
    private bool _suppressInvalidate;

    private bool _closeHovered;
    private bool _prevHovered;
    private bool _nextHovered;
    private bool _pillHovered;
    private int _hoveredDayCellIndex = -1;
    private int _pressedDayCellIndex = -1;
    private HitTarget _pressedTarget = HitTarget.None;

    private double _pillHoverProgress;
    private double _pillHoverStart;
    private double _pillHoverTarget;
    private long _pillAnimStartTicks;

    private bool _isGlitterActive;
    private long _glitterStartTicks;

    private int _displayedYear;
    private int _displayedMonth;
    private DateTime? _selectedDate;

    private string _actionButtonText = "Today";

    public CalendarCardSurface()
    {
        Width = CalendarPopupTheme.WindowWidth;
        Height = CalendarPopupTheme.WindowHeight;
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
        Cursor = Cursors.Arrow;

        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.LowQuality);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        DateTime today = DateTime.Today;
        _displayedYear = today.Year;
        _displayedMonth = today.Month;
        _selectedDate = today;

        _watermarkImage = LoadWatermarkImage();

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

        _headerTextBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.HeaderTextColor));
        _headerTextShadowBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.HeaderTextShadowColor));
        _weekdaySundayBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.WeekdaySundayColor));
        _weekdayDefaultBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.WeekdayDefaultColor));
        _gridDividerPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.GridDividerColor)),
            1.0));
        _daySundayBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.DaySundayColor));
        _dayDefaultBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.DayDefaultColor));
        _dayHoverFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.DayHoverFill));
        _dayHoverBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.DayHoverBorder)),
            1.0));
        _dayPressedFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.DayPressedFill));
        _daySelectedFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.DaySelectedFill));
        _daySelectedBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.DaySelectedBorder)),
            1.25));
        _todayFocusFillBrush = Freeze(new LinearGradientBrush(
            CalendarPopupTheme.TodayFocusFillTop,
            CalendarPopupTheme.TodayFocusFillBottom,
            new Point(0, 0),
            new Point(0, 1)));
        _todaySubtleFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.TodaySubtleFill));
        _todaySubtleBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.TodaySubtleBorder)),
            1.35));
        _todayBrightGoldBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.TodayBrightGoldColor));
        _todayCreamWhiteBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.TodayCreamWhiteColor));
        _todayFocusStaticBorderPen = Freeze(new Pen(
            Freeze(new SolidColorBrush(CalendarPopupTheme.TodayAccentColor)),
            1.75));

        _pillPressedFillBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(CalendarPopupTheme.PillPressedTop, 0.00),
                new(CalendarPopupTheme.PillPressedMid, 0.48),
                new(CalendarPopupTheme.PillPressedBottom, 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));
        _pillRimNormalPen = CreateFrozenPillRimPen(145);
        _pillRimPressedPen = CreateFrozenPillRimPen(80);

        _closePressedFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.ClosePressedFill));
        _closeHoverFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.CloseHoverFill));
        _closeHoverBorderPen = Freeze(new Pen(Freeze(new SolidColorBrush(CalendarPopupTheme.CloseHoverBorder)), 1.0));
        _closeGlyphNormalPen = CreateFrozenRoundPen(CalendarPopupTheme.CloseGlyphNormal, CalendarPopupTheme.CloseButtonStrokeThickness);
        _closeGlyphHoverPen = CreateFrozenRoundPen(CalendarPopupTheme.CloseGlyphHover, CalendarPopupTheme.CloseButtonStrokeThickness);
        _closeGlyphPressedPen = CreateFrozenRoundPen(CalendarPopupTheme.CloseGlyphPressed, CalendarPopupTheme.CloseButtonStrokeThickness);

        _navPressedFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.NavPressedFill));
        _navHoverFillBrush = Freeze(new SolidColorBrush(CalendarPopupTheme.NavHoverFill));
        _navHoverBorderPen = Freeze(new Pen(Freeze(new SolidColorBrush(CalendarPopupTheme.NavHoverBorder)), 1.0));
        _navGlyphNormalPen = CreateFrozenRoundPen(CalendarPopupTheme.NavGlyphNormal, 2.0);
        _navGlyphHoverPen = CreateFrozenRoundPen(CalendarPopupTheme.NavGlyphHover, 2.0);
        _navGlyphPressedPen = CreateFrozenRoundPen(CalendarPopupTheme.NavGlyphPressed, 2.0);
        _prevChevronGeometry = CreateNavChevronGeometry(CalendarPopupTheme.PrevButtonRect, isPrev: true);
        _nextChevronGeometry = CreateNavChevronGeometry(CalendarPopupTheme.NextButtonRect, isPrev: false);
    }

    public int DisplayedYear => _displayedYear;

    public int DisplayedMonth => _displayedMonth;

    public DateTime? SelectedDate => _selectedDate;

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
        _isPillHoverAnimating = false;
        _isGlitterActive = false;
        SyncAnimationLoop();
    }

    public void NavigateMonth(int deltaMonths, bool coalesce = false)
    {
        long totalMonths = ((long)_displayedYear * 12 + (_displayedMonth - 1)) + deltaMonths;
        const long minMonths = 1L * 12;
        const long maxMonths = 9999L * 12 + 11;
        totalMonths = Math.Clamp(totalMonths, minMonths, maxMonths);

        int targetYear = (int)(totalMonths / 12);
        int targetMonth = (int)(totalMonths % 12) + 1;
        NavigateToMonthYear(targetYear, targetMonth, coalesce);
    }

    public void NavigateYear(int deltaYears, bool coalesce = false)
    {
        int targetYear = Math.Clamp(_displayedYear + deltaYears, 1, 9999);
        NavigateToMonthYear(targetYear, _displayedMonth, coalesce);
    }

    private void NavigateToMonthYear(int targetYear, int targetMonth, bool coalesce = false)
    {
        if (targetYear < 1 || targetYear > 9999 || targetMonth < 1 || targetMonth > 12)
        {
            return;
        }

        if (targetYear == _displayedYear && targetMonth == _displayedMonth)
        {
            return;
        }

        if (_selectedDate.HasValue
            && _selectedDate.Value.Year == _displayedYear
            && _selectedDate.Value.Month == _displayedMonth)
        {
            int clampedDay = Math.Min(_selectedDate.Value.Day, DateTime.DaysInMonth(targetYear, targetMonth));
            _selectedDate = new DateTime(targetYear, targetMonth, clampedDay);
        }

        _displayedYear = targetYear;
        _displayedMonth = targetMonth;

        DateTime today = DateTime.Today;
        if (_displayedYear != today.Year || _displayedMonth != today.Month)
        {
            _isGlitterActive = false;
            SyncAnimationLoop();
        }

        if (!coalesce || !HasQueuedNavKey())
        {
            RequestVisualRefresh();
        }
    }

    public void JumpToToday(bool triggerGlitter = true)
    {
        DateTime today = DateTime.Today;
        _displayedYear = today.Year;
        _displayedMonth = today.Month;
        _selectedDate = today;

        if (triggerGlitter)
        {
            _glitterEffect.Reset();
            _glitterStartTicks = Stopwatch.GetTimestamp();
            _isGlitterActive = true;
            SyncAnimationLoop();
        }

        RequestVisualRefresh();
    }

    private void RequestVisualRefresh()
    {
        if (!_suppressInvalidate)
        {
            InvalidateVisual();
        }
    }

    private void SyncAnimationLoop()
    {
        bool needAnim = _isPillHoverAnimating || _isGlitterActive;
        if (needAnim && !_renderLoopAttached)
        {
            CompositionTarget.Rendering += OnCompositionRendering;
            _renderLoopAttached = true;
        }
        else if (!needAnim && _renderLoopAttached)
        {
            CompositionTarget.Rendering -= OnCompositionRendering;
            _renderLoopAttached = false;
        }
    }

    private IntPtr TryGetHwnd()
    {
        return PresentationSource.FromVisual(this) is HwndSource source ? source.Handle : IntPtr.Zero;
    }

    private bool HasQueuedNavKey()
    {
        IntPtr hwnd = TryGetHwnd();
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }
        if (!PeekMessage(out NativeMsg nextMsg, hwnd, WmKeyDown, WmKeyDown, PmNoRemove))
        {
            return false;
        }

        int vk = nextMsg.wParam.ToInt32();
        return vk == VkLeft || vk == VkRight || vk == VkUp || vk == VkDown;
    }

    private bool HasQueuedMouseMove()
    {
        IntPtr hwnd = TryGetHwnd();
        return hwnd != IntPtr.Zero && PeekMessage(out _, hwnd, WmMouseMove, WmMouseMove, PmNoRemove);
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
        EnsureStaticCache(pixelsPerDip);

        if (_cachedStaticChrome is not null)
        {
            dc.DrawImage(
                _cachedStaticChrome,
                new Rect(0, 0, CalendarPopupTheme.WindowWidth, CalendarPopupTheme.WindowHeight));
        }

        DrawCloseButton(dc, _closeHovered, _pressedTarget == HitTarget.CloseButton && _closeHovered);
        DrawHeaderControls(dc, pixelsPerDip);
        DrawCalendarGrid(dc, pixelsPerDip);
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

        if (_prevHovered)
        {
            _prevHovered = false;
            dirty = true;
        }

        if (_nextHovered)
        {
            _nextHovered = false;
            dirty = true;
        }

        if (_hoveredDayCellIndex != -1)
        {
            _hoveredDayCellIndex = -1;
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

        if (CalendarPopupTheme.HitTestPrevButton(pt))
        {
            _pressedTarget = HitTarget.PrevButton;
            _prevHovered = true;
            CaptureMouse();
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestNextButton(pt))
        {
            _pressedTarget = HitTarget.NextButton;
            _nextHovered = true;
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

        int dayCellIndex = HitTestActiveDayCell(pt);
        if (dayCellIndex >= 0)
        {
            _pressedTarget = HitTarget.DayCell;
            _pressedDayCellIndex = dayCellIndex;
            _hoveredDayCellIndex = dayCellIndex;
            CaptureMouse();
            InvalidateVisual();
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
        int pressedCell = _pressedDayCellIndex;
        _pressedTarget = HitTarget.None;
        _pressedDayCellIndex = -1;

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

        if (target == HitTarget.PrevButton && CalendarPopupTheme.HitTestPrevButton(pt))
        {
            NavigateMonth(-1);
            UpdateHoverStates(pt);
            e.Handled = true;
            return;
        }

        if (target == HitTarget.NextButton && CalendarPopupTheme.HitTestNextButton(pt))
        {
            NavigateMonth(1);
            UpdateHoverStates(pt);
            e.Handled = true;
            return;
        }

        if (target == HitTarget.DayCell && pressedCell >= 0 && HitTestActiveDayCell(pt) == pressedCell)
        {
            int day = GetDayForCellIndex(pressedCell);
            if (day > 0)
            {
                _selectedDate = new DateTime(_displayedYear, _displayedMonth, day);
            }

            UpdateHoverStates(pt);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (target == HitTarget.PillButton && CalendarPopupTheme.HitTestPillButton(pt, isPressed: true))
        {
            _suppressInvalidate = true;
            UpdateHoverStates(pt);
            ActionButtonClicked?.Invoke(this, EventArgs.Empty);
            _suppressInvalidate = false;
            InvalidateVisual();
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
            _pressedDayCellIndex = -1;
            InvalidateVisual();
        }
    }

    private void UpdateHoverStates(Point pt)
    {
        bool closeHit = CalendarPopupTheme.HitTestCloseButton(pt);
        bool prevHit = CalendarPopupTheme.HitTestPrevButton(pt);
        bool nextHit = CalendarPopupTheme.HitTestNextButton(pt);
        int dayCellHit = HitTestActiveDayCell(pt);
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

            if (_prevHovered != prevHit)
            {
                _prevHovered = prevHit;
                needsRender = true;
            }

            if (_nextHovered != nextHit)
            {
                _nextHovered = nextHit;
                needsRender = true;
            }

            if (_hoveredDayCellIndex != dayCellHit)
            {
                _hoveredDayCellIndex = dayCellHit;
                needsRender = true;
            }

            if (_pillHovered != pillHit)
            {
                _pillHovered = pillHit;
                StartPillHoverAnimation(pillHit ? 1.0 : 0.0);
            }

            Cursor = (closeHit || prevHit || nextHit || pillHit || dayCellHit >= 0)
                ? Cursors.Hand
                : Cursors.Arrow;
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
        else if (_pressedTarget == HitTarget.PrevButton)
        {
            if (_prevHovered != prevHit)
            {
                _prevHovered = prevHit;
                needsRender = true;
            }
            Cursor = Cursors.Hand;
        }
        else if (_pressedTarget == HitTarget.NextButton)
        {
            if (_nextHovered != nextHit)
            {
                _nextHovered = nextHit;
                needsRender = true;
            }
            Cursor = Cursors.Hand;
        }
        else if (_pressedTarget == HitTarget.DayCell)
        {
            int nextHover = dayCellHit == _pressedDayCellIndex ? dayCellHit : -1;
            if (_hoveredDayCellIndex != nextHover)
            {
                _hoveredDayCellIndex = nextHover;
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

        if (needsRender && !_suppressInvalidate && !HasQueuedMouseMove())
        {
            InvalidateVisual();
        }
    }

    private void StartPillHoverAnimation(double target)
    {
        if (Math.Abs(_pillHoverProgress - target) < 0.001 && !_isPillHoverAnimating)
        {
            return;
        }

        _pillHoverStart = _pillHoverProgress;
        _pillHoverTarget = target;
        _pillAnimStartTicks = Stopwatch.GetTimestamp();
        _isPillHoverAnimating = true;
        SyncAnimationLoop();
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        long nowTicks = Stopwatch.GetTimestamp();
        bool rendered = false;

        if (_isPillHoverAnimating)
        {
            double elapsedMs = (nowTicks - _pillAnimStartTicks) * 1000.0 / Stopwatch.Frequency;
            double durationMs = CalendarPopupTheme.PillHoverDuration.TotalMilliseconds;
            double t = durationMs <= 0 ? 1.0 : Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);

            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            _pillHoverProgress = _pillHoverStart + (_pillHoverTarget - _pillHoverStart) * eased;

            if (t >= 1.0)
            {
                _pillHoverProgress = _pillHoverTarget;
                _isPillHoverAnimating = false;
            }
            rendered = true;
        }

        if (_isGlitterActive)
        {
            double elapsedMs = (nowTicks - _glitterStartTicks) * 1000.0 / Stopwatch.Frequency;
            if (elapsedMs >= CalendarPopupTheme.GlitterDuration.TotalMilliseconds)
            {
                _isGlitterActive = false;
            }
            rendered = true;
        }

        SyncAnimationLoop();

        if (rendered && !_suppressInvalidate)
        {
            InvalidateVisual();
        }
    }

    private int HitTestActiveDayCell(Point pt)
    {
        int cellIndex = CalendarPopupTheme.HitTestDayCellIndex(pt);
        return GetDayForCellIndex(cellIndex) > 0 ? cellIndex : -1;
    }

    private int GetDayForCellIndex(int cellIndex)
    {
        if (cellIndex < 0 || cellIndex >= CalendarPopupTheme.CalendarRows * CalendarPopupTheme.CalendarColumns)
        {
            return 0;
        }

        int firstDayOfWeek = (int)new DateTime(_displayedYear, _displayedMonth, 1).DayOfWeek;
        int daysInMonth = DateTime.DaysInMonth(_displayedYear, _displayedMonth);
        int day = cellIndex - firstDayOfWeek + 1;
        return (day >= 1 && day <= daysInMonth) ? day : 0;
    }

    private int GetCellIndexForDay(int day)
    {
        int firstDayOfWeek = (int)new DateTime(_displayedYear, _displayedMonth, 1).DayOfWeek;
        return firstDayOfWeek + (day - 1);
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

    private void DrawWatermark(DrawingContext dc)
    {
        if (_watermarkImage is null)
        {
            return;
        }

        dc.PushClip(_bodyGeometry);
        dc.PushOpacity(CalendarPopupTheme.WatermarkOpacity);
        dc.DrawImage(_watermarkImage, CalendarPopupTheme.WatermarkRect);
        dc.Pop();
        dc.Pop();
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

    private void EnsureStaticCache(double pixelsPerDip)
    {
        if (_cachedStaticChrome is not null && Math.Abs(_cachedStaticDpi - pixelsPerDip) < 0.0001)
        {
            return;
        }

        _cachedStaticDpi = pixelsPerDip;
        Array.Clear(_dayTextCache);
        _cachedMonthKey = null;
        _cachedMonthFormatted = null;
        _cachedYearKey = -1;
        _cachedYearFormatted = null;
        _cachedPillKey = null;
        _cachedPillFormatted = null;

        double dpi = 96.0 * pixelsPerDip;
        int physW = Math.Max(1, (int)Math.Ceiling(CalendarPopupTheme.WindowWidth * pixelsPerDip));
        int physH = Math.Max(1, (int)Math.Ceiling(CalendarPopupTheme.WindowHeight * pixelsPerDip));

        var staticVisual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(staticVisual, BitmapScalingMode.HighQuality);
        using (DrawingContext dc = staticVisual.RenderOpen())
        {
            DrawCardOuterShadow(dc);
            DrawDarkBody(dc);
            DrawWatermark(dc);
            DrawWeekdayHeader(dc, pixelsPerDip);
            DrawRedHeader(dc);
            DrawBindingRings(dc);
        }

        var chromeRtb = new RenderTargetBitmap(physW, physH, dpi, dpi, PixelFormats.Pbgra32);
        chromeRtb.Render(staticVisual);
        chromeRtb.Freeze();
        _cachedStaticChrome = chromeRtb;

        _cachedPillShadowNormal = CreatePillShadowSprite(pressed: false, pixelsPerDip);
        _cachedPillShadowPressed = CreatePillShadowSprite(pressed: true, pixelsPerDip);
    }

    private void DrawWeekdayHeader(DrawingContext dc, double pixelsPerDip)
    {
        for (int col = 0; col < CalendarPopupTheme.CalendarColumns; col++)
        {
            Brush labelBrush = col == 0 ? _weekdaySundayBrush : _weekdayDefaultBrush;
            var labelText = new FormattedText(
                WeekdayLabels[col],
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                WeekdayTypeface,
                11.5,
                labelBrush,
                pixelsPerDip);

            double slotLeft = CalendarPopupTheme.ContentRect.Left + col * CalendarPopupTheme.GridColumnWidth;
            double x = slotLeft + (CalendarPopupTheme.GridColumnWidth - labelText.Width) * 0.5;
            double y = CalendarPopupTheme.WeekdayHeaderTop + (CalendarPopupTheme.WeekdayHeaderHeight - labelText.Height) * 0.5;
            dc.DrawText(labelText, new Point(x, y));
        }

        dc.DrawLine(
            _gridDividerPen,
            new Point(CalendarPopupTheme.ContentRect.Left, CalendarPopupTheme.GridDividerY),
            new Point(CalendarPopupTheme.ContentRect.Right, CalendarPopupTheme.GridDividerY));
    }

    private static BitmapSource CreatePillShadowSprite(bool pressed, double pixelsPerDip)
    {
        double spriteW = CalendarPopupTheme.PillWidth + PillShadowPadX * 2.0;
        double spriteH = CalendarPopupTheme.PillHeight + 38.0;
        double dpi = 96.0 * pixelsPerDip;
        int physW = Math.Max(1, (int)Math.Ceiling(spriteW * pixelsPerDip));
        int physH = Math.Max(1, (int)Math.Ceiling(spriteH * pixelsPerDip));

        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            var baseRect = new Rect(PillShadowPadX, PillShadowPadY, CalendarPopupTheme.PillWidth, CalendarPopupTheme.PillHeight);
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
                    baseRect.Left - 0.75 * spread,
                    baseRect.Top - 0.35 * spread + offsetY,
                    baseRect.Width + 1.50 * spread,
                    baseRect.Height + 1.35 * spread);

                double radius = CalendarPopupTheme.PillCornerRadius + 0.45 * spread;
                var brush = Freeze(new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)));
                dc.DrawRoundedRectangle(brush, null, shadowRect, radius, radius);
            }
        }

        var rtb = new RenderTargetBitmap(physW, physH, dpi, dpi, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private void DrawCloseButton(DrawingContext dc, bool hovered, bool pressed)
    {
        Rect rect = CalendarPopupTheme.CloseButtonRect;
        var center = new Point(rect.Left + rect.Width * 0.5, rect.Top + rect.Height * 0.5);
        double radius = rect.Width * 0.5;

        if (pressed)
        {
            dc.DrawEllipse(_closePressedFillBrush, null, center, radius, radius);
        }
        else if (hovered)
        {
            dc.DrawEllipse(_closeHoverFillBrush, _closeHoverBorderPen, center, radius - 0.5, radius - 0.5);
        }

        Pen glyphPen = pressed
            ? _closeGlyphPressedPen
            : hovered
                ? _closeGlyphHoverPen
                : _closeGlyphNormalPen;

        double inset = CalendarPopupTheme.CloseButtonCrossInset;
        double yShift = pressed ? 0.5 : 0.0;
        double left = rect.Left + inset;
        double right = rect.Right - inset;
        double top = rect.Top + inset + yShift;
        double bottom = rect.Bottom - inset + yShift;

        dc.DrawLine(glyphPen, new Point(left, top), new Point(right, bottom));
        dc.DrawLine(glyphPen, new Point(right, top), new Point(left, bottom));
    }

    private void DrawHeaderControls(DrawingContext dc, double pixelsPerDip)
    {
        bool prevPressed = _pressedTarget == HitTarget.PrevButton && _prevHovered;
        bool nextPressed = _pressedTarget == HitTarget.NextButton && _nextHovered;

        DrawHeaderNavButton(dc, CalendarPopupTheme.PrevButtonRect, isPrev: true, _prevHovered, prevPressed);
        DrawHeaderNavButton(dc, CalendarPopupTheme.NextButtonRect, isPrev: false, _nextHovered, nextPressed);

        string monthName = CultureInfo.InvariantCulture.DateTimeFormat
            .GetMonthName(_displayedMonth)
            .ToUpperInvariant();

        if (!string.Equals(_cachedMonthKey, monthName, StringComparison.Ordinal) || _cachedMonthFormatted is null)
        {
            _cachedMonthKey = monthName;
            _cachedMonthFormatted = new FormattedText(
                monthName,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                HeaderMonthTypeface,
                18.5,
                _headerTextBrush,
                pixelsPerDip);
        }

        var monthShadowFormatted = new FormattedText(
            monthName,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            HeaderMonthTypeface,
            18.5,
            _headerTextShadowBrush,
            pixelsPerDip);

        double mx = CalendarPopupTheme.HeaderMonthRect.Left + (CalendarPopupTheme.HeaderMonthRect.Width - _cachedMonthFormatted.Width) * 0.5;
        double my = CalendarPopupTheme.HeaderControlsCenterY - _cachedMonthFormatted.Height * 0.5;
        dc.DrawText(monthShadowFormatted, new Point(mx, my + 1.0));
        dc.DrawText(_cachedMonthFormatted, new Point(mx, my));

        if (_cachedYearKey != _displayedYear || _cachedYearFormatted is null)
        {
            _cachedYearKey = _displayedYear;
            string yearString = _displayedYear.ToString("D4", CultureInfo.InvariantCulture);
            _cachedYearFormatted = new FormattedText(
                yearString,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                HeaderYearTypeface,
                21.5,
                _headerTextBrush,
                pixelsPerDip);
        }

        string yearText = _displayedYear.ToString("D4", CultureInfo.InvariantCulture);
        var yearShadowFormatted = new FormattedText(
            yearText,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            HeaderYearTypeface,
            21.5,
            _headerTextShadowBrush,
            pixelsPerDip);

        double yx = CalendarPopupTheme.HeaderYearRightX - _cachedYearFormatted.Width;
        double yy = CalendarPopupTheme.HeaderControlsCenterY - _cachedYearFormatted.Height * 0.5;
        dc.DrawText(yearShadowFormatted, new Point(yx, yy + 1.0));
        dc.DrawText(_cachedYearFormatted, new Point(yx, yy));
    }

    private void DrawHeaderNavButton(DrawingContext dc, Rect rect, bool isPrev, bool hovered, bool pressed)
    {
        var center = new Point(rect.Left + rect.Width * 0.5, rect.Top + rect.Height * 0.5);
        double radius = rect.Width * 0.5;

        if (pressed)
        {
            dc.DrawEllipse(_navPressedFillBrush, null, center, radius, radius);
        }
        else if (hovered)
        {
            dc.DrawEllipse(_navHoverFillBrush, _navHoverBorderPen, center, radius - 0.5, radius - 0.5);
        }

        Pen glyphPen = pressed
            ? _navGlyphPressedPen
            : hovered
                ? _navGlyphHoverPen
                : _navGlyphNormalPen;
        Geometry chevron = isPrev ? _prevChevronGeometry : _nextChevronGeometry;

        if (pressed)
        {
            var pressShift = new TranslateTransform(0.0, CalendarPopupTheme.HeaderNavPressOffsetY);
            pressShift.Freeze();
            dc.PushTransform(pressShift);
            dc.DrawGeometry(null, glyphPen, chevron);
            dc.Pop();
        }
        else
        {
            dc.DrawGeometry(null, glyphPen, chevron);
        }
    }

    private FormattedText GetOrCreateDayText(int day, int styleIdx, double pixelsPerDip)
    {
        FormattedText? existing = _dayTextCache[day, styleIdx];
        if (existing is not null)
        {
            return existing;
        }

        Brush brush = styleIdx switch
        {
            1 or 3 => _daySundayBrush,
            4 => _todayBrightGoldBrush,
            5 => _todayCreamWhiteBrush,
            _ => _dayDefaultBrush
        };
        Typeface typeface = (styleIdx >= 2) ? DayBoldTypeface : DayNormalTypeface;
        var created = new FormattedText(
            day.ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            14.5,
            brush,
            pixelsPerDip);
        _dayTextCache[day, styleIdx] = created;
        return created;
    }

    private void DrawCalendarGrid(DrawingContext dc, double pixelsPerDip)
    {
        DateTime today = DateTime.Today;
        bool viewingTodayMonth = _displayedYear == today.Year && _displayedMonth == today.Month;
        int firstDayOfWeek = (int)new DateTime(_displayedYear, _displayedMonth, 1).DayOfWeek;
        int daysInMonth = DateTime.DaysInMonth(_displayedYear, _displayedMonth);

        bool renderGlitter = _isGlitterActive && viewingTodayMonth;
        double glitterElapsedSec = 0.0;
        double glitterProgress = 0.0;
        Rect todayCellRect = Rect.Empty;

        if (renderGlitter)
        {
            glitterElapsedSec = (Stopwatch.GetTimestamp() - _glitterStartTicks) / (double)Stopwatch.Frequency;
            glitterProgress = Math.Clamp(glitterElapsedSec / CalendarPopupTheme.GlitterDuration.TotalSeconds, 0.0, 1.0);
            if (glitterProgress >= 1.0)
            {
                renderGlitter = false;
            }
            else
            {
                int todayCellIndex = GetCellIndexForDay(today.Day);
                todayCellRect = CalendarPopupTheme.GetDayPillRect(
                    todayCellIndex / CalendarPopupTheme.CalendarColumns,
                    todayCellIndex % CalendarPopupTheme.CalendarColumns);

                dc.PushClip(_bodyGeometry);
                _glitterEffect.RenderBackGlow(dc, todayCellRect, glitterProgress);
                dc.Pop();
            }
        }

        for (int row = 0; row < CalendarPopupTheme.CalendarRows; row++)
        {
            for (int col = 0; col < CalendarPopupTheme.CalendarColumns; col++)
            {
                int cellIndex = row * CalendarPopupTheme.CalendarColumns + col;
                int day = cellIndex - firstDayOfWeek + 1;
                if (day < 1 || day > daysInMonth)
                {
                    continue;
                }

                Rect cellRect = CalendarPopupTheme.GetDayPillRect(row, col);
                bool isSunday = col == 0;
                bool isToday = viewingTodayMonth && day == today.Day;
                bool isSelected = _selectedDate.HasValue
                    && _selectedDate.Value.Year == _displayedYear
                    && _selectedDate.Value.Month == _displayedMonth
                    && _selectedDate.Value.Day == day;
                bool isHovered = _hoveredDayCellIndex == cellIndex
                    && (_pressedTarget == HitTarget.None || _pressedTarget == HitTarget.DayCell);
                bool isPressed = _pressedTarget == HitTarget.DayCell
                    && _pressedDayCellIndex == cellIndex
                    && isHovered;

                if (isToday)
                {
                    if (isSelected)
                    {
                        Pen focusPen = renderGlitter
                            ? Freeze(new Pen(Freeze(new SolidColorBrush(CalendarPopupTheme.LerpColor(
                                CalendarPopupTheme.TodayBrightGoldColor,
                                CalendarPopupTheme.TodayAccentColor,
                                glitterProgress))), 1.75))
                            : _todayFocusStaticBorderPen;
                        dc.DrawRoundedRectangle(
                            _todayFocusFillBrush,
                            focusPen,
                            cellRect,
                            CalendarPopupTheme.DayPillCornerRadius,
                            CalendarPopupTheme.DayPillCornerRadius);
                    }
                    else
                    {
                        dc.DrawRoundedRectangle(
                            _todaySubtleFillBrush,
                            _todaySubtleBorderPen,
                            cellRect,
                            CalendarPopupTheme.DayPillCornerRadius,
                            CalendarPopupTheme.DayPillCornerRadius);
                    }

                    if (isHovered && !isPressed)
                    {
                        dc.DrawRoundedRectangle(
                            _dayHoverFillBrush,
                            null,
                            cellRect,
                            CalendarPopupTheme.DayPillCornerRadius,
                            CalendarPopupTheme.DayPillCornerRadius);
                    }

                    if (renderGlitter)
                    {
                        _glitterEffect.RenderCellShimmer(dc, cellRect, glitterProgress);
                    }
                }
                else if (isSelected)
                {
                    dc.DrawRoundedRectangle(
                        _daySelectedFillBrush,
                        _daySelectedBorderPen,
                        cellRect,
                        CalendarPopupTheme.DayPillCornerRadius,
                        CalendarPopupTheme.DayPillCornerRadius);
                }
                else if (isPressed)
                {
                    dc.DrawRoundedRectangle(
                        _dayPressedFillBrush,
                        _dayHoverBorderPen,
                        cellRect,
                        CalendarPopupTheme.DayPillCornerRadius,
                        CalendarPopupTheme.DayPillCornerRadius);
                }
                else if (isHovered)
                {
                    dc.DrawRoundedRectangle(
                        _dayHoverFillBrush,
                        _dayHoverBorderPen,
                        cellRect,
                        CalendarPopupTheme.DayPillCornerRadius,
                        CalendarPopupTheme.DayPillCornerRadius);
                }

                int styleIdx = isToday
                    ? (isSelected ? 5 : 4)
                    : isSelected
                        ? (isSunday ? 3 : 2)
                        : (isSunday ? 1 : 0);
                FormattedText dayText = GetOrCreateDayText(day, styleIdx, pixelsPerDip);

                double textX = cellRect.Left + (cellRect.Width - dayText.Width) * 0.5;
                double textY = cellRect.Top + (cellRect.Height - dayText.Height) * 0.5;
                dc.DrawText(dayText, new Point(textX, textY));
            }
        }

        if (renderGlitter && !todayCellRect.IsEmpty)
        {
            dc.PushClip(_bodyGeometry);
            _glitterEffect.RenderSparkles(dc, todayCellRect, glitterElapsedSec, glitterProgress);
            dc.Pop();
        }
    }

    private static ImageSource? LoadWatermarkImage()
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri("pack://application:,,,/Assets/dotwpfgui.png", UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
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

        BitmapSource? shadowSprite = pressed ? _cachedPillShadowPressed : _cachedPillShadowNormal;
        if (shadowSprite is not null)
        {
            double spriteW = CalendarPopupTheme.PillWidth + PillShadowPadX * 2.0;
            double spriteH = CalendarPopupTheme.PillHeight + 38.0;
            dc.DrawImage(
                shadowSprite,
                new Rect(pillRect.Left - PillShadowPadX, pillRect.Top - PillShadowPadY, spriteW, spriteH));
        }

        Brush pillFillBrush;
        if (pressed)
        {
            pillFillBrush = _pillPressedFillBrush;
        }
        else
        {
            if (_cachedPillHoverFillBrush is null || Math.Abs(_cachedPillHoverBrushProgress - hoverProgress) > 0.0005)
            {
                _cachedPillHoverBrushProgress = hoverProgress;
                Color topColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalTop, CalendarPopupTheme.PillHoverTop, hoverProgress);
                Color midColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalMid, CalendarPopupTheme.PillHoverMid, hoverProgress);
                Color bottomColor = CalendarPopupTheme.LerpColor(CalendarPopupTheme.PillNormalBottom, CalendarPopupTheme.PillHoverBottom, hoverProgress);

                _cachedPillHoverFillBrush = Freeze(new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new(topColor, 0.00),
                        new(midColor, 0.48),
                        new(bottomColor, 1.00)
                    },
                    new Point(0, 0),
                    new Point(0, 1)));
            }

            pillFillBrush = _cachedPillHoverFillBrush;
        }

        dc.DrawRoundedRectangle(
            pillFillBrush,
            null,
            pillRect,
            CalendarPopupTheme.PillCornerRadius,
            CalendarPopupTheme.PillCornerRadius);

        var rimRect = new Rect(pillRect.Left + 1.0, pillRect.Top + 1.0, pillRect.Width - 2.0, pillRect.Height - 2.0);
        dc.DrawRoundedRectangle(
            null,
            pressed ? _pillRimPressedPen : _pillRimNormalPen,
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
            if (!string.Equals(_cachedPillKey, actionButtonText, StringComparison.Ordinal) || _cachedPillFormatted is null)
            {
                _cachedPillKey = actionButtonText;
                double fontSizeDip = 11.0 * 96.0 / 72.0;
                _cachedPillFormatted = new FormattedText(
                    actionButtonText,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    PillTypeface,
                    fontSizeDip,
                    _pillTextBrush,
                    pixelsPerDip);
            }

            double textX = pillRect.Left + (pillRect.Width - _cachedPillFormatted.Width) * 0.5;
            double textY = pillRect.Top + (pillRect.Height - _cachedPillFormatted.Height) * 0.5;
            dc.DrawText(_cachedPillFormatted, new Point(textX, textY));
        }
    }

    private static Pen CreateFrozenPillRimPen(byte rimAlpha)
    {
        var rimBrush = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(rimAlpha, 255, 255, 255), 0.00),
                new(Color.FromArgb(0, 255, 255, 255), 0.45),
                new(Color.FromArgb(0, 255, 255, 255), 1.00)
            },
            new Point(0, 0),
            new Point(0, 1)));
        return Freeze(new Pen(rimBrush, 1.4));
    }

    private static Pen CreateFrozenRoundPen(Color color, double thickness)
    {
        var pen = new Pen(Freeze(new SolidColorBrush(color)), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        return Freeze(pen);
    }

    private static Geometry CreateNavChevronGeometry(Rect rect, bool isPrev)
    {
        var center = new Point(rect.Left + rect.Width * 0.5, rect.Top + rect.Height * 0.5);
        double dx = 3.2;
        double dy = 5.2;

        var chevron = new StreamGeometry();
        using (StreamGeometryContext ctx = chevron.Open())
        {
            if (isPrev)
            {
                ctx.BeginFigure(new Point(center.X + dx * 0.65, center.Y - dy), false, false);
                ctx.LineTo(new Point(center.X - dx * 0.85, center.Y), true, false);
                ctx.LineTo(new Point(center.X + dx * 0.65, center.Y + dy), true, false);
            }
            else
            {
                ctx.BeginFigure(new Point(center.X - dx * 0.65, center.Y - dy), false, false);
                ctx.LineTo(new Point(center.X + dx * 0.85, center.Y), true, false);
                ctx.LineTo(new Point(center.X - dx * 0.65, center.Y + dy), true, false);
            }
        }
        chevron.Freeze();
        return chevron;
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
