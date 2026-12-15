using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Диалог добавления нового блока в GNRC.
    public class AddBlockWindow : Window
    {
        readonly ComboBox typeBox;
        readonly TextBox coordBox;
        readonly TextBox nameBox;
        readonly TextBlock errorText;

        public string SelectedType { get; private set; }
        public string Coord { get; private set; }
        public string BlockName { get; private set; }

        public AddBlockWindow(PortRegistry ports, string suggestedCoord)
        {
            Title = "Новый блок";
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
            ok.Content = "Добавить";
            ok.Width = 100;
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

            List<string> types = new List<string>(ports.Types.Keys);
            types.Sort(StringComparer.Ordinal);

            typeBox = new ComboBox();
            typeBox.Height = 26;
            typeBox.Margin = new Thickness(0, 0, 0, 8);
            foreach (string type in types)
            {
                PortInfo info = ports.Types[type];
                ComboBoxItem item = new ComboBoxItem();
                item.Content = type + (info.Kind.Length > 0 ? "  ·  " + info.Kind : "");
                item.Tag = type;
                typeBox.Items.Add(item);
            }
            if (typeBox.Items.Count > 0) typeBox.SelectedIndex = 0;
            panel.Children.Add(Label("Тип блока"));
            panel.Children.Add(typeBox);

            coordBox = new TextBox();
            coordBox.Text = suggestedCoord;
            coordBox.FontFamily = new FontFamily("Consolas");
            coordBox.Height = 26;
            coordBox.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(Label("Координата (C02001)"));
            panel.Children.Add(coordBox);

            nameBox = new TextBox();
            nameBox.Height = 26;
            nameBox.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(Label("Имя экземпляра"));
            panel.Children.Add(nameBox);

            scroll.Content = panel;
            root.Children.Add(scroll);
            Content = root;
            Loaded += delegate { coordBox.Focus(); coordBox.SelectAll(); };
        }

        static TextBlock Label(string text)
        {
            TextBlock label = new TextBlock();
            label.Text = text;
            label.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            label.Margin = new Thickness(0, 0, 0, 3);
            return label;
        }

        void Accept()
        {
            ComboBoxItem item = typeBox.SelectedItem as ComboBoxItem;
            string type = item == null ? "" : Convert.ToString(item.Tag);
            string coord = coordBox.Text.Trim().ToUpperInvariant();
            if (type.Length == 0) { errorText.Text = "Выберите тип блока"; return; }
            if (!ValidCoord(coord)) { errorText.Text = "Координата должна быть вида C02001"; return; }
            SelectedType = type;
            Coord = coord;
            BlockName = nameBox.Text.Trim();
            DialogResult = true;
        }

        static bool ValidCoord(string coord)
        {
            if (coord.Length < 4 || coord[0] != 'C') return false;
            for (int i = 1; i < coord.Length; i++)
                if (coord[i] < '0' || coord[i] > '9') return false;
            return true;
        }
    }
}
