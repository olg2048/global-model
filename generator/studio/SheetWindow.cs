using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Диалог создания и переименования листа FB-диаграммы.
    // Лист — это группа блоков C<лист><блок>, а не лист Excel.
    public class SheetWindow : Window
    {
        readonly TextBox numberBox;
        readonly TextBox nameBox;
        readonly TextBlock errorText;

        public string SheetNumber { get; private set; }
        public string SheetName { get; private set; }

        public SheetWindow(string title, string number, string name, bool numberEditable)
        {
            Title = title;
            WindowSizing.Width(this, 460, 380);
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
            ok.Content = numberEditable ? "Создать" : "Переименовать";
            ok.Width = 126;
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

            TextBlock numberLabel = new TextBlock();
            numberLabel.Text = "Номер листа (две цифры)";
            numberLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            numberLabel.Margin = new Thickness(0, 0, 0, 3);
            panel.Children.Add(numberLabel);

            numberBox = new TextBox();
            numberBox.Text = number;
            numberBox.Height = 26;
            numberBox.MaxLength = 2;
            numberBox.IsReadOnly = !numberEditable;
            numberBox.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(numberBox);

            TextBlock nameLabel = new TextBlock();
            nameLabel.Text = "Название листа";
            nameLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            nameLabel.Margin = new Thickness(0, 0, 0, 3);
            panel.Children.Add(nameLabel);

            nameBox = new TextBox();
            nameBox.Text = name;
            nameBox.Height = 26;
            nameBox.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(nameBox);

            TextBlock hint = new TextBlock();
            hint.Text = "Лист FB-диаграммы — это группа блоков с одинаковым номером в координате C<лист><блок>. Физический лист Excel остаётся один: GNRC.";
            hint.TextWrapping = TextWrapping.Wrap;
            hint.FontSize = 10.5;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            panel.Children.Add(hint);

            scroll.Content = panel;
            root.Children.Add(scroll);
            Content = root;
            Loaded += delegate
            {
                if (numberEditable) { numberBox.Focus(); numberBox.SelectAll(); }
                else { nameBox.Focus(); nameBox.SelectAll(); }
            };
        }

        void Accept()
        {
            string number = numberBox.Text.Trim();
            if (!SheetCatalog.IsValidNumber(number))
            {
                errorText.Text = "Номер листа должен состоять из двух цифр: 01…99";
                return;
            }
            string name = nameBox.Text.Trim();
            if (name.Length == 0)
            {
                errorText.Text = "Введите название листа";
                return;
            }
            if (name.IndexOf('\t') >= 0 || name.IndexOf('\r') >= 0 || name.IndexOf('\n') >= 0)
            {
                errorText.Text = "Название не должно содержать табуляцию или перевод строки";
                return;
            }
            SheetNumber = number;
            SheetName = name;
            DialogResult = true;
        }
    }
}
