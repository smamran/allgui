using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;

namespace appcs11winui;

/// <summary>
/// Application entry point for the unpackaged WinUI 3 desktop popup.
/// </summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "appcs11winui.ico");
        IconGenerator.EnsureIconExists(iconPath);

        _window = new MainWindow();
        _window.Activate();
    }
}

/// <summary>
/// Explicit single-threaded COM entry point for unpackaged WinUI 3 apps.
/// </summary>
public static class Program
{
    [DllImport("Microsoft.ui.xaml.dll", EntryPoint = "XamlCheckProcessRequirements")]
    private static extern void XamlCheckProcessRequirements();

    [STAThread]
    public static void Main(string[] args)
    {
        XamlCheckProcessRequirements();
        WinRT.ComWrappersSupport.InitializeComWrappers();

        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
