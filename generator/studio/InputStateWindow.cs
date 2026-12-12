using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GnrcStudio
{
    // Окно отчёта «Состояние входов».
    public class InputStateWindow : Window
    {
        public InputStateWindow(string report)
        {
            Title = "Состояние входов";
            WindowSizing.Size(this, 760, 600, 560, 360);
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
            text.Text = report;
            text.IsReadOnly = true;
            text.AcceptsReturn = true;
            text.AcceptsTab = true;
            text.TextWrapping = TextWrapping.NoWrap;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.FontFamily = new FontFamily("Consolas");
            text.FontSize = 12;
            text.Padding = new Thickness(8);
            panel.Children.Add(text);

            Content = panel;
            Loaded += delegate { text.Focus(); text.CaretIndex = 0; };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.F1)
                {
                    HelpWindow help = new HelpWindow(HelpContext.InputStates);
                    help.Owner = this;
                    help.ShowDialog();
                    e.Handled = true;
                }
            };
        }
    }
}
