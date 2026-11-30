using System.Windows.Forms;

namespace DotWinFormGui;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length >= 2 && string.Equals(args[0], "--generate-icon", StringComparison.OrdinalIgnoreCase))
        {
            IconGenerator.GenerateIconFile(args[1]);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        using var form = new CalendarPopupForm();
        Application.Run(form);
    }
}
