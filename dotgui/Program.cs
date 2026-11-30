using System;
using System.Windows.Forms;

namespace DotGui
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (var form = new CalendarPopupForm())
            {
                Application.Run(form);
            }
        }
    }
}
