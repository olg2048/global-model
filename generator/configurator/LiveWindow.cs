using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Немодальное окно Live-наладки: показывает значения входов зонда и
    // позволяет задавать/снимать ручные задания на внешние входы модели.
    public class LiveWindow : Window
    {
        readonly List<ProbeMap.InputInfo> inputs = new List<ProbeMap.InputInfo>();
        readonly Dictionary<string, TextBlock> currentBlocks = new Dictionary<string, TextBlock>(StringComparer.Ordinal);
        readonly Dictionary<string, TextBox> forceBoxes = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        readonly TextBlock statusText = new TextBlock();
        bool closingByApp;

        public event Action<string, string> OverrideChanged;
        public event Action ClearAllRequested;
        public event Action StopRequested;

        public LiveWindow(GnrcDocument doc)
        {
            inputs = ProbeMap.Inputs(doc);
            Title = "Live-наладка (зонд)";
            WindowSizing.Size(this, 620, 560, 480, 360);
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            DockPanel root = new DockPanel();
            root.Margin = new Thickness(12);
            Content = root;

            StackPanel bottom = new StackPanel();
            bottom.Orientation = Orientation.Horizontal;
            bottom.Margin = new Thickness(0, 8, 0, 0);
            Button clearAll = MakeButton("Снять все ручные задания", delegate
            {
                foreach (TextBox box in forceBoxes.Values) box.Text = "";
                if (ClearAllRequested != null) ClearAllRequested();
            }, "Очистить файл команд зонда");
            clearAll.MinWidth = 160;
            bottom.Children.Add(clearAll);
            Button stop = MakeButton("Остановить Live", delegate
            {
                if (StopRequested != null) StopRequested();
            }, "Остановить опрос зонда и закрыть Live-режим");
            stop.MinWidth = 140;
            bottom.Children.Add(stop);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            StackPanel top = new StackPanel();
            TextBlock hint = new TextBlock();
            hint.Text = "Зонд в функции АСУСИМ пишет значения в " + LiveBridge.StatePath +
                ", а команды читает из " + LiveBridge.CommandPath + ".";
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
            hint.Margin = new Thickness(0, 0, 0, 4);
            top.Children.Add(hint);
            statusText.Text = "Ожидание зонда...";
            statusText.FontWeight = FontWeights.SemiBold;
            statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
            statusText.Margin = new Thickness(0, 0, 0, 8);
            top.Children.Add(statusText);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            StackPanel rows = new StackPanel();
            if (inputs.Count == 0)
            {
                TextBlock empty = new TextBlock();
                empty.Text = "В проекте нет внешних входов модели (сигналов с дефисом в колонке D).";
                empty.TextWrapping = TextWrapping.Wrap;
                empty.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
                rows.Children.Add(empty);
            }
            if (inputs.Count > 0)
            {
                Grid header = new Grid();
                header.Margin = new Thickness(0, 0, 0, 4);
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
                TextBlock h1 = new TextBlock();
                h1.Text = "Вход модели";
                h1.FontSize = 10.5;
                h1.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
                Grid.SetColumn(h1, 0);
                header.Children.Add(h1);
                TextBlock h2 = new TextBlock();
                h2.Text = "Зонд";
                h2.FontSize = 10.5;
                h2.Margin = new Thickness(6, 0, 6, 0);
                h2.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
                Grid.SetColumn(h2, 1);
                header.Children.Add(h2);
                TextBlock h3 = new TextBlock();
                h3.Text = "Ручное задание";
                h3.FontSize = 10.5;
                h3.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
                Grid.SetColumn(h3, 2);
                header.Children.Add(h3);
                rows.Children.Add(header);
            }
            foreach (ProbeMap.InputInfo input in inputs)
            {
                Grid row = new Grid();
                row.Margin = new Thickness(0, 0, 0, 6);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });

                TextBlock name = new TextBlock();
                name.Text = input.Name;
                name.FontFamily = new FontFamily("Consolas");
                name.VerticalAlignment = VerticalAlignment.Center;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.ToolTip = input.Variable;
                Grid.SetColumn(name, 0);
                row.Children.Add(name);

                TextBlock current = new TextBlock();
                current.Text = "—";
                current.FontFamily = new FontFamily("Consolas");
                current.FontWeight = FontWeights.SemiBold;
                current.VerticalAlignment = VerticalAlignment.Center;
                current.Margin = new Thickness(6, 0, 6, 0);
                Grid.SetColumn(current, 1);
                row.Children.Add(current);
                currentBlocks[input.Name] = current;

                TextBox force = new TextBox();
                force.Height = 26;
                force.VerticalContentAlignment = VerticalAlignment.Center;
                force.FontFamily = new FontFamily("Consolas");
                force.ToolTip = "Значение ручного задания; пусто — не задано";
                Grid.SetColumn(force, 2);
                row.Children.Add(force);
                forceBoxes[input.Name] = force;

                string nameCopy = input.Name;
                Button set = MakeButton("Задать", delegate { Apply(nameCopy); }, "Записать ручное задание в файл команд зонда");
                set.MinWidth = 60;
                set.Padding = new Thickness(4, 0, 4, 0);
                set.Margin = new Thickness(3, 0, 2, 0);
                Grid.SetColumn(set, 3);
                row.Children.Add(set);

                Button clear = MakeButton("Снять", delegate
                {
                    TextBox box;
                    if (forceBoxes.TryGetValue(nameCopy, out box)) box.Text = "";
                    if (OverrideChanged != null) OverrideChanged(nameCopy, "");
                }, "Снять ручное задание с этого входа");
                clear.MinWidth = 54;
                clear.Padding = new Thickness(4, 0, 4, 0);
                clear.Margin = new Thickness(2, 0, 0, 0);
                Grid.SetColumn(clear, 4);
                row.Children.Add(clear);

                rows.Children.Add(row);
            }
            scroll.Content = rows;
            root.Children.Add(scroll);

            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (closingByApp) return;
                closingByApp = true;
                if (StopRequested != null) StopRequested();
            };
        }

        static Button MakeButton(string text, RoutedEventHandler click, string tip)
        {
            Button b = new Button();
            b.Content = text;
            b.MinWidth = 92;
            b.Height = 26;
            b.Padding = new Thickness(8, 0, 8, 0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = tip;
            b.Click += click;
            return b;
        }

        void Apply(string name)
        {
            TextBox box;
            if (!forceBoxes.TryGetValue(name, out box)) return;
            string text = (box.Text ?? "").Trim();
            if (text.Length > 0)
            {
                double value;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                    !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
                {
                    MessageBox.Show(this, "Введите число, например 5 или 0.5.", "Live-наладка",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                text = value.ToString("R", CultureInfo.InvariantCulture);
            }
            if (OverrideChanged != null) OverrideChanged(name, text);
        }

        public void UpdateState(Dictionary<string, double> values, HashSet<string> forced, string status)
        {
            statusText.Text = status ?? "";
            foreach (ProbeMap.InputInfo input in inputs)
            {
                TextBlock block;
                if (!currentBlocks.TryGetValue(input.Name, out block)) continue;
                double value;
                if (values != null && values.TryGetValue(input.Variable, out value))
                {
                    block.Text = value.ToString("0.####", CultureInfo.InvariantCulture);
                    bool isForced = forced != null && forced.Contains(input.Variable);
                    block.Foreground = new SolidColorBrush(isForced
                        ? Color.FromRgb(0xC0, 0x6A, 0x00)
                        : Color.FromRgb(0x00, 0x69, 0x5C));
                }
                else
                {
                    block.Text = "—";
                    block.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
                }
            }
        }

        public void CloseByApp()
        {
            closingByApp = true;
            Close();
        }
    }
}
