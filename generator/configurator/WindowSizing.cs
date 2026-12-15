using System;
using System.Windows;

namespace GnrcStudio
{
    // Ограничение размеров окон рабочей областью экрана.
    public static class WindowSizing
    {
        const double Margin = 40;

        public static void Width(Window window, double preferred, double min)
        {
            double max = Math.Max(320, SystemParameters.WorkArea.Width - Margin);
            window.Width = Math.Min(preferred, max);
            window.MinWidth = Math.Min(min, window.Width);
            window.MaxWidth = max;
        }

        public static void Size(Window window, double preferredWidth, double preferredHeight,
            double minWidth, double minHeight)
        {
            double maxWidth = Math.Max(360, SystemParameters.WorkArea.Width - Margin);
            double maxHeight = Math.Max(300, SystemParameters.WorkArea.Height - Margin);
            window.Width = Math.Min(preferredWidth, maxWidth);
            window.Height = Math.Min(preferredHeight, maxHeight);
            window.MinWidth = Math.Min(minWidth, window.Width);
            window.MinHeight = Math.Min(minHeight, window.Height);
            window.MaxWidth = maxWidth;
            window.MaxHeight = maxHeight;
        }

        public static void MaxHeight(Window window)
        {
            window.MaxHeight = Math.Max(240, SystemParameters.WorkArea.Height - Margin);
        }

        // Главное окно: не ограничивать MaxWidth/MaxHeight, иначе ломается максимизация.
        public static void MinSize(Window window, double preferredWidth, double preferredHeight,
            double minWidth, double minHeight)
        {
            double areaWidth = SystemParameters.WorkArea.Width;
            double areaHeight = SystemParameters.WorkArea.Height;
            window.Width = Math.Min(preferredWidth, areaWidth);
            window.Height = Math.Min(preferredHeight, areaHeight);
            window.MinWidth = Math.Min(minWidth, Math.Max(640, areaWidth - Margin));
            window.MinHeight = Math.Min(minHeight, Math.Max(480, areaHeight - Margin));
        }
    }
}
