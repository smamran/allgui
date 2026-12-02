using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System.Diagnostics;
using System.Globalization;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace dotwinuigui;

/// <summary>
/// Interactive monthly calendar grid (SUN - SAT) with hover/selection feedback,
/// today highlight, and a ~60 fps golden glitter burst animation centered on today's cell.
/// </summary>
public sealed partial class CalendarView : Grid
{
    private sealed class DayCell
    {
        public required HandCursorButton Button { get; init; }
        public required Border PillBorder { get; init; }
        public required TextBlock DayText { get; init; }
        public int Row { get; init; }
        public int Column { get; init; }
        public int? DayNumber { get; set; }
        public bool IsHovered { get; set; }
        public bool IsPressed { get; set; }
        public byte VisualStateKey { get; set; } = 255;
    }

    private sealed class SparkleParticle
    {
        public required UIElement Element { get; init; }
        public required CompositeTransform Transform { get; init; }
        public double Diameter { get; init; }
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double AngleRad { get; set; }
        public double TravelDistance { get; set; }
        public double RiseOffset { get; set; }
        public double BaseScale { get; set; }
        public double InitialRotation { get; set; }
        public double RotationSpeed { get; set; }
        public double TwinkleFreq { get; set; }
        public double TwinklePhase { get; set; }
        public double DelaySeconds { get; set; }
        public double MaxOpacity { get; set; }
    }

    private static readonly string[] WeekdayNames = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];
    private static readonly FontFamily SegoeUiFont = new("Segoe UI");
    private static readonly Thickness Thick1_2 = new(1.2);
    private static readonly Thickness Thick1_5 = new(1.5);
    private static readonly Thickness Thick1_6 = new(1.6);
    private static readonly Thickness Thick2_0 = new(2.0);
    private static ControlTemplate? _cachedPlainButtonTemplate;

    private static readonly SolidColorBrush SundayTextBrush = new(CalendarPopupTheme.SundayCoralColor);
    private static readonly SolidColorBrush WeekdayHeaderBrush = new(CalendarPopupTheme.WeekdayMutedColor);
    private static readonly SolidColorBrush RegularDayTextBrush = new(CalendarPopupTheme.DayRegularTextColor);
    private static readonly SolidColorBrush TodayTextBrush = new(CalendarPopupTheme.TodayGoldHighlight);
    private static readonly SolidColorBrush TodayFocusedTextBrush = new(CalendarPopupTheme.TodaySparkleCream);

    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);
    private static readonly SolidColorBrush HoverFillBrush = new(CalendarPopupTheme.DayHoverFill);
    private static readonly SolidColorBrush HoverBorderBrush = new(CalendarPopupTheme.DayHoverBorder);
    private static readonly SolidColorBrush SelectedFillBrush = new(CalendarPopupTheme.DaySelectedFill);
    private static readonly SolidColorBrush SelectedBorderBrush = new(CalendarPopupTheme.DaySelectedBorder);
    private static readonly SolidColorBrush TodayFillBrush = new(CalendarPopupTheme.TodayCellFill);
    private static readonly SolidColorBrush TodayBorderBrush = new(CalendarPopupTheme.TodayCellBorder);
    private static readonly SolidColorBrush TodayFocusedFillBrush = new(CalendarPopupTheme.TodayFocusedFill);
    private static readonly SolidColorBrush TodayFocusedBorderBrush = new(CalendarPopupTheme.TodayFocusedBorder);

    private static readonly SolidColorBrush[] GlitterBrushes =
    [
        new(CalendarPopupTheme.TodaySparkleCream),
        new(CalendarPopupTheme.TodayGoldHighlight),
        new(CalendarPopupTheme.TodayAccentColor)
    ];

    private readonly DayCell[] _cells = new DayCell[CalendarPopupTheme.CalendarColumns * CalendarPopupTheme.CalendarRows];
    private readonly Canvas _backGlowCanvas;
    private readonly Canvas _glitterCanvas;
    private readonly Stopwatch _glitterClock = new();
    private readonly List<SparkleParticle> _sparkles = new(34);
    private readonly Random _rng = new();

    private bool _glitterPoolCreated;
    private bool _glitterRenderAttached;
    private Ellipse? _pulseGlow;
    private CompositeTransform? _pulseGlowTransform;
    private Ellipse? _burstRing;
    private CompositeTransform? _burstRingTransform;
    private Border? _shimmerClipHost;
    private Rectangle? _shimmerBar;
    private CompositeTransform? _shimmerTransform;

    private DateOnly _today;
    private DateOnly? _selectedDate;
    private int _todayCellIndex = -1;
    private int _selectedCellIndex = -1;

    public int DisplayYear { get; private set; }
    public int DisplayMonth { get; private set; }

    public string DisplayMonthTitle =>
        CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(DisplayMonth).ToUpperInvariant();

    public string DisplayYearTitle => DisplayYear.ToString("D4", CultureInfo.InvariantCulture);

    public event EventHandler? MonthYearChanged;

    public CalendarView()
    {
        Width = CalendarPopupTheme.BodyContentRect.Width;
        Height = CalendarPopupTheme.BodyContentRect.Height;

        _today = DateOnly.FromDateTime(DateTime.Now);
        DisplayYear = _today.Year;
        DisplayMonth = _today.Month;
        _selectedDate = _today;

        _backGlowCanvas = new Canvas
        {
            Width = Width,
            Height = Height,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, Width, Height) }
        };

        var calendarGrid = BuildCalendarGrid();

        _glitterCanvas = new Canvas
        {
            Width = Width,
            Height = Height,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, Width, Height) }
        };

        Children.Add(_backGlowCanvas);
        Children.Add(calendarGrid);
        Children.Add(_glitterCanvas);

        RefreshCalendarGrid();
    }

    public void NavigateMonth(int deltaMonths)
    {
        int totalMonths = (DisplayYear * 12 + (DisplayMonth - 1)) + deltaMonths;
        int minMonths = 1 * 12;
        int maxMonths = 9999 * 12 + 11;
        totalMonths = Math.Clamp(totalMonths, minMonths, maxMonths);

        int nextYear = totalMonths / 12;
        int nextMonth = (totalMonths % 12) + 1;
        NavigateToMonthYear(nextYear, nextMonth);
    }

    public void NavigateYear(int deltaYears)
    {
        int nextYear = Math.Clamp(DisplayYear + deltaYears, 1, 9999);
        NavigateToMonthYear(nextYear, DisplayMonth);
    }

    private void NavigateToMonthYear(int nextYear, int nextMonth)
    {
        if (nextYear < 1 || nextYear > 9999 || nextMonth < 1 || nextMonth > 12)
        {
            return;
        }

        if (nextYear == DisplayYear && nextMonth == DisplayMonth)
        {
            return;
        }

        if (_selectedDate.HasValue
            && _selectedDate.Value.Year == DisplayYear
            && _selectedDate.Value.Month == DisplayMonth)
        {
            int clampedDay = Math.Min(_selectedDate.Value.Day, DateTime.DaysInMonth(nextYear, nextMonth));
            _selectedDate = new DateOnly(nextYear, nextMonth, clampedDay);
        }

        StopAndClearGlitter();
        DisplayYear = nextYear;
        DisplayMonth = nextMonth;
        RefreshCalendarGrid();
        MonthYearChanged?.Invoke(this, EventArgs.Empty);
    }

    public void JumpToTodayAndGlitter()
    {
        _today = DateOnly.FromDateTime(DateTime.Now);
        bool monthChanged = DisplayYear != _today.Year || DisplayMonth != _today.Month;

        DisplayYear = _today.Year;
        DisplayMonth = _today.Month;
        _selectedDate = _today;

        RefreshCalendarGrid();
        if (monthChanged)
        {
            MonthYearChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_todayCellIndex >= 0 && _todayCellIndex < _cells.Length)
        {
            var (cx, cy) = GetCellCenter(_cells[_todayCellIndex]);
            StartGlitterBurst(cx, cy);
        }
    }

    public void DisposeTimers()
    {
        StopAndClearGlitter();
    }

    private Grid BuildCalendarGrid()
    {
        var grid = new Grid
        {
            Width = Width,
            Height = Height,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };

        for (int c = 0; c < CalendarPopupTheme.CalendarColumns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(CalendarPopupTheme.WeekdayHeaderHeight, GridUnitType.Pixel) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(CalendarPopupTheme.WeekdayDividerGap, GridUnitType.Pixel) });
        for (int r = 0; r < CalendarPopupTheme.CalendarRows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(CalendarPopupTheme.DayCellHeight, GridUnitType.Pixel) });
        }

        // Weekday headers: SUN .. SAT
        for (int c = 0; c < CalendarPopupTheme.CalendarColumns; c++)
        {
            var headerText = new TextBlock
            {
                Text = WeekdayNames[c],
                FontFamily = SegoeUiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                CharacterSpacing = 60,
                Foreground = c == 0 ? SundayTextBrush : WeekdayHeaderBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            SetColumn(headerText, c);
            SetRow(headerText, 0);
            grid.Children.Add(headerText);
        }

        // Subtle divider hairline under weekday headers
        var divider = new Border
        {
            Height = 1.0,
            Margin = new Thickness(6, 0, 6, 0),
            Background = new SolidColorBrush(CalendarPopupTheme.GridDividerColor),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        SetColumnSpan(divider, CalendarPopupTheme.CalendarColumns);
        SetRow(divider, 1);
        grid.Children.Add(divider);

        // 6x7 day cells
        double cellWidth = Width / CalendarPopupTheme.CalendarColumns;
        ControlTemplate plainTemplate = GetPlainButtonTemplate();
        for (int r = 0; r < CalendarPopupTheme.CalendarRows; r++)
        {
            for (int c = 0; c < CalendarPopupTheme.CalendarColumns; c++)
            {
                int index = r * CalendarPopupTheme.CalendarColumns + c;

                var pillBorder = new Border
                {
                    Width = CalendarPopupTheme.DayCellPillWidth,
                    Height = CalendarPopupTheme.DayCellPillHeight,
                    CornerRadius = new CornerRadius(CalendarPopupTheme.DayCellPillRadius),
                    BorderThickness = Thick1_5,
                    Background = TransparentBrush,
                    BorderBrush = TransparentBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var dayText = new TextBlock
                {
                    FontFamily = SegoeUiFont,
                    FontSize = 15.0,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };

                var buttonContent = new Grid
                {
                    Width = cellWidth,
                    Height = CalendarPopupTheme.DayCellHeight
                };
                buttonContent.Children.Add(pillBorder);
                buttonContent.Children.Add(dayText);

                var button = new HandCursorButton
                {
                    Width = cellWidth,
                    Height = CalendarPopupTheme.DayCellHeight,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    Background = TransparentBrush,
                    IsTabStop = false,
                    AllowFocusOnInteraction = false,
                    Content = buttonContent,
                    Template = plainTemplate
                };

                var cell = new DayCell
                {
                    Button = button,
                    PillBorder = pillBorder,
                    DayText = dayText,
                    Row = r,
                    Column = c
                };

                button.PointerEntered += (_, _) =>
                {
                    if (cell.DayNumber.HasValue)
                    {
                        cell.IsHovered = true;
                        UpdateCellVisual(cell);
                    }
                };
                button.PointerExited += (_, _) =>
                {
                    cell.IsHovered = false;
                    cell.IsPressed = false;
                    UpdateCellVisual(cell);
                };
                button.PointerPressed += (_, e) =>
                {
                    if (cell.DayNumber.HasValue && e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
                    {
                        cell.IsPressed = true;
                        UpdateCellVisual(cell);
                    }
                };
                button.PointerReleased += (_, _) =>
                {
                    cell.IsPressed = false;
                    UpdateCellVisual(cell);
                };
                button.PointerCaptureLost += (_, _) =>
                {
                    cell.IsPressed = false;
                    cell.IsHovered = false;
                    UpdateCellVisual(cell);
                };
                button.Click += (_, _) => OnDayCellClicked(cell);

                _cells[index] = cell;
                SetColumn(button, c);
                SetRow(button, r + 2);
                grid.Children.Add(button);
            }
        }

        return grid;
    }

    private static ControlTemplate GetPlainButtonTemplate()
    {
        return _cachedPlainButtonTemplate ??= (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
                <ContentPresenter HorizontalAlignment="Stretch" VerticalAlignment="Stretch" />
            </ControlTemplate>
            """);
    }

    private void OnDayCellClicked(DayCell cell)
    {
        if (!cell.DayNumber.HasValue)
        {
            return;
        }

        int nextIndex = cell.Row * CalendarPopupTheme.CalendarColumns + cell.Column;
        int prevSelectedIndex = _selectedCellIndex;
        _selectedDate = new DateOnly(DisplayYear, DisplayMonth, cell.DayNumber.Value);
        _selectedCellIndex = nextIndex;

        if (prevSelectedIndex >= 0 && prevSelectedIndex < _cells.Length && prevSelectedIndex != nextIndex)
        {
            UpdateCellVisual(_cells[prevSelectedIndex]);
        }
        UpdateCellVisual(cell);
    }

    private void RefreshCalendarGrid()
    {
        _today = DateOnly.FromDateTime(DateTime.Now);
        int daysInMonth = DateTime.DaysInMonth(DisplayYear, DisplayMonth);
        int firstCol = (int)new DateTime(DisplayYear, DisplayMonth, 1).DayOfWeek; // Sunday = 0 .. Saturday = 6
        _todayCellIndex = -1;
        _selectedCellIndex = -1;

        for (int i = 0; i < _cells.Length; i++)
        {
            DayCell cell = _cells[i];
            int day = i - firstCol + 1;
            if (day >= 1 && day <= daysInMonth)
            {
                cell.DayNumber = day;
                cell.DayText.Text = day.ToString(CultureInfo.InvariantCulture);
                cell.Button.Visibility = Visibility.Visible;
                cell.Button.IsHitTestVisible = true;
                cell.VisualStateKey = 255;

                if (DisplayYear == _today.Year && DisplayMonth == _today.Month && day == _today.Day)
                {
                    _todayCellIndex = i;
                }
                if (_selectedDate.HasValue
                    && _selectedDate.Value.Year == DisplayYear
                    && _selectedDate.Value.Month == DisplayMonth
                    && _selectedDate.Value.Day == day)
                {
                    _selectedCellIndex = i;
                }
            }
            else
            {
                cell.DayNumber = null;
                cell.IsHovered = false;
                cell.IsPressed = false;
                cell.VisualStateKey = 255;
                cell.DayText.Text = string.Empty;
                cell.Button.Visibility = Visibility.Collapsed;
                cell.Button.IsHitTestVisible = false;
            }
        }

        UpdateAllCellVisuals();
    }

    private void UpdateAllCellVisuals()
    {
        for (int i = 0; i < _cells.Length; i++)
        {
            UpdateCellVisual(_cells[i]);
        }
    }

    private void UpdateCellVisual(DayCell cell)
    {
        if (!cell.DayNumber.HasValue)
        {
            return;
        }

        int day = cell.DayNumber.Value;
        bool isToday = DisplayYear == _today.Year && DisplayMonth == _today.Month && day == _today.Day;
        bool isSelected = _selectedDate.HasValue
            && _selectedDate.Value.Year == DisplayYear
            && _selectedDate.Value.Month == DisplayMonth
            && _selectedDate.Value.Day == day;
        bool isSunday = cell.Column == 0;

        byte nextKey = (byte)(
            (isToday ? 1 : 0) |
            (isSelected ? 2 : 0) |
            ((cell.IsHovered || cell.IsPressed) ? 4 : 0) |
            (isSunday ? 8 : 0));

        if (cell.VisualStateKey == nextKey)
        {
            return;
        }
        cell.VisualStateKey = nextKey;

        if (isToday && isSelected)
        {
            cell.PillBorder.Background = TodayFocusedFillBrush;
            cell.PillBorder.BorderBrush = TodayFocusedBorderBrush;
            cell.PillBorder.BorderThickness = Thick2_0;
            cell.DayText.Foreground = TodayFocusedTextBrush;
            cell.DayText.FontWeight = FontWeights.Bold;
        }
        else if (isToday)
        {
            cell.PillBorder.Background = cell.IsHovered ? TodayFocusedFillBrush : TodayFillBrush;
            cell.PillBorder.BorderBrush = TodayBorderBrush;
            cell.PillBorder.BorderThickness = Thick1_6;
            cell.DayText.Foreground = TodayTextBrush;
            cell.DayText.FontWeight = FontWeights.Bold;
        }
        else if (isSelected)
        {
            cell.PillBorder.Background = SelectedFillBrush;
            cell.PillBorder.BorderBrush = SelectedBorderBrush;
            cell.PillBorder.BorderThickness = Thick1_5;
            cell.DayText.Foreground = isSunday ? SundayTextBrush : RegularDayTextBrush;
            cell.DayText.FontWeight = FontWeights.Bold;
        }
        else if (cell.IsHovered || cell.IsPressed)
        {
            cell.PillBorder.Background = HoverFillBrush;
            cell.PillBorder.BorderBrush = HoverBorderBrush;
            cell.PillBorder.BorderThickness = Thick1_2;
            cell.DayText.Foreground = isSunday ? SundayTextBrush : RegularDayTextBrush;
            cell.DayText.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            cell.PillBorder.Background = TransparentBrush;
            cell.PillBorder.BorderBrush = TransparentBrush;
            cell.PillBorder.BorderThickness = Thick1_5;
            cell.DayText.Foreground = isSunday ? SundayTextBrush : RegularDayTextBrush;
            cell.DayText.FontWeight = FontWeights.SemiBold;
        }
    }

    private (double X, double Y) GetCellCenter(DayCell cell)
    {
        double colWidth = Width / CalendarPopupTheme.CalendarColumns;
        double cx = (cell.Column + 0.5) * colWidth;
        double cy = CalendarPopupTheme.WeekdayHeaderHeight
                    + CalendarPopupTheme.WeekdayDividerGap
                    + (cell.Row + 0.5) * CalendarPopupTheme.DayCellHeight;
        return (cx, cy);
    }

    private void EnsureGlitterPool()
    {
        if (_glitterPoolCreated)
        {
            return;
        }
        _glitterPoolCreated = true;

        // 1. Soft pulsing amber radial glow behind today's cell
        const double glowSize = 116.0;
        var glowBrush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        glowBrush.GradientStops.Add(new GradientStop { Offset = 0.00, Color = Color.FromArgb(195, 0xFF, 0xF8, 0xDC) });
        glowBrush.GradientStops.Add(new GradientStop { Offset = 0.34, Color = Color.FromArgb(130, 0xFF, 0xE2, 0x4D) });
        glowBrush.GradientStops.Add(new GradientStop { Offset = 0.68, Color = Color.FromArgb(52, 0xFF, 0xC1, 0x07) });
        glowBrush.GradientStops.Add(new GradientStop { Offset = 1.00, Color = Color.FromArgb(0, 0xFF, 0xC1, 0x07) });

        _pulseGlowTransform = new CompositeTransform { CenterX = glowSize * 0.5, CenterY = glowSize * 0.5 };
        _pulseGlow = new Ellipse
        {
            Width = glowSize,
            Height = glowSize,
            Fill = glowBrush,
            Opacity = 0.0,
            RenderTransform = _pulseGlowTransform
        };
        _backGlowCanvas.Children.Add(_pulseGlow);

        // 2. Expanding golden ring around today's cell
        double ringW = CalendarPopupTheme.DayCellPillWidth;
        double ringH = CalendarPopupTheme.DayCellPillHeight;
        _burstRingTransform = new CompositeTransform { CenterX = ringW * 0.5, CenterY = ringH * 0.5 };
        _burstRing = new Ellipse
        {
            Width = ringW,
            Height = ringH,
            Stroke = GlitterBrushes[1],
            StrokeThickness = 1.8,
            Opacity = 0.0,
            RenderTransform = _burstRingTransform
        };
        _glitterCanvas.Children.Add(_burstRing);

        // 3. Subtle diagonal golden shimmer sweep across today's pill
        _shimmerTransform = new CompositeTransform { Rotation = 25.0 };
        var sweepBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5)
        };
        sweepBrush.GradientStops.Add(new GradientStop { Offset = 0.00, Color = Color.FromArgb(0, 0xFF, 0xE2, 0x4D) });
        sweepBrush.GradientStops.Add(new GradientStop { Offset = 0.50, Color = Color.FromArgb(165, 0xFF, 0xF8, 0xDC) });
        sweepBrush.GradientStops.Add(new GradientStop { Offset = 1.00, Color = Color.FromArgb(0, 0xFF, 0xC1, 0x07) });

        _shimmerBar = new Rectangle
        {
            Width = 22.0,
            Height = ringH * 2.0,
            Fill = sweepBrush,
            RenderTransform = _shimmerTransform
        };
        Canvas.SetTop(_shimmerBar, -ringH * 0.5);

        var innerSweepCanvas = new Canvas { Width = ringW, Height = ringH };
        innerSweepCanvas.Children.Add(_shimmerBar);

        _shimmerClipHost = new Border
        {
            Width = ringW,
            Height = ringH,
            CornerRadius = new CornerRadius(CalendarPopupTheme.DayCellPillRadius),
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, ringW, ringH) },
            Child = innerSweepCanvas,
            Opacity = 0.0
        };
        _glitterCanvas.Children.Add(_shimmerClipHost);

        // 4. Pooled 4-point star sparkles + fine golden dust motes
        const int starCount = 24;
        const int moteCount = 10;

        for (int i = 0; i < starCount; i++)
        {
            var star = new Path
            {
                Data = CreateFourPointStarGeometry(),
                Fill = GlitterBrushes[i % GlitterBrushes.Length],
                Opacity = 0.0
            };
            var transform = new CompositeTransform();
            star.RenderTransform = transform;
            _glitterCanvas.Children.Add(star);

            _sparkles.Add(new SparkleParticle
            {
                Element = star,
                Transform = transform,
                Diameter = 0.0
            });
        }

        for (int i = 0; i < moteCount; i++)
        {
            double diameter = 2.4 + _rng.NextDouble() * 2.0;
            var mote = new Ellipse
            {
                Width = diameter,
                Height = diameter,
                Fill = GlitterBrushes[(i + 1) % GlitterBrushes.Length],
                Opacity = 0.0
            };
            var transform = new CompositeTransform
            {
                CenterX = diameter * 0.5,
                CenterY = diameter * 0.5
            };
            mote.RenderTransform = transform;
            _glitterCanvas.Children.Add(mote);

            _sparkles.Add(new SparkleParticle
            {
                Element = mote,
                Transform = transform,
                Diameter = diameter
            });
        }
    }

    private void StartGlitterBurst(double centerX, double centerY)
    {
        EnsureGlitterPool();

        const double glowSize = 116.0;
        double ringW = CalendarPopupTheme.DayCellPillWidth;
        double ringH = CalendarPopupTheme.DayCellPillHeight;

        if (_pulseGlow is not null)
        {
            Canvas.SetLeft(_pulseGlow, centerX - glowSize * 0.5);
            Canvas.SetTop(_pulseGlow, centerY - glowSize * 0.5);
            _pulseGlow.Opacity = 0.0;
        }
        if (_burstRing is not null)
        {
            Canvas.SetLeft(_burstRing, centerX - ringW * 0.5);
            Canvas.SetTop(_burstRing, centerY - ringH * 0.5);
            _burstRing.Opacity = 0.0;
        }
        if (_shimmerClipHost is not null)
        {
            Canvas.SetLeft(_shimmerClipHost, centerX - ringW * 0.5);
            Canvas.SetTop(_shimmerClipHost, centerY - ringH * 0.5);
            _shimmerClipHost.Opacity = 0.0;
        }

        const int starCount = 24;
        for (int i = 0; i < _sparkles.Count; i++)
        {
            SparkleParticle p = _sparkles[i];
            p.Element.Opacity = 0.0;
            if (i < starCount)
            {
                double baseAngle = (Math.PI * 2.0 * i / starCount) + (_rng.NextDouble() - 0.5) * 0.28;
                double originOffset = 6.0 + _rng.NextDouble() * 14.0;
                p.OriginX = centerX + Math.Cos(baseAngle) * originOffset;
                p.OriginY = centerY + Math.Sin(baseAngle) * originOffset;
                p.AngleRad = baseAngle;
                p.TravelDistance = 20.0 + _rng.NextDouble() * 44.0;
                p.RiseOffset = -4.0 - _rng.NextDouble() * 14.0;
                p.BaseScale = 0.36 + _rng.NextDouble() * 0.58;
                p.InitialRotation = _rng.NextDouble() * 45.0;
                p.RotationSpeed = (_rng.NextDouble() - 0.5) * 140.0;
                p.TwinkleFreq = 7.5 + _rng.NextDouble() * 7.5;
                p.TwinklePhase = _rng.NextDouble() * Math.PI * 2.0;
                p.DelaySeconds = _rng.NextDouble() * 0.16;
                p.MaxOpacity = 0.82 + _rng.NextDouble() * 0.18;
            }
            else
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                double originOffset = 8.0 + _rng.NextDouble() * 16.0;
                p.OriginX = centerX + Math.Cos(angle) * originOffset - p.Diameter * 0.5;
                p.OriginY = centerY + Math.Sin(angle) * originOffset - p.Diameter * 0.5;
                p.AngleRad = angle;
                p.TravelDistance = 24.0 + _rng.NextDouble() * 48.0;
                p.RiseOffset = -6.0 - _rng.NextDouble() * 16.0;
                p.BaseScale = 1.0;
                p.InitialRotation = 0.0;
                p.RotationSpeed = 0.0;
                p.TwinkleFreq = 9.0 + _rng.NextDouble() * 8.0;
                p.TwinklePhase = _rng.NextDouble() * Math.PI * 2.0;
                p.DelaySeconds = _rng.NextDouble() * 0.14;
                p.MaxOpacity = 0.75 + _rng.NextDouble() * 0.25;
            }
        }

        _backGlowCanvas.Visibility = Visibility.Visible;
        _glitterCanvas.Visibility = Visibility.Visible;
        _glitterClock.Restart();
        if (!_glitterRenderAttached)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnGlitterCompositionRendering;
            _glitterRenderAttached = true;
        }
    }

    private void OnGlitterCompositionRendering(object? sender, object args)
    {
        double elapsed = _glitterClock.Elapsed.TotalSeconds;
        double duration = CalendarPopupTheme.GlitterDurationSeconds;
        double norm = Math.Clamp(elapsed / duration, 0.0, 1.0);

        if (norm >= 1.0)
        {
            StopAndClearGlitter();
            return;
        }

        // 1. Soft pulsing amber glow
        if (_pulseGlow is not null && _pulseGlowTransform is not null)
        {
            double fadeIn = Math.Clamp(elapsed / 0.14, 0.0, 1.0);
            double fadeOut = Math.Pow(1.0 - norm, 1.55);
            double pulse = 0.80 + 0.20 * Math.Sin(elapsed * 12.0);
            _pulseGlow.Opacity = fadeIn * fadeOut * pulse * 0.92;

            double scale = 0.82 + 0.26 * (1.0 - Math.Pow(1.0 - Math.Min(norm * 2.5, 1.0), 3.0))
                         + 0.05 * Math.Sin(elapsed * 9.0);
            _pulseGlowTransform.ScaleX = scale;
            _pulseGlowTransform.ScaleY = scale;
        }

        // 2. Expanding burst ring (0 .. 0.78s)
        if (_burstRing is not null && _burstRingTransform is not null)
        {
            double ringProgress = Math.Clamp(elapsed / 0.78, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - ringProgress, 2.5);
            double scale = 1.0 + 1.15 * eased;
            _burstRingTransform.ScaleX = scale;
            _burstRingTransform.ScaleY = scale;
            _burstRing.Opacity = (1.0 - ringProgress) * 0.75;
        }

        // 3. Golden shimmer sweep across today's pill (0 .. 0.65s)
        if (_shimmerClipHost is not null && _shimmerTransform is not null)
        {
            double sweepProgress = Math.Clamp(elapsed / 0.65, 0.0, 1.0);
            if (sweepProgress < 1.0)
            {
                double eased = 1.0 - Math.Pow(1.0 - sweepProgress, 2.0);
                _shimmerTransform.TranslateX = -26.0 + eased * 94.0;
                _shimmerClipHost.Opacity = Math.Sin(sweepProgress * Math.PI) * 0.9;
            }
            else
            {
                _shimmerClipHost.Opacity = 0.0;
            }
        }

        // 4. Twinkling 4-point star sparkles and dust motes
        foreach (SparkleParticle p in _sparkles)
        {
            double localElapsed = elapsed - p.DelaySeconds;
            if (localElapsed <= 0.0)
            {
                p.Element.Opacity = 0.0;
                continue;
            }

            double localNorm = Math.Clamp(localElapsed / (duration - p.DelaySeconds), 0.0, 1.0);
            double moveEase = 1.0 - Math.Pow(1.0 - localNorm, 2.4);
            double dist = p.TravelDistance * moveEase;

            double x = p.OriginX + Math.Cos(p.AngleRad) * dist;
            double y = p.OriginY + Math.Sin(p.AngleRad) * dist + p.RiseOffset * localNorm;

            double twinkleWave = 0.55 + 0.45 * Math.Sin(localElapsed * p.TwinkleFreq + p.TwinklePhase);
            double fadeIn = Math.Clamp(localElapsed / 0.12, 0.0, 1.0);
            double fadeOut = Math.Pow(1.0 - localNorm, 1.65);

            double scale = p.BaseScale * (0.65 + 0.45 * twinkleWave) * (0.55 + 0.45 * (1.0 - localNorm * 0.5));
            p.Transform.TranslateX = x;
            p.Transform.TranslateY = y;
            p.Transform.ScaleX = scale;
            p.Transform.ScaleY = scale;
            p.Transform.Rotation = p.InitialRotation + p.RotationSpeed * localElapsed;
            p.Element.Opacity = fadeIn * fadeOut * twinkleWave * p.MaxOpacity;
        }
    }

    private void StopAndClearGlitter()
    {
        if (_glitterRenderAttached)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnGlitterCompositionRendering;
            _glitterRenderAttached = false;
        }
        _glitterClock.Reset();
        _backGlowCanvas.Visibility = Visibility.Collapsed;
        _glitterCanvas.Visibility = Visibility.Collapsed;
    }

    private static PathGeometry CreateFourPointStarGeometry()
    {
        var figure = new PathFigure
        {
            StartPoint = new Point(0, -10),
            IsClosed = true,
            IsFilled = true
        };
        figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(1.6, -1.6), Point2 = new Point(10, 0) });
        figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(1.6, 1.6), Point2 = new Point(0, 10) });
        figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(-1.6, 1.6), Point2 = new Point(-10, 0) });
        figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(-1.6, -1.6), Point2 = new Point(0, -10) });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
