using System;
using System.Windows;

namespace GnrcStudio
{
    public static class ConfiguratorApp
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow window = new MainWindow(args);
            app.MainWindow = window;
            app.Run(window);
        }
    }
}
