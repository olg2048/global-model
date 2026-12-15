using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Диалог переименования проекта.
    public class RenameWindow : Window
    {
        readonly TextBox nameBox;
        readonly TextBlock errorText;

        public string ProjectName { get; private set; }

        public RenameWindow(string currentName)
        {
            Title = "Переименовать проект";
            WindowSizing.Width(this, 430, 360);
            SizeToContent = SizeToContent.Height;
            WindowSizing.MaxHeight(this);
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            DockPanel root = new DockPanel();
            root.Margin = new Thickness(16);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 4, 0, 0);
            Button ok = new Button();
            ok.Content = "Переименовать";
            ok.Width = 120;
            ok.Height = 28;
            ok.IsDefault = true;
            ok.Click += delegate { Accept(); };
            Button cancel = new Button();
            cancel.Content = "Отмена";
            cancel.Width = 90;
            cancel.Height = 28;
            cancel.Margin = new Thickness(8, 0, 0, 0);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            errorText = new TextBlock();
            errorText.Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
            errorText.TextWrapping = TextWrapping.Wrap;
            errorText.Margin = new Thickness(0, 4, 0, 4);
            DockPanel.SetDock(errorText, Dock.Bottom);
            root.Children.Add(errorText);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

            StackPanel panel = new StackPanel();
            panel.Margin = new Thickness(0, 0, 0, 8);

            TextBlock label = new TextBlock();
            label.Text = "Имя проекта";
            label.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            label.Margin = new Thickness(0, 0, 0, 3);
            panel.Children.Add(label);

            nameBox = new TextBox();
            nameBox.Text = currentName;
            nameBox.Height = 26;
            nameBox.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(nameBox);

            scroll.Content = panel;
            root.Children.Add(scroll);
            Content = root;
            Loaded += delegate { nameBox.Focus(); nameBox.SelectAll(); };
        }

        void Accept()
        {
            string name = nameBox.Text.Trim();
            if (name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 5).Trim();
            name = name.TrimEnd('.');
            if (name.Length == 0)
            {
                errorText.Text = "Введите имя проекта";
                return;
            }
            foreach (char c in PathSafe.InvalidFileNameChars)
            {
                if (name.IndexOf(c) >= 0)
                {
                    errorText.Text = "Имя не должно содержать символ " + c;
                    return;
                }
            }
            ProjectName = name;
            DialogResult = true;
        }
    }

    static class PathSafe
    {
        public static readonly char[] InvalidFileNameChars = System.IO.Path.GetInvalidFileNameChars();
    }
}
