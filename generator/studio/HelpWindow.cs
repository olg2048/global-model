using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Окно справки: команды интерфейса и состав их функций.
    public class HelpWindow : Window
    {
        public HelpWindow()
        {
            Title = "Команды GNRC Studio";
            WindowSizing.Size(this, 900, 700, 620, 420);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            DockPanel panel = new DockPanel();
            panel.Margin = new Thickness(12);

            Button close = new Button();
            close.Content = "Закрыть";
            close.Width = 100;
            close.Height = 28;
            close.IsCancel = true;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 8, 0, 0);
            DockPanel.SetDock(close, Dock.Bottom);
            panel.Children.Add(close);

            TextBox text = new TextBox();
            text.Text = CommandHelp.BuildText();
            text.IsReadOnly = true;
            text.AcceptsReturn = true;
            text.AcceptsTab = true;
            text.TextWrapping = TextWrapping.Wrap;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            text.FontFamily = new FontFamily("Segoe UI");
            text.FontSize = 12.5;
            text.Padding = new Thickness(10);
            panel.Children.Add(text);

            Content = panel;
            Loaded += delegate { text.Focus(); text.CaretIndex = 0; };
        }
    }
}
