using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Окно справки: общая или по текущему контексту.
    public class HelpWindow : Window
    {
        public HelpWindow() : this(HelpContext.General)
        {
        }

        public HelpWindow(HelpContext context)
        {
            Build(CommandHelp.Title(context), CommandHelp.BuildText(context));
        }

        public HelpWindow(string title, string text)
        {
            Build(title, text);
        }

        void Build(string title, string text)
        {
            Title = title;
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

            TextBox content = new TextBox();
            content.Text = text;
            content.IsReadOnly = true;
            content.AcceptsReturn = true;
            content.AcceptsTab = true;
            content.TextWrapping = TextWrapping.Wrap;
            content.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            content.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            content.FontFamily = new FontFamily("Segoe UI");
            content.FontSize = 12.5;
            content.Padding = new Thickness(10);
            panel.Children.Add(content);

            Content = panel;
            Loaded += delegate { content.Focus(); content.CaretIndex = 0; };
        }
    }
}
