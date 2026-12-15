using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace GnrcStudio
{
    // Read-only C# code generated for one FB block.
    public class BlockCodeWindow : Window
    {
        readonly string code;

        public BlockCodeWindow(GnrcNode node, string code)
        {
            this.code = code == null ? "" : code;
            Title = "C# блока " + node.Coord + (node.Name.Length > 0 ? " — " + node.Name : "");
            Width = 1000;
            Height = 700;
            MinWidth = 600;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Brushes.White;

            DockPanel root = new DockPanel();
            Content = root;

            TextBlock info = new TextBlock();
            info.Text = node.Type + " · " + node.Coord + " · строк: " + CountLines(this.code);
            info.Margin = new Thickness(10, 8, 10, 6);
            info.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            DockPanel.SetDock(info, Dock.Top);
            root.Children.Add(info);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.Margin = new Thickness(10, 4, 10, 8);
            actions.Children.Add(MakeButton("Копировать", delegate { CopyCode(); }, "Скопировать код в буфер обмена"));
            actions.Children.Add(MakeButton("Сохранить…", delegate { SaveCode(node); }, "Сохранить код в файл"));
            actions.Children.Add(MakeButton("?", delegate { ShowHelp(); }, "Справка по C# блока"));
            DockPanel.SetDock(actions, Dock.Bottom);
            root.Children.Add(actions);

            TextBox text = new TextBox();
            text.Text = this.code;
            text.IsReadOnly = true;
            text.AcceptsReturn = true;
            text.AcceptsTab = true;
            text.FontFamily = new FontFamily("Consolas");
            text.FontSize = 12;
            text.Padding = new Thickness(8);
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.TextWrapping = TextWrapping.NoWrap;
            root.Children.Add(text);

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.F1)
                {
                    ShowHelp();
                    e.Handled = true;
                }
            };
        }

        void ShowHelp()
        {
            HelpWindow window = new HelpWindow(HelpContext.BlockCode);
            window.Owner = this;
            window.ShowDialog();
        }

        static Button MakeButton(string text, RoutedEventHandler click, string tip)
        {
            Button b = new Button();
            b.Content = text;
            b.MinWidth = 90;
            b.Height = 28;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = tip;
            b.Click += click;
            return b;
        }

        void CopyCode()
        {
            try { Clipboard.SetText(code); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "C#", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void SaveCode(GnrcNode node)
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "Сохранить C# блока";
            dlg.Filter = "Текст (*.txt)|*.txt|C# (*.cs)|*.cs|Все файлы (*.*)|*.*";
            dlg.DefaultExt = ".txt";
            dlg.AddExtension = true;
            dlg.FileName = "CSharp_" + node.Coord + ".txt";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllText(dlg.FileName, code, Encoding.GetEncoding(1251));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "C#", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        static int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 1;
            foreach (char c in text) if (c == '\n') count++;
            return count;
        }
    }
}
