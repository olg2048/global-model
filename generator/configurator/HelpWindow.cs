using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GnrcStudio
{
    // Окно справки: общая или по текущему контексту.
    public class HelpWindow : Window
    {
        TextBox content;
        TextBox searchBox;
        TextBlock searchInfo;
        string lastQuery = "";
        int matchIndex;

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

            StackPanel searchPanel = new StackPanel();
            searchPanel.Orientation = Orientation.Horizontal;
            searchPanel.Margin = new Thickness(0, 0, 0, 6);

            TextBlock searchLabel = new TextBlock();
            searchLabel.Text = "Поиск:";
            searchLabel.VerticalAlignment = VerticalAlignment.Center;
            searchLabel.Margin = new Thickness(0, 0, 6, 0);
            searchLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            searchPanel.Children.Add(searchLabel);

            searchBox = new TextBox();
            searchBox.Width = 260;
            searchBox.Height = 26;
            searchBox.VerticalContentAlignment = VerticalAlignment.Center;
            searchBox.ToolTip = "Поиск по тексту справки (Ctrl+F). Enter — следующее совпадение.";
            searchBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    FindNext();
                    e.Handled = true;
                }
            };
            searchPanel.Children.Add(searchBox);

            Button find = new Button();
            find.Content = "Найти далее";
            find.Height = 26;
            find.MinWidth = 100;
            find.Padding = new Thickness(10, 0, 10, 0);
            find.Margin = new Thickness(6, 0, 6, 0);
            find.ToolTip = "Перейти к следующему совпадению (Enter, F3)";
            find.Click += delegate { FindNext(); };
            searchPanel.Children.Add(find);

            searchInfo = new TextBlock();
            searchInfo.VerticalAlignment = VerticalAlignment.Center;
            searchInfo.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            searchPanel.Children.Add(searchInfo);

            DockPanel.SetDock(searchPanel, Dock.Top);
            panel.Children.Add(searchPanel);

            content = new TextBox();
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
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    searchBox.Focus();
                    searchBox.SelectAll();
                    e.Handled = true;
                }
                else if (e.Key == Key.F3)
                {
                    FindNext();
                    e.Handled = true;
                }
            };
            Loaded += delegate { content.Focus(); content.CaretIndex = 0; };
        }

        void FindNext()
        {
            string query = searchBox.Text ?? "";
            if (query.Length == 0)
            {
                searchInfo.Text = "Введите текст";
                return;
            }
            string text = content.Text ?? "";
            if (!string.Equals(query, lastQuery, StringComparison.Ordinal))
            {
                lastQuery = query;
                matchIndex = 0;
            }
            int total = 0;
            int pos = 0;
            while (pos <= text.Length - query.Length)
            {
                int found = text.IndexOf(query, pos, StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                total++;
                pos = found + Math.Max(1, query.Length);
            }
            if (total == 0)
            {
                searchInfo.Text = "Не найдено";
                return;
            }
            if (matchIndex >= total) matchIndex = 0;
            int current = -1;
            int ordinal = 0;
            pos = 0;
            while (pos <= text.Length - query.Length)
            {
                int found = text.IndexOf(query, pos, StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                if (ordinal == matchIndex) { current = found; break; }
                ordinal++;
                pos = found + Math.Max(1, query.Length);
            }
            if (current < 0) { matchIndex = 0; return; }
            int shown = matchIndex + 1;
            matchIndex = (matchIndex + 1) % total;
            content.Focus();
            content.Select(current, query.Length);
            int line = content.GetLineIndexFromCharacterIndex(current);
            if (line >= 0) content.ScrollToLine(line);
            searchInfo.Text = "Совпадение " + shown + " из " + total;
        }
    }
}
