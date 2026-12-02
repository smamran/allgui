using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI;

namespace dotwinuigui;

/// <summary>
/// Frameless, per-pixel transparent WinUI 3 popup window featuring exact antialiased vector chrome,
/// metallic binding rings, soft multi-layer shadows, draggable red header, and a clean content slot.
/// </summary>
public sealed partial class MainWindow : Window
{
    private enum CaptureTarget
    {
        None,
        HeaderDrag,
        CloseButton,
        PrevMonthButton,
        NextMonthButton,
        PillButton
    }

    public static readonly DependencyProperty ActionButtonTextProperty =
        DependencyProperty.RegisterAttached(
            "ActionButtonText",
            typeof(string),
            typeof(MainWindow),
            new PropertyMetadata("Today", OnActionButtonTextChanged));

    public static string GetActionButtonText(DependencyObject obj) => (string)obj.GetValue(ActionButtonTextProperty);
    public static void SetActionButtonText(DependencyObject obj, string value) => obj.SetValue(ActionButtonTextProperty, value);

    private readonly nint _hwnd;
    private readonly AppWindow _appWindow;
    private readonly CalendarView _calendarView;
    private readonly List<Rectangle> _pillShadowRects = new(CalendarPopupTheme.PillNormalShadowLayers);
    private readonly List<SolidColorBrush> _pillShadowNormalBrushes = new(CalendarPopupTheme.PillNormalShadowLayers);
    private readonly List<SolidColorBrush> _pillShadowPressedBrushes = new(CalendarPopupTheme.PillPressedShadowLayers);

    private readonly SolidColorBrush _navPressedFillBrush = new(CalendarPopupTheme.NavPressedFill);
    private readonly SolidColorBrush _navHoverFillBrush = new(CalendarPopupTheme.NavHoverFill);
    private readonly SolidColorBrush _navHoverBorderBrush = new(CalendarPopupTheme.NavHoverBorder);
    private readonly SolidColorBrush _navStrokeNormalBrush = new(CalendarPopupTheme.NavStrokeNormal);
    private readonly SolidColorBrush _navStrokeHoverBrush = new(CalendarPopupTheme.NavStrokeHover);
    private readonly SolidColorBrush _navStrokePressedBrush = new(CalendarPopupTheme.NavStrokePressed);

    private readonly SolidColorBrush _closePressedFillBrush = new(CalendarPopupTheme.ClosePressedFill);
    private readonly SolidColorBrush _closeHoverFillBrush = new(CalendarPopupTheme.CloseHoverFill);
    private readonly SolidColorBrush _closeHoverBorderBrush = new(CalendarPopupTheme.CloseHoverBorder);
    private readonly SolidColorBrush _closeStrokeNormalBrush = new(CalendarPopupTheme.CloseStrokeNormal);
    private readonly SolidColorBrush _closeStrokeHoverBrush = new(CalendarPopupTheme.CloseStrokeHover);
    private readonly SolidColorBrush _closeStrokePressedBrush = new(CalendarPopupTheme.CloseStrokePressed);

    private readonly LinearGradientBrush _pillFillBrush = CreateVerticalBrush(
        (0.00, CalendarPopupTheme.PillNormalTop),
        (0.48, CalendarPopupTheme.PillNormalMid),
        (1.00, CalendarPopupTheme.PillNormalBottom));
    private readonly LinearGradientBrush _pillSpecularBrush = CreateVerticalBrush(
        (0.00, Color.FromArgb(145, 255, 255, 255)),
        (0.45, Color.FromArgb(0, 255, 255, 255)),
        (1.00, Color.FromArgb(0, 255, 255, 255)));

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _clickThroughTimer;
    private readonly Stopwatch _pillAnimClock = new();
    private bool _pillRenderAttached;
    private bool? _lastPillShadowPressed;
    private bool? _lastPillVisualPressed;
    private NativeWindowHelper.POINT _lastPollCursor = new() { X = int.MinValue, Y = int.MinValue };

    private CaptureTarget _captureTarget = CaptureTarget.None;
    private bool _isCloseHovered;
    private bool _isClosePressed;
    private bool _isPrevHovered;
    private bool _isPrevPressed;
    private bool _isNextHovered;
    private bool _isNextPressed;
    private bool _isPillHovered;
    private bool _isPillPressed;

    private double _pillHoverProgress;
    private double _pillAnimStartProgress;
    private double _pillAnimTargetProgress;

    private NativeWindowHelper.POINT _dragStartCursor;
    private NativeWindowHelper.POINT _dragStartWindowPos;
    private bool _isDisposed;

    /// <summary>
    /// Raised when the user clicks the bottom overlapping yellow pill button.
    /// </summary>
    public event EventHandler? ActionButtonClicked;

    /// <summary>
    /// Gets or sets the centered label text displayed on the bottom yellow pill button.
    /// </summary>
    public string ActionButtonText
    {
        get => (string)RootGrid.GetValue(ActionButtonTextProperty);
        set => RootGrid.SetValue(ActionButtonTextProperty, value);
    }

    public MainWindow()
    {
        InitializeComponent();
        Title = "dotwinuigui";
        HostWindowMap.Add(RootGrid, this);

        SystemBackdrop = new TransparentSystemBackdrop();

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _appWindow = NativeWindowHelper.ConfigureFramelessTransparentWindow(
            this,
            CalendarPopupTheme.WindowWidth,
            CalendarPopupTheme.WindowHeight,
            @"Assets\dotwinuigui.ico");

        BuildVectorChrome();
        LoadWatermarkLogo();

        _calendarView = new CalendarView();
        _calendarView.MonthYearChanged += (_, _) => SyncHeaderCalendarText();
        BodyContentArea.Content = _calendarView;
        ActionButtonClicked += (_, _) => _calendarView.JumpToTodayAndGlitter();

        SyncHeaderCalendarText();
        UpdateNavButtonsVisuals();
        UpdateCloseButtonVisuals();
        UpdatePillButtonVisuals();

        _clickThroughTimer = DispatcherQueue.CreateTimer();
        _clickThroughTimer.Interval = TimeSpan.FromMilliseconds(33);
        _clickThroughTimer.Tick += OnClickThroughTick;
        _clickThroughTimer.Start();

        Activated += OnWindowActivated;
        Closed += OnWindowClosed;
    }

    private void OnActionButtonTextUpdated(string? text)
    {
        string value = text ?? string.Empty;
        if (PillLabelText is not null)
        {
            PillLabelText.Text = value;
        }
        if (PillButton is not null)
        {
            AutomationProperties.SetName(PillButton, value);
        }
    }

    private static readonly ConditionalWeakTable<Grid, MainWindow> HostWindowMap = new();

    private static void OnActionButtonTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Grid grid && HostWindowMap.TryGetValue(grid, out MainWindow? window))
        {
            window.OnActionButtonTextUpdated(e.NewValue as string);
        }
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        RootGrid.Focus(FocusState.Programmatic);
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated)
        {
            NativeWindowHelper.SetClickThrough(_hwnd, false);
            RootGrid.Focus(FocusState.Programmatic);
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isDisposed = true;
        if (_pillRenderAttached)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnPillCompositionRendering;
            _pillRenderAttached = false;
        }
        _clickThroughTimer.Stop();
        _calendarView.DisposeTimers();
        NativeWindowHelper.ClearWindowCache(_hwnd);
        if (_captureTarget == CaptureTarget.HeaderDrag)
        {
            NativeWindowHelper.ReleaseCapture();
        }
    }

    private void LoadWatermarkLogo()
    {
        const string resourceName = "dotwinuigui.Assets.dotwinuigui.png";
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream is not null)
        {
            var ms = new MemoryStream();
            stream.CopyTo(ms);
            ms.Position = 0;

            var bitmap = new BitmapImage();
            bitmap.SetSource(ms.AsRandomAccessStream());
            WatermarkImage.Source = bitmap;
            return;
        }

        string filePath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "dotwinuigui.png");
        if (File.Exists(filePath))
        {
            WatermarkImage.Source = new BitmapImage(new Uri(filePath));
        }
    }

    private void SyncHeaderCalendarText()
    {
        MonthTitleText.Text = _calendarView.DisplayMonthTitle;
        YearTitleText.Text = _calendarView.DisplayYearTitle;
    }

    private void UpdateNavButtonsVisuals()
    {
        UpdateNavButtonVisual(PrevMonthCircle, PrevMonthChevron, _isPrevHovered, _isPrevPressed);
        UpdateNavButtonVisual(NextMonthCircle, NextMonthChevron, _isNextHovered, _isNextPressed);
    }

    private void UpdateNavButtonVisual(Ellipse circle, Polyline chevron, bool isHovered, bool isPressed)
    {
        if (isPressed)
        {
            circle.Visibility = Visibility.Visible;
            circle.Fill = _navPressedFillBrush;
            circle.StrokeThickness = 0;
            circle.Stroke = null;
        }
        else if (isHovered)
        {
            circle.Visibility = Visibility.Visible;
            circle.Fill = _navHoverFillBrush;
            circle.StrokeThickness = 1.0;
            circle.Stroke = _navHoverBorderBrush;
        }
        else
        {
            circle.Visibility = Visibility.Collapsed;
        }

        chevron.Stroke = isPressed
            ? _navStrokePressedBrush
            : isHovered
                ? _navStrokeHoverBrush
                : _navStrokeNormalBrush;
    }

    private void BuildVectorChrome()
    {
        BuildCardShadow();
        BuildMainDarkBody();
        BuildRedHeader();
        BuildMetallicRings();
        BuildPillShadows();

        PillBackground.Fill = _pillFillBrush;
        PillInnerSpecular.Stroke = _pillSpecularBrush;
        PillOuterBorder.Stroke = new SolidColorBrush(CalendarPopupTheme.PillBorderColor);
        PillLabelText.Foreground = new SolidColorBrush(CalendarPopupTheme.PillTextColor);
        PillLabelText.Text = ActionButtonText;
    }

    private void BuildCardShadow()
    {
        Rect card = CalendarPopupTheme.CardRect;
        for (int i = CalendarPopupTheme.CardShadowLayers; i >= 1; i--)
        {
            double ratio = i / (double)CalendarPopupTheme.CardShadowLayers;
            double spread = CalendarPopupTheme.CardShadowMaxSpread * ratio;
            double offsetY = CalendarPopupTheme.CardShadowOffsetY;
            byte alpha = (byte)Math.Round(Math.Pow(1.0 - ratio, 2.0) * CalendarPopupTheme.CardShadowBaseAlpha);
            double radius = CalendarPopupTheme.CardCornerRadius + 0.45 * spread;

            double left = card.X - 0.85 * spread;
            double top = card.Y - 0.45 * spread + offsetY;
            double right = card.X + card.Width + 0.85 * spread;
            double bottom = card.Y + card.Height + spread + offsetY;

            var shadowRect = new Rectangle
            {
                Width = right - left,
                Height = bottom - top,
                RadiusX = radius,
                RadiusY = radius,
                Fill = new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0))
            };

            Canvas.SetLeft(shadowRect, left);
            Canvas.SetTop(shadowRect, top);
            CardShadowLayer.Children.Add(shadowRect);
        }
    }

    private void BuildMainDarkBody()
    {
        double left = CalendarPopupTheme.CardRect.X;
        double right = CalendarPopupTheme.CardRight;
        double top = CalendarPopupTheme.HeaderBottom; // 124
        double bottom = CalendarPopupTheme.CardBottom; // 566
        double r = CalendarPopupTheme.CardCornerRadius;

        var bodyFigure = new PathFigure
        {
            StartPoint = new Point(left, top),
            IsClosed = true,
            IsFilled = true
        };
        bodyFigure.Segments.Add(new LineSegment { Point = new Point(right, top) });
        bodyFigure.Segments.Add(new LineSegment { Point = new Point(right, bottom - r) });
        bodyFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(right - r, bottom),
            Size = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });
        bodyFigure.Segments.Add(new LineSegment { Point = new Point(left + r, bottom) });
        bodyFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(left, bottom - r),
            Size = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });

        var bodyGeometry = new PathGeometry();
        bodyGeometry.Figures.Add(bodyFigure);

        BodyShape.Data = bodyGeometry;
        BodyShape.Fill = CreateVerticalBrush(
            (0.0, CalendarPopupTheme.BodyGradientTop),
            (1.0, CalendarPopupTheme.BodyGradientBottom));

        // 1px subtle top seam highlight at y = 124.5
        BodyTopSeam.X1 = left;
        BodyTopSeam.Y1 = top + 0.5;
        BodyTopSeam.X2 = right;
        BodyTopSeam.Y2 = top + 0.5;
        BodyTopSeam.StrokeThickness = 1.0;
        BodyTopSeam.Stroke = new SolidColorBrush(CalendarPopupTheme.BodyTopSeamColor);

        // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
        const double inset = 0.6;
        double innerR = r - inset;
        var innerFigure = new PathFigure
        {
            StartPoint = new Point(left + inset, top),
            IsClosed = false,
            IsFilled = false
        };
        innerFigure.Segments.Add(new LineSegment { Point = new Point(left + inset, bottom - r) });
        innerFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(left + r, bottom - inset),
            Size = new Size(innerR, innerR),
            SweepDirection = SweepDirection.Counterclockwise,
            IsLargeArc = false
        });
        innerFigure.Segments.Add(new LineSegment { Point = new Point(right - r, bottom - inset) });
        innerFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(right - inset, bottom - r),
            Size = new Size(innerR, innerR),
            SweepDirection = SweepDirection.Counterclockwise,
            IsLargeArc = false
        });
        innerFigure.Segments.Add(new LineSegment { Point = new Point(right - inset, top) });

        var innerGeometry = new PathGeometry();
        innerGeometry.Figures.Add(innerFigure);

        BodyInnerBorder.Data = innerGeometry;
        BodyInnerBorder.StrokeThickness = 1.0;
        BodyInnerBorder.Stroke = new SolidColorBrush(CalendarPopupTheme.BodyInnerBorderColor);
    }

    private void BuildRedHeader()
    {
        double left = CalendarPopupTheme.HeaderRect.X;
        double top = CalendarPopupTheme.HeaderRect.Y;
        double right = CalendarPopupTheme.CardRight;
        double bottom = CalendarPopupTheme.HeaderBottom;
        double r = CalendarPopupTheme.CardCornerRadius;

        var headerFigure = new PathFigure
        {
            StartPoint = new Point(left, bottom),
            IsClosed = true,
            IsFilled = true
        };
        headerFigure.Segments.Add(new LineSegment { Point = new Point(left, top + r) });
        headerFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(left + r, top),
            Size = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });
        headerFigure.Segments.Add(new LineSegment { Point = new Point(right - r, top) });
        headerFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(right, top + r),
            Size = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });
        headerFigure.Segments.Add(new LineSegment { Point = new Point(right, bottom) });

        var headerGeometry = new PathGeometry();
        headerGeometry.Figures.Add(headerFigure);

        HeaderShape.Data = headerGeometry;
        HeaderShape.Fill = CreateVerticalBrush(
            (0.00, CalendarPopupTheme.HeaderStop0),
            (0.55, CalendarPopupTheme.HeaderStop55),
            (1.00, CalendarPopupTheme.HeaderStop100));

        // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
        const double glossInset = 0.75;
        double glossR = r - glossInset;
        var glossFigure = new PathFigure
        {
            StartPoint = new Point(left + glossInset, top + r),
            IsClosed = false,
            IsFilled = false
        };
        glossFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(left + r, top + glossInset),
            Size = new Size(glossR, glossR),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });
        glossFigure.Segments.Add(new LineSegment { Point = new Point(right - r, top + glossInset) });
        glossFigure.Segments.Add(new ArcSegment
        {
            Point = new Point(right - glossInset, top + r),
            Size = new Size(glossR, glossR),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });

        var glossGeometry = new PathGeometry();
        glossGeometry.Figures.Add(glossFigure);

        HeaderGloss.Data = glossGeometry;
        HeaderGloss.StrokeThickness = 1.3;
        HeaderGloss.Stroke = new SolidColorBrush(CalendarPopupTheme.HeaderGlossColor);
        HeaderGloss.StrokeStartLineCap = PenLineCap.Round;
        HeaderGloss.StrokeEndLineCap = PenLineCap.Round;

        // Bottom divider seam at y = 123.5 (1.2px stroke)
        HeaderBottomSeam.X1 = left;
        HeaderBottomSeam.Y1 = bottom - 0.5;
        HeaderBottomSeam.X2 = right;
        HeaderBottomSeam.Y2 = bottom - 0.5;
        HeaderBottomSeam.StrokeThickness = 1.2;
        HeaderBottomSeam.Stroke = new SolidColorBrush(CalendarPopupTheme.HeaderBottomSeamColor);
    }

    private void BuildMetallicRings()
    {
        double ringTop = CalendarPopupTheme.RingTop;
        double grommetY = CalendarPopupTheme.GrommetY;
        double ringBottom = CalendarPopupTheme.RingBottom;
        double ringHeight = ringBottom - ringTop;
        double ringWidth = CalendarPopupTheme.RingWidth;
        double ringRadius = CalendarPopupTheme.RingCornerRadius;

        for (int i = 0; i < CalendarPopupTheme.RingCount; i++)
        {
            double cx = CalendarPopupTheme.GetRingCenterX(i);

            // 1. Cast shadow onto header: capsule (cx - 8.5, cardRect.top + 1.0, 18.0, 24.0)
            var castShadow = new Rectangle
            {
                Width = 18.0,
                Height = 24.0,
                RadiusX = 9.0,
                RadiusY = 9.0,
                Fill = new SolidColorBrush(CalendarPopupTheme.RingCastShadowColor)
            };
            Canvas.SetLeft(castShadow, cx - 8.5);
            Canvas.SetTop(castShadow, CalendarPopupTheme.CardRect.Y + 1.0);
            RingsLayer.Children.Add(castShadow);

            // 2. Grommet outer recessed rim: circle radius 12.0
            double outerD = CalendarPopupTheme.GrommetOuterRadius * 2.0;
            var grommetRim = new Ellipse
            {
                Width = outerD,
                Height = outerD,
                Fill = CreateVerticalBrush(
                    (0.0, CalendarPopupTheme.GrommetRimTop),
                    (1.0, CalendarPopupTheme.GrommetRimBottom))
            };
            Canvas.SetLeft(grommetRim, cx - CalendarPopupTheme.GrommetOuterRadius);
            Canvas.SetTop(grommetRim, grommetY - CalendarPopupTheme.GrommetOuterRadius);
            RingsLayer.Children.Add(grommetRim);

            // 3. Dark hole interior: circle radius 10.5, radial gradient shifted y + 1.5
            double holeD = CalendarPopupTheme.GrommetRadius * 2.0;
            double shiftedOriginY = 0.5 + 1.5 / holeD;
            var holeBrush = new RadialGradientBrush
            {
                Center = new Point(0.5, shiftedOriginY),
                GradientOrigin = new Point(0.5, shiftedOriginY),
                RadiusX = 0.5,
                RadiusY = 0.5
            };
            holeBrush.GradientStops.Add(new GradientStop { Offset = 0.00, Color = CalendarPopupTheme.GrommetHoleStop0 });
            holeBrush.GradientStops.Add(new GradientStop { Offset = 0.75, Color = CalendarPopupTheme.GrommetHoleStop75 });
            holeBrush.GradientStops.Add(new GradientStop { Offset = 1.00, Color = CalendarPopupTheme.GrommetHoleStop100 });

            var grommetHole = new Ellipse
            {
                Width = holeD,
                Height = holeD,
                Fill = holeBrush
            };
            Canvas.SetLeft(grommetHole, cx - CalendarPopupTheme.GrommetRadius);
            Canvas.SetTop(grommetHole, grommetY - CalendarPopupTheme.GrommetRadius);
            RingsLayer.Children.Add(grommetHole);

            // 4. Vertical ring capsule (cx - 6.5, ringTop, 13.0, ringBottom - ringTop), radius 6.5
            double ringLeft = cx - ringWidth * 0.5;
            var ringHost = new Canvas
            {
                Width = ringWidth,
                Height = ringHeight
            };
            Visual ringVisual = ElementCompositionPreview.GetElementVisual(ringHost);
            Compositor compositor = ringVisual.Compositor;
            CompositionRoundedRectangleGeometry clipGeom = compositor.CreateRoundedRectangleGeometry();
            clipGeom.Size = new Vector2((float)ringWidth, (float)ringHeight);
            clipGeom.CornerRadius = new Vector2((float)ringRadius, (float)ringRadius);
            ringVisual.Clip = compositor.CreateGeometricClip(clipGeom);
            Canvas.SetLeft(ringHost, ringLeft);
            Canvas.SetTop(ringHost, ringTop);

            // 4a. Horizontal cylindrical metallic gradient
            var cylinderRect = new Rectangle
            {
                Width = ringWidth,
                Height = ringHeight,
                RadiusX = ringRadius,
                RadiusY = ringRadius,
                Fill = CreateHorizontalBrush(
                    (0.00, CalendarPopupTheme.RingMetalStop0),
                    (0.18, CalendarPopupTheme.RingMetalStop18),
                    (0.36, CalendarPopupTheme.RingMetalStop36),
                    (0.56, CalendarPopupTheme.RingMetalStop56),
                    (0.82, CalendarPopupTheme.RingMetalStop82),
                    (1.00, CalendarPopupTheme.RingMetalStop100))
            };
            ringHost.Children.Add(cylinderRect);

            // 4b. Vertical depth overlay
            var depthRect = new Rectangle
            {
                Width = ringWidth,
                Height = ringHeight,
                RadiusX = ringRadius,
                RadiusY = ringRadius,
                Fill = CreateVerticalBrush(
                    (0.00, CalendarPopupTheme.RingDepthStop0),
                    (0.22, CalendarPopupTheme.RingDepthStop22),
                    (0.72, CalendarPopupTheme.RingDepthStop72),
                    (1.00, CalendarPopupTheme.RingDepthStop100))
            };
            ringHost.Children.Add(depthRect);

            // 4c. Specular highlight line clipped inside capsule at x = 13.0 * 0.34
            double specX = ringWidth * 0.34;
            var specLine = new Line
            {
                X1 = specX,
                Y1 = 3.5,
                X2 = specX,
                Y2 = ringHeight - 4.0,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Stroke = CreateVerticalBrush(
                    (0.00, CalendarPopupTheme.RingSpecularTop),
                    (0.50, CalendarPopupTheme.RingSpecularMid),
                    (1.00, CalendarPopupTheme.RingSpecularBottom))
            };
            ringHost.Children.Add(specLine);

            // 4d. Outer contour: 0.9px stroke
            var contourRect = new Rectangle
            {
                Width = ringWidth,
                Height = ringHeight,
                RadiusX = ringRadius,
                RadiusY = ringRadius,
                Fill = new SolidColorBrush(Colors.Transparent),
                StrokeThickness = 0.9,
                Stroke = new SolidColorBrush(CalendarPopupTheme.RingContourColor)
            };
            ringHost.Children.Add(contourRect);

            RingsLayer.Children.Add(ringHost);
        }
    }

    private void BuildPillShadows()
    {
        for (int i = 0; i < CalendarPopupTheme.PillNormalShadowLayers; i++)
        {
            int layerNum = CalendarPopupTheme.PillNormalShadowLayers - i;
            double ratio = layerNum / (double)CalendarPopupTheme.PillNormalShadowLayers;
            byte alpha = (byte)Math.Round(Math.Pow(1.0 - ratio, 2.0) * CalendarPopupTheme.PillNormalShadowBaseAlpha);
            _pillShadowNormalBrushes.Add(new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)));

            var shadow = new Rectangle();
            _pillShadowRects.Add(shadow);
            PillShadowLayer.Children.Add(shadow);
        }

        for (int i = 0; i < CalendarPopupTheme.PillPressedShadowLayers; i++)
        {
            int layerNum = CalendarPopupTheme.PillPressedShadowLayers - i;
            double ratio = layerNum / (double)CalendarPopupTheme.PillPressedShadowLayers;
            byte alpha = (byte)Math.Round(Math.Pow(1.0 - ratio, 2.0) * CalendarPopupTheme.PillPressedShadowBaseAlpha);
            _pillShadowPressedBrushes.Add(new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)));
        }
    }

    private void UpdatePillShadows()
    {
        if (_lastPillShadowPressed == _isPillPressed)
        {
            return;
        }
        _lastPillShadowPressed = _isPillPressed;

        int layerCount = _isPillPressed
            ? CalendarPopupTheme.PillPressedShadowLayers
            : CalendarPopupTheme.PillNormalShadowLayers;
        double maxSpread = _isPillPressed
            ? CalendarPopupTheme.PillPressedShadowMaxSpread
            : CalendarPopupTheme.PillNormalShadowMaxSpread;
        double offsetY = _isPillPressed
            ? CalendarPopupTheme.PillPressedShadowOffsetY
            : CalendarPopupTheme.PillNormalShadowOffsetY;
        List<SolidColorBrush> brushes = _isPillPressed ? _pillShadowPressedBrushes : _pillShadowNormalBrushes;

        Rect pillRect = CalendarPopupTheme.PillRect;
        double pillTop = _isPillPressed ? pillRect.Y + CalendarPopupTheme.PillPressedOffsetY : pillRect.Y;

        for (int idx = 0; idx < _pillShadowRects.Count; idx++)
        {
            Rectangle rect = _pillShadowRects[idx];
            if (idx >= layerCount)
            {
                rect.Visibility = Visibility.Collapsed;
                continue;
            }

            int layerNum = layerCount - idx;
            double ratio = layerNum / (double)layerCount;
            double spread = maxSpread * ratio;

            double left = pillRect.X - 0.75 * spread;
            double top = pillTop - 0.35 * spread + offsetY;
            double right = pillRect.X + pillRect.Width + 0.75 * spread;
            double bottom = pillTop + pillRect.Height + spread + offsetY;
            double radius = CalendarPopupTheme.PillRadius + 0.45 * spread;

            rect.Visibility = Visibility.Visible;
            rect.Width = right - left;
            rect.Height = bottom - top;
            rect.RadiusX = radius;
            rect.RadiusY = radius;
            rect.Fill = brushes[idx];
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
        }
    }

    private void UpdateCloseButtonVisuals()
    {
        if (_isClosePressed)
        {
            CloseButtonCircle.Visibility = Visibility.Visible;
            CloseButtonCircle.Fill = _closePressedFillBrush;
            CloseButtonCircle.StrokeThickness = 0;
            CloseButtonCircle.Stroke = null;
        }
        else if (_isCloseHovered)
        {
            CloseButtonCircle.Visibility = Visibility.Visible;
            CloseButtonCircle.Fill = _closeHoverFillBrush;
            CloseButtonCircle.StrokeThickness = 1.0;
            CloseButtonCircle.Stroke = _closeHoverBorderBrush;
        }
        else
        {
            CloseButtonCircle.Visibility = Visibility.Collapsed;
        }

        SolidColorBrush crossBrush = _isClosePressed
            ? _closeStrokePressedBrush
            : _isCloseHovered
                ? _closeStrokeHoverBrush
                : _closeStrokeNormalBrush;
        CloseCrossLine1.Stroke = crossBrush;
        CloseCrossLine2.Stroke = crossBrush;

        double yShift = _isClosePressed ? 0.5 : 0.0;
        double x0 = CalendarPopupTheme.CloseButtonRect.X + CalendarPopupTheme.CloseCrossInset;
        double y0 = CalendarPopupTheme.CloseButtonRect.Y + CalendarPopupTheme.CloseCrossInset + yShift;
        double x1 = CalendarPopupTheme.CloseButtonRect.X + CalendarPopupTheme.CloseButtonRect.Width - CalendarPopupTheme.CloseCrossInset;
        double y1 = CalendarPopupTheme.CloseButtonRect.Y + CalendarPopupTheme.CloseButtonRect.Height - CalendarPopupTheme.CloseCrossInset + yShift;

        CloseCrossLine1.X1 = x0; CloseCrossLine1.Y1 = y0;
        CloseCrossLine1.X2 = x1; CloseCrossLine1.Y2 = y1;
        CloseCrossLine2.X1 = x1; CloseCrossLine2.Y1 = y0;
        CloseCrossLine2.X2 = x0; CloseCrossLine2.Y2 = y1;
    }

    private void UpdatePillButtonVisuals()
    {
        UpdatePillShadows();

        if (_lastPillVisualPressed != _isPillPressed)
        {
            _lastPillVisualPressed = _isPillPressed;
            double pillTop = _isPillPressed
                ? CalendarPopupTheme.PillRect.Y + CalendarPopupTheme.PillPressedOffsetY
                : CalendarPopupTheme.PillRect.Y;
            Canvas.SetTop(PillButtonHost, pillTop);

            byte rimAlpha = _isPillPressed ? (byte)80 : (byte)145;
            _pillSpecularBrush.GradientStops[0].Color = Color.FromArgb(rimAlpha, 255, 255, 255);
        }

        Color topColor;
        Color midColor;
        Color bottomColor;
        if (_isPillPressed)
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

        _pillFillBrush.GradientStops[0].Color = topColor;
        _pillFillBrush.GradientStops[1].Color = midColor;
        _pillFillBrush.GradientStops[2].Color = bottomColor;
    }

    private void StartPillHoverAnimation(bool hovered)
    {
        double target = hovered ? 1.0 : 0.0;
        if (Math.Abs(_pillAnimTargetProgress - target) < 1e-4 && _pillRenderAttached)
        {
            return;
        }

        if (Math.Abs(_pillHoverProgress - target) < 1e-4)
        {
            if (_pillRenderAttached)
            {
                Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnPillCompositionRendering;
                _pillRenderAttached = false;
            }
            return;
        }

        _pillAnimStartProgress = _pillHoverProgress;
        _pillAnimTargetProgress = target;
        _pillAnimClock.Restart();
        if (!_pillRenderAttached)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnPillCompositionRendering;
            _pillRenderAttached = true;
        }
    }

    private void OnPillCompositionRendering(object? sender, object e)
    {
        double t = Math.Clamp(_pillAnimClock.Elapsed.TotalMilliseconds / CalendarPopupTheme.PillHoverAnimationMs, 0.0, 1.0);
        // Smooth cubic ease-out
        double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        _pillHoverProgress = _pillAnimStartProgress + (_pillAnimTargetProgress - _pillAnimStartProgress) * eased;

        if (!_isPillPressed)
        {
            UpdatePillButtonVisuals();
        }

        if (t >= 1.0)
        {
            _pillHoverProgress = _pillAnimTargetProgress;
            if (_pillRenderAttached)
            {
                Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnPillCompositionRendering;
                _pillRenderAttached = false;
            }
        }
    }

    private void OnClickThroughTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (_isDisposed || _captureTarget != CaptureTarget.None)
        {
            return;
        }

        if (!NativeWindowHelper.TryGetCursorInWindowDip(_hwnd, out Point dip, out NativeWindowHelper.POINT rawCursor))
        {
            return;
        }

        if (rawCursor.X == _lastPollCursor.X && rawCursor.Y == _lastPollCursor.Y)
        {
            return;
        }
        _lastPollCursor = rawCursor;

        bool insideWindowRect =
            dip.X >= 0 && dip.X <= CalendarPopupTheme.WindowWidth &&
            dip.Y >= 0 && dip.Y <= CalendarPopupTheme.WindowHeight;

        if (!insideWindowRect)
        {
            NativeWindowHelper.SetClickThrough(_hwnd, true);
            return;
        }

        bool insideChrome = CalendarPopupTheme.IsInsidePopupChrome(dip, _isPillPressed);
        NativeWindowHelper.SetClickThrough(_hwnd, !insideChrome);
    }

    private void OnPrevMonthPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        NativeWindowHelper.SetClickThrough(_hwnd, false);
        _isPrevHovered = true;
        UpdateNavButtonsVisuals();
    }

    private void OnPrevMonthPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPrevHovered = false;
        _isPrevPressed = false;
        UpdateNavButtonsVisuals();
    }

    private void OnPrevMonthPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(PrevMonthButton).Properties.IsLeftButtonPressed)
        {
            _isPrevHovered = true;
            _isPrevPressed = true;
            UpdateNavButtonsVisuals();
        }
    }

    private void OnPrevMonthPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _isPrevPressed = false;
        UpdateNavButtonsVisuals();
    }

    private void OnPrevMonthPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isPrevPressed = false;
        _isPrevHovered = false;
        UpdateNavButtonsVisuals();
    }

    private void OnPrevMonthButtonClick(object sender, RoutedEventArgs e)
    {
        _calendarView.NavigateMonth(-1);
    }

    private void OnNextMonthPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        NativeWindowHelper.SetClickThrough(_hwnd, false);
        _isNextHovered = true;
        UpdateNavButtonsVisuals();
    }

    private void OnNextMonthPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isNextHovered = false;
        _isNextPressed = false;
        UpdateNavButtonsVisuals();
    }

    private void OnNextMonthPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(NextMonthButton).Properties.IsLeftButtonPressed)
        {
            _isNextHovered = true;
            _isNextPressed = true;
            UpdateNavButtonsVisuals();
        }
    }

    private void OnNextMonthPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _isNextPressed = false;
        UpdateNavButtonsVisuals();
    }

    private void OnNextMonthPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isNextPressed = false;
        _isNextHovered = false;
        UpdateNavButtonsVisuals();
    }

    private void OnNextMonthButtonClick(object sender, RoutedEventArgs e)
    {
        _calendarView.NavigateMonth(1);
    }

    private void OnCloseButtonPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        NativeWindowHelper.SetClickThrough(_hwnd, false);
        _isCloseHovered = true;
        UpdateCloseButtonVisuals();
    }

    private void OnCloseButtonPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isCloseHovered = false;
        _isClosePressed = false;
        UpdateCloseButtonVisuals();
    }

    private void OnCloseButtonPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(CloseButton).Properties.IsLeftButtonPressed)
        {
            _isCloseHovered = true;
            _isClosePressed = true;
            UpdateCloseButtonVisuals();
        }
    }

    private void OnCloseButtonPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _isClosePressed = false;
        UpdateCloseButtonVisuals();
    }

    private void OnCloseButtonPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isClosePressed = false;
        _isCloseHovered = false;
        UpdateCloseButtonVisuals();
    }

    private void OnCloseButtonClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnPillButtonPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        NativeWindowHelper.SetClickThrough(_hwnd, false);
        Point pos = e.GetCurrentPoint(RootGrid).Position;
        bool pillHover = CalendarPopupTheme.HitTestPillButton(pos, _isPillPressed);
        if (pillHover != _isPillHovered)
        {
            _isPillHovered = pillHover;
            StartPillHoverAnimation(pillHover);
        }
    }

    private void OnPillButtonPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPillHovered = false;
        _isPillPressed = false;
        StartPillHoverAnimation(false);
        UpdatePillButtonVisuals();
    }

    private void OnPillButtonPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        Point pos = e.GetCurrentPoint(RootGrid).Position;
        if (e.GetCurrentPoint(PillButton).Properties.IsLeftButtonPressed &&
            CalendarPopupTheme.HitTestPillButton(pos, _isPillPressed))
        {
            _isPillHovered = true;
            _isPillPressed = true;
            UpdatePillButtonVisuals();
        }
    }

    private void OnPillButtonPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_isPillPressed)
        {
            Point pos = e.GetCurrentPoint(RootGrid).Position;
            _isPillPressed = false;
            _isPillHovered = CalendarPopupTheme.HitTestPillButton(pos, isPressed: false);
            _pillHoverProgress = _isPillHovered ? 1.0 : 0.0;
            UpdatePillButtonVisuals();
        }
    }

    private void OnPillButtonPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isPillPressed = false;
        _isPillHovered = false;
        StartPillHoverAnimation(false);
        UpdatePillButtonVisuals();
    }

    private void OnPillButtonClick(object sender, RoutedEventArgs e)
    {
        ActionButtonClicked?.Invoke(this, EventArgs.Empty);
    }

    private void OnRootPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                Close();
                break;

            case VirtualKey.Left:
                e.Handled = true;
                _calendarView.NavigateMonth(-1);
                break;

            case VirtualKey.Right:
                e.Handled = true;
                _calendarView.NavigateMonth(1);
                break;

            case VirtualKey.Up:
                e.Handled = true;
                _calendarView.NavigateYear(1);
                break;

            case VirtualKey.Down:
                e.Handled = true;
                _calendarView.NavigateYear(-1);
                break;

            case VirtualKey.Space:
            case VirtualKey.Home:
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown)
                {
                    ActionButtonClicked?.Invoke(this, EventArgs.Empty);
                }
                break;
        }
    }

    private void OnRootPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_captureTarget == CaptureTarget.HeaderDrag)
        {
            if (NativeWindowHelper.GetCursorPos(out var currentCursor))
            {
                int newX = _dragStartWindowPos.X + (currentCursor.X - _dragStartCursor.X);
                int newY = _dragStartWindowPos.Y + (currentCursor.Y - _dragStartCursor.Y);
                NativeWindowHelper.MoveWindow(_hwnd, newX, newY);
            }
            e.Handled = true;
            return;
        }

        Point pos = e.GetCurrentPoint(RootGrid).Position;

        if (_captureTarget == CaptureTarget.CloseButton)
        {
            bool nowInside = CalendarPopupTheme.HitTestCloseButton(pos);
            if (_isClosePressed != nowInside || _isCloseHovered != nowInside)
            {
                _isClosePressed = nowInside;
                _isCloseHovered = nowInside;
                UpdateCloseButtonVisuals();
            }
            e.Handled = true;
            return;
        }

        if (_captureTarget == CaptureTarget.PrevMonthButton)
        {
            bool nowInside = CalendarPopupTheme.HitTestPrevMonthButton(pos);
            if (_isPrevPressed != nowInside || _isPrevHovered != nowInside)
            {
                _isPrevPressed = nowInside;
                _isPrevHovered = nowInside;
                UpdateNavButtonsVisuals();
            }
            e.Handled = true;
            return;
        }

        if (_captureTarget == CaptureTarget.NextMonthButton)
        {
            bool nowInside = CalendarPopupTheme.HitTestNextMonthButton(pos);
            if (_isNextPressed != nowInside || _isNextHovered != nowInside)
            {
                _isNextPressed = nowInside;
                _isNextHovered = nowInside;
                UpdateNavButtonsVisuals();
            }
            e.Handled = true;
            return;
        }

        if (_captureTarget == CaptureTarget.PillButton)
        {
            bool nowInside = CalendarPopupTheme.HitTestPillButton(pos, _isPillPressed);
            if (_isPillPressed != nowInside)
            {
                _isPillPressed = nowInside;
                _isPillHovered = nowInside;
                UpdatePillButtonVisuals();
            }
            e.Handled = true;
            return;
        }

        // Hover tracking strictly inside geometric shapes
        bool closeHover = CalendarPopupTheme.HitTestCloseButton(pos);
        if (closeHover != _isCloseHovered)
        {
            _isCloseHovered = closeHover;
            UpdateCloseButtonVisuals();
        }

        bool prevHover = CalendarPopupTheme.HitTestPrevMonthButton(pos);
        bool nextHover = CalendarPopupTheme.HitTestNextMonthButton(pos);
        if (prevHover != _isPrevHovered || nextHover != _isNextHovered)
        {
            _isPrevHovered = prevHover;
            _isNextHovered = nextHover;
            UpdateNavButtonsVisuals();
        }

        bool pillHover = CalendarPopupTheme.HitTestPillButton(pos, _isPillPressed);
        if (pillHover != _isPillHovered)
        {
            _isPillHovered = pillHover;
            StartPillHoverAnimation(pillHover);
        }

        bool insideChrome = CalendarPopupTheme.IsInsidePopupChrome(pos, _isPillPressed);
        NativeWindowHelper.SetClickThrough(_hwnd, !insideChrome);
    }

    private void OnRootPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_captureTarget != CaptureTarget.None)
        {
            return;
        }

        if (_isCloseHovered || _isClosePressed)
        {
            _isCloseHovered = false;
            _isClosePressed = false;
            UpdateCloseButtonVisuals();
        }

        if (_isPrevHovered || _isPrevPressed || _isNextHovered || _isNextPressed)
        {
            _isPrevHovered = false;
            _isPrevPressed = false;
            _isNextHovered = false;
            _isNextPressed = false;
            UpdateNavButtonsVisuals();
        }

        if (_isPillHovered || _isPillPressed)
        {
            _isPillHovered = false;
            _isPillPressed = false;
            StartPillHoverAnimation(false);
            UpdatePillButtonVisuals();
        }
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(RootGrid);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        Point pos = point.Position;

        if (CalendarPopupTheme.HitTestCloseButton(pos))
        {
            _captureTarget = CaptureTarget.CloseButton;
            _isCloseHovered = true;
            _isClosePressed = true;
            RootGrid.CapturePointer(e.Pointer);
            UpdateCloseButtonVisuals();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestPrevMonthButton(pos))
        {
            _captureTarget = CaptureTarget.PrevMonthButton;
            _isPrevHovered = true;
            _isPrevPressed = true;
            RootGrid.CapturePointer(e.Pointer);
            UpdateNavButtonsVisuals();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestNextMonthButton(pos))
        {
            _captureTarget = CaptureTarget.NextMonthButton;
            _isNextHovered = true;
            _isNextPressed = true;
            RootGrid.CapturePointer(e.Pointer);
            UpdateNavButtonsVisuals();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestPillButton(pos, _isPillPressed))
        {
            _captureTarget = CaptureTarget.PillButton;
            _isPillHovered = true;
            _isPillPressed = true;
            RootGrid.CapturePointer(e.Pointer);
            UpdatePillButtonVisuals();
            e.Handled = true;
            return;
        }

        if (CalendarPopupTheme.HitTestHeaderDragArea(pos))
        {
            if (NativeWindowHelper.GetCursorPos(out _dragStartCursor) &&
                NativeWindowHelper.GetWindowRect(_hwnd, out var rect))
            {
                _dragStartWindowPos = new NativeWindowHelper.POINT { X = rect.Left, Y = rect.Top };
                _captureTarget = CaptureTarget.HeaderDrag;
                RootGrid.CapturePointer(e.Pointer);
                NativeWindowHelper.SetCapture(_hwnd);
                e.Handled = true;
            }
        }
    }

    private void OnRootPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_captureTarget == CaptureTarget.None)
        {
            return;
        }

        Point pos = e.GetCurrentPoint(RootGrid).Position;
        CaptureTarget completed = _captureTarget;
        _captureTarget = CaptureTarget.None;
        RootGrid.ReleasePointerCapture(e.Pointer);

        if (completed == CaptureTarget.HeaderDrag)
        {
            NativeWindowHelper.ReleaseCapture();
            e.Handled = true;
            return;
        }

        if (completed == CaptureTarget.CloseButton)
        {
            bool clicked = _isClosePressed && CalendarPopupTheme.HitTestCloseButton(pos);
            _isClosePressed = false;
            _isCloseHovered = CalendarPopupTheme.HitTestCloseButton(pos);
            UpdateCloseButtonVisuals();
            e.Handled = true;

            if (clicked)
            {
                Close();
            }
            return;
        }

        if (completed == CaptureTarget.PrevMonthButton)
        {
            bool clicked = _isPrevPressed && CalendarPopupTheme.HitTestPrevMonthButton(pos);
            _isPrevPressed = false;
            _isPrevHovered = CalendarPopupTheme.HitTestPrevMonthButton(pos);
            UpdateNavButtonsVisuals();
            e.Handled = true;

            if (clicked)
            {
                _calendarView.NavigateMonth(-1);
            }
            return;
        }

        if (completed == CaptureTarget.NextMonthButton)
        {
            bool clicked = _isNextPressed && CalendarPopupTheme.HitTestNextMonthButton(pos);
            _isNextPressed = false;
            _isNextHovered = CalendarPopupTheme.HitTestNextMonthButton(pos);
            UpdateNavButtonsVisuals();
            e.Handled = true;

            if (clicked)
            {
                _calendarView.NavigateMonth(1);
            }
            return;
        }

        if (completed == CaptureTarget.PillButton)
        {
            bool clicked = _isPillPressed && CalendarPopupTheme.HitTestPillButton(pos, isPressed: true);
            _isPillPressed = false;
            _isPillHovered = CalendarPopupTheme.HitTestPillButton(pos, isPressed: false);
            _pillHoverProgress = _isPillHovered ? 1.0 : 0.0;
            UpdatePillButtonVisuals();
            e.Handled = true;

            if (clicked)
            {
                ActionButtonClicked?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void OnRootPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_captureTarget == CaptureTarget.HeaderDrag)
        {
            NativeWindowHelper.ReleaseCapture();
        }

        _captureTarget = CaptureTarget.None;
        _isClosePressed = false;
        _isPrevPressed = false;
        _isNextPressed = false;
        _isPillPressed = false;
        UpdateCloseButtonVisuals();
        UpdateNavButtonsVisuals();
        UpdatePillButtonVisuals();
    }

    private static LinearGradientBrush CreateVerticalBrush(params (double Offset, Color Color)[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        foreach (var (offset, color) in stops)
        {
            brush.GradientStops.Add(new GradientStop { Offset = offset, Color = color });
        }
        return brush;
    }

    private static LinearGradientBrush CreateHorizontalBrush(params (double Offset, Color Color)[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0)
        };
        foreach (var (offset, color) in stops)
        {
            brush.GradientStops.Add(new GradientStop { Offset = offset, Color = color });
        }
        return brush;
    }
}
