using System;
using System.Threading;
using System.Windows.Forms;

namespace Tigrulya2000
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, "Tigrulya2000.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Tigrulya2000 уже запущен.", "Tigrulya2000",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Version os = Environment.OSVersion.Version;
                if (os.Major > 5 || (os.Major == 5 && os.Minor >= 1))
                    Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (MainForm form = new MainForm())
                    Application.Run(form);
            }
        }
    }
}
