using System;
using System.Windows;

namespace KtsRunner
{
    public static class KtsRunnerApp
    {
        [STAThread]
        public static void Main(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--verify")
                {
                    Environment.Exit(KtsVerify.Run(args));
                    return;
                }
            }
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow window = new MainWindow(args);
            app.MainWindow = window;
            app.Run(window);
        }
    }
}
