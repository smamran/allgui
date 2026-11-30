using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DotWpfGui;

/// <summary>
/// Frameless, per-pixel transparent desktop popup window built with high-level WPF APIs
/// (<c>AllowsTransparency="True"</c>, <see cref="Window.DragMove"/>, and <see cref="CalendarCardSurface"/>).
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        CardSurface.PaintContentCallback = PaintContent;
        CardSurface.HitTestContentCallback = HitTestContent;
        CardSurface.CloseRequested += (_, _) => Close();
        CardSurface.DragRequested += (_, _) => DragMove();
        CardSurface.ActionButtonClicked += (_, _) => OnActionButtonClick();

        LoadWindowIcon();
    }

    /// <summary>
    /// Gets or sets the text rendered inside the bottom yellow pill button.
    /// </summary>
    public string ActionButtonText
    {
        get => CardSurface.ActionButtonText;
        set => CardSurface.ActionButtonText = value;
    }

    /// <summary>
    /// Raised when the bottom yellow pill button is clicked.
    /// </summary>
    public event EventHandler? ActionButtonClicked;

    /// <summary>
    /// Extensibility hook for subclasses to paint custom calendar grids, dates, or widgets
    /// inside the clean content area (<c>x=56, y=140, w=380, h=385</c>).
    /// </summary>
    protected virtual void PaintContent(DrawingContext dc, Rect contentRect)
    {
        // Intentionally left clean and empty by default.
    }

    /// <summary>
    /// Extensibility hook for subclasses to hit-test interactive elements inside
    /// <see cref="CalendarPopupTheme.ContentRect"/>.
    /// </summary>
    protected virtual bool HitTestContent(Point pt) => false;

    /// <summary>
    /// Invoked when the bottom yellow pill button is activated.
    /// Jumps back to the current local month/year, focuses today's cell, and triggers the golden glitter burst.
    /// </summary>
    protected virtual void OnActionButtonClick()
    {
        CardSurface.JumpToToday(triggerGlitter: true);
        ActionButtonClicked?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Mouse.Synchronize();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        CardSurface.StopAnimations();
        base.OnClosed(e);
    }

    private void LoadWindowIcon()
    {
        try
        {
            var iconUri = new Uri("pack://application:,,,/Assets/dotwpfgui.ico", UriKind.Absolute);
            Icon = BitmapFrame.Create(iconUri);
        }
        catch
        {
            // Keep running if icon resource cannot be loaded as a WPF BitmapFrame.
        }
    }
}
