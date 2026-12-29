using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GnrcStudio
{
    // Editable table of control points (КТ) stored next to the project
    // in <project>.tests.tsv (UTF-8, columns separated by TAB).
    public class TestsTableView : Grid
    {
        class TestRow
        {
            public Grid Row;
            public TextBox Kt;
            public TextBox Purpose;
            public TextBox Impacts;
            public TextBox Expected;
            public TextBox Fact;
            public TextBox Result;
            public TextBox Note;
        }

        static readonly string[] Columns = new string[]
        {
            "КТ", "Назначение", "Воздействия", "Ожидание", "Факт", "Итог", "Примечание", ""
        };
        readonly double[] widths = TestsLayout.Defaults();

        readonly List<TestRow> rows = new List<TestRow>();
        readonly StackPanel rowsPanel = new StackPanel();
        readonly TextBlock statusText = new TextBlock();
        Grid headerGrid;
        ScrollViewer headerScroll;
        GnrcDocument document;
        string projectName = "";

        public string StatusText
        {
            get { return statusText.Text; }
        }

        public int RowCount
        {
            get { return rows.Count; }
        }

        public TestsTableView()
        {
            Background = Brushes.White;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel tools = new StackPanel();
            tools.Orientation = Orientation.Horizontal;
            tools.Margin = new Thickness(8, 6, 8, 6);

            Button add = MakeButton("Добавить КТ", delegate { AddEmptyRow(); }, "Добавить строку контрольной точки");
            tools.Children.Add(add);
            Button save = MakeButton("Сохранить", delegate { Save(); }, "Сохранить таблицу испытаний в <проект>.tests.tsv");
            tools.Children.Add(save);

            statusText.Margin = new Thickness(10, 0, 0, 0);
            statusText.VerticalAlignment = VerticalAlignment.Center;
            statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            tools.Children.Add(statusText);

            Border bar = new Border();
            bar.Background = Brushes.White;
            bar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.Child = tools;
            Grid.SetRow(bar, 0);
            Children.Add(bar);

            Border header = BuildHeader();
            header.HorizontalAlignment = HorizontalAlignment.Left;
            headerScroll = new ScrollViewer();
            headerScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            headerScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            headerScroll.CanContentScroll = false;
            headerScroll.Content = header;
            Grid.SetRow(headerScroll, 1);
            Children.Add(headerScroll);

            ScrollViewer scroll = new ScrollViewer();
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.CanContentScroll = false;
            scroll.Content = rowsPanel;
            rowsPanel.Margin = new Thickness(0);
            scroll.ScrollChanged += delegate
            {
                if (headerScroll != null)
                    headerScroll.ScrollToHorizontalOffset(scroll.HorizontalOffset);
            };
            Grid.SetRow(scroll, 2);
            Children.Add(scroll);
        }

        static Button MakeButton(string text, RoutedEventHandler click, string tip)
        {
            Button b = new Button();
            b.Content = text;
            b.MinWidth = 92;
            b.Height = 28;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = tip;
            b.Click += click;
            return b;
        }

        void ApplyWidths(Grid grid)
        {
            grid.ColumnDefinitions.Clear();
            for (int i = 0; i < widths.Length; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(widths[i], GridUnitType.Pixel)
                });
        }

        void ResizeColumn(int index, double delta)
        {
            if (index < 0 || index >= widths.Length - 1) return;
            double w = widths[index] + delta;
            if (w < TestsLayout.MinWidth) w = TestsLayout.MinWidth;
            if (w > TestsLayout.MaxWidth) w = TestsLayout.MaxWidth;
            widths[index] = w;
            GridLength gl = new GridLength(w, GridUnitType.Pixel);
            if (headerGrid != null && index < headerGrid.ColumnDefinitions.Count)
                headerGrid.ColumnDefinitions[index].Width = gl;
            foreach (TestRow row in rows)
            {
                if (row.Row != null && index < row.Row.ColumnDefinitions.Count)
                    row.Row.ColumnDefinitions[index].Width = gl;
            }
        }

        void SaveWidths()
        {
            if (document == null || string.IsNullOrEmpty(document.GnrcPath)) return;
            try
            {
                TestsLayout.Save(document.GnrcPath, widths);
            }
            catch
            {
            }
        }

        Border BuildHeader()
        {
            Grid g = new Grid();
            headerGrid = g;
            ApplyWidths(g);
            for (int i = 0; i < Columns.Length; i++)
            {
                Border cell = new Border();
                cell.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
                cell.BorderThickness = new Thickness(1, 0, 1, 1);
                cell.Background = new SolidColorBrush(Color.FromRgb(0xE9, 0xEF, 0xF4));
                cell.Padding = new Thickness(4, 3, 4, 3);

                Grid content = new Grid();
                TextBlock t = new TextBlock();
                t.Text = Columns[i];
                t.FontWeight = FontWeights.SemiBold;
                t.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
                t.VerticalAlignment = VerticalAlignment.Center;
                content.Children.Add(t);

                if (i < widths.Length - 1)
                {
                    int column = i;
                    Thumb resizer = new Thumb();
                    resizer.Width = 5;
                    resizer.HorizontalAlignment = HorizontalAlignment.Right;
                    resizer.Cursor = Cursors.SizeWE;
                    resizer.Background = new SolidColorBrush(Color.FromRgb(0xA8, 0xB6, 0xC2));
                    resizer.Opacity = 0.7;
                    resizer.ToolTip = "Потяните, чтобы изменить ширину столбца; ширина запоминается для проекта";
                    resizer.DragDelta += delegate(object sender, DragDeltaEventArgs e)
                    {
                        ResizeColumn(column, e.HorizontalChange);
                    };
                    resizer.DragCompleted += delegate { SaveWidths(); };
                    content.Children.Add(resizer);
                }
                cell.Child = content;
                Grid.SetColumn(cell, i);
                g.Children.Add(cell);
            }
            return new Border { Child = g };
        }

        public void SetProject(GnrcDocument doc, string name)
        {
            document = doc;
            projectName = name ?? "";
            double[] saved = document == null || string.IsNullOrEmpty(document.GnrcPath)
                ? TestsLayout.Defaults()
                : TestsLayout.Load(document.GnrcPath);
            Array.Copy(saved, widths, widths.Length);
            if (headerGrid != null) ApplyWidths(headerGrid);
            rows.Clear();
            rowsPanel.Children.Clear();
            if (document == null || string.IsNullOrEmpty(document.GnrcPath))
            {
                statusText.Text = "Сохраните проект, чтобы хранить испытания";
                return;
            }
            string path = TestsPath();
            if (!File.Exists(path))
            {
                statusText.Text = "Испытания: файл ещё не создан — добавьте КТ и нажмите «Сохранить»";
                return;
            }
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string line in lines)
                {
                    if (line.Length == 0) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length > 0 && string.Equals(parts[0].Trim(), Columns[0], StringComparison.OrdinalIgnoreCase))
                        continue;
                    AddRow(parts);
                }
                statusText.Text = "Испытаний: " + rows.Count + " КТ · " + Path.GetFileName(path);
            }
            catch (Exception ex)
            {
                statusText.Text = "Ошибка чтения испытаний: " + ex.Message;
            }
        }

        string TestsPath()
        {
            if (document == null || string.IsNullOrEmpty(document.GnrcPath)) return "";
            return Path.ChangeExtension(document.GnrcPath, ".tests.tsv");
        }

        void AddEmptyRow()
        {
            string name = "КТ" + (rows.Count + 1).ToString();
            AddRow(new string[] { name, "", "", "", "", "", "" });
            if (rows.Count > 0)
            {
                TestRow last = rows[rows.Count - 1];
                last.Purpose.Focus();
            }
            statusText.Text = "Испытаний: " + rows.Count + " КТ (не сохранено)";
        }

        void AddRow(string[] values)
        {
            TestRow row = new TestRow();
            row.Row = new Grid();
            ApplyWidths(row.Row);
            row.Kt = AddCell(row.Row, 0, values, 0);
            row.Purpose = AddCell(row.Row, 1, values, 1);
            row.Impacts = AddCell(row.Row, 2, values, 2);
            row.Expected = AddCell(row.Row, 3, values, 3);
            row.Fact = AddCell(row.Row, 4, values, 4);
            row.Result = AddCell(row.Row, 5, values, 5);
            row.Note = AddCell(row.Row, 6, values, 6);

            Button del = new Button();
            del.Content = "×";
            del.ToolTip = "Удалить строку";
            del.Margin = new Thickness(2);
            del.Height = 24;
            del.Click += delegate
            {
                rows.Remove(row);
                rowsPanel.Children.Remove(row.Row);
                statusText.Text = "Испытаний: " + rows.Count + " КТ (не сохранено)";
            };
            Grid.SetColumn(del, 7);
            row.Row.Children.Add(del);

            rows.Add(row);
            rowsPanel.Children.Add(row.Row);
        }

        static TextBox AddCell(Grid grid, int col, string[] values, int valueIndex)
        {
            TextBox box = new TextBox();
            box.Text = values != null && valueIndex < values.Length ? values[valueIndex] : "";
            box.Margin = new Thickness(2);
            box.Height = 26;
            box.VerticalContentAlignment = VerticalAlignment.Center;
            box.BorderBrush = new SolidColorBrush(Color.FromRgb(0xCF, 0xD8, 0xE0));
            Grid.SetColumn(box, col);
            grid.Children.Add(box);
            return box;
        }

        static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
        }

        void Save()
        {
            string path = TestsPath();
            if (string.IsNullOrEmpty(path))
            {
                MessageBox.Show("Сначала сохраните проект: файл испытаний хранится рядом с книгой проекта.",
                    "Испытания", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                List<string> lines = new List<string>();
                lines.Add(string.Join("\t", Columns));
                foreach (TestRow row in rows)
                {
                    lines.Add(string.Join("\t", new string[]
                    {
                        Clean(row.Kt.Text), Clean(row.Purpose.Text), Clean(row.Impacts.Text),
                        Clean(row.Expected.Text), Clean(row.Fact.Text), Clean(row.Result.Text),
                        Clean(row.Note.Text)
                    }));
                }
                File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(true));
                statusText.Text = "Сохранено: " + Path.GetFileName(path) + " · " + rows.Count + " КТ";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Испытания", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
