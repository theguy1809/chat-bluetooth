using System;
using System.Windows.Forms;

namespace BluetoothChat
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Resolve the UI language before anything can raise a dialog.
            Loc.SetLanguage(Loc.ResolveLanguage(UserPreferences.Load().Language));

            AppSettings.EnsureFolders();

            Application.ThreadException += (s, e) =>
                MessageBox.Show(e.Exception.ToString(), Loc.UnexpectedErrorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                MessageBox.Show(ex != null ? ex.ToString() : Loc.UnknownFatalError, Loc.FatalErrorTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            Application.Run(new Forms.MainForm());
        }
    }
}
