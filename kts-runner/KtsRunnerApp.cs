using System;
using System.Windows;

namespace KtsRunner
{
    public static class KtsRunnerApp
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
