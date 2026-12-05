using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace GnrcStudio
{
    // Список проектов конфигурации из папки progects.
    public class ProjectListWindow : Window
    {
        class ProjectEntry
        {
            public string Name { get; set; }
            public string Changed { get; set; }
            public string Size { get; set; }
            public string Path { get; set; }
        }

        readonly ListView list;
        readonly Button openButton;
        readonly TextBlock emptyText;
        readonly string projectsDir;

        public string SelectedPath { get; private set; }
        public bool CreateNew { get; private set; }

        public ProjectListWindow(string projectsDir)
        {
            this.projectsDir = projectsDir;
            Title = "Проекты";
            WindowSizing.Size(this, 720, 480, 560, 360);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            DockPanel root = new DockPanel();
            root.Margin = new Thickness(16);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            openButton = MakeButton("Открыть", 100);
            openButton.IsDefault = true;
            openButton.Click += delegate { OpenSelected(); };
            Button create = MakeButton("Новый проект", 130);
            create.Margin = new Thickness(8, 0, 0, 0);
            create.Click += delegate { CreateNew = true; DialogResult = true; };
            Button browse = MakeButton("Обзор…", 100);
            browse.Margin = new Thickness(8, 0, 0, 0);
            browse.Click += delegate { Browse(); };
            Button cancel = MakeButton("Отмена", 90);
            cancel.Margin = new Thickness(8, 0, 0, 0);
            cancel.IsCancel = true;
            buttons.Children.Add(openButton);
            buttons.Children.Add(create);
            buttons.Children.Add(browse);
            buttons.Children.Add(cancel);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            TextBlock header = new TextBlock();
            header.Text = "Проекты конфигурации";
            header.FontSize = 15;
            header.FontWeight = FontWeights.SemiBold;
            header.Margin = new Thickness(0, 0, 0, 4);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            TextBlock folder = new TextBlock();
            folder.Text = projectsDir;
            folder.Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x7D, 0x8B));
            folder.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(folder, Dock.Top);
            root.Children.Add(folder);

            emptyText = new TextBlock();
            emptyText.Text = "В папке progects пока нет проектов. Нажмите «Новый проект».";
            emptyText.Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x7D, 0x8B));
            emptyText.TextWrapping = TextWrapping.Wrap;
            emptyText.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(emptyText, Dock.Top);
            root.Children.Add(emptyText);

            list = new ListView();
            list.Margin = new Thickness(0, 0, 0, 0);
            GridView view = new GridView();
            view.Columns.Add(Column("Имя", "Name", 280));
            view.Columns.Add(Column("Изменён", "Changed", 140));
            view.Columns.Add(Column("Размер", "Size", 90));
            list.View = view;
            list.MouseDoubleClick += delegate { OpenSelected(); };
            list.SelectionChanged += delegate { UpdateButtons(); };
            root.Children.Add(list);

            Content = root;

            List<ProjectEntry> entries = LoadEntries();
            list.ItemsSource = entries;
            emptyText.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (entries.Count > 0) list.SelectedIndex = 0;
            UpdateButtons();
            Loaded += delegate { list.Focus(); };
        }

        static Button MakeButton(string text, double width)
        {
            Button b = new Button();
            b.Content = text;
            b.Width = width;
            b.Height = 28;
            return b;
        }

        static GridViewColumn Column(string header, string path, double width)
        {
            GridViewColumn c = new GridViewColumn();
            c.Header = header;
            c.Width = width;
            c.DisplayMemberBinding = new Binding(path);
            return c;
        }

        List<ProjectEntry> LoadEntries()
        {
            List<ProjectEntry> entries = new List<ProjectEntry>();
            try
            {
                string[] files = Directory.GetFiles(projectsDir, "*.xlsx");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    FileInfo info = new FileInfo(file);
                    ProjectEntry entry = new ProjectEntry();
                    entry.Name = Path.GetFileNameWithoutExtension(file);
                    entry.Changed = info.LastWriteTime.ToString("dd.MM.yyyy HH:mm");
                    entry.Size = Math.Max(1, info.Length / 1024) + " КБ";
                    entry.Path = file;
                    entries.Add(entry);
                }
            }
            catch
            {
            }
            return entries;
        }

        void UpdateButtons()
        {
            openButton.IsEnabled = list.SelectedItem != null;
        }

        void OpenSelected()
        {
            ProjectEntry entry = list.SelectedItem as ProjectEntry;
            if (entry == null) return;
            SelectedPath = entry.Path;
            DialogResult = true;
        }

        void Browse()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Открыть проект";
            dlg.Filter = "Книга GNRC (*.xlsx)|*.xlsx|Все файлы (*.*)|*.*";
            dlg.InitialDirectory = projectsDir;
            if (dlg.ShowDialog(this) != true) return;
            SelectedPath = dlg.FileName;
            DialogResult = true;
        }
    }
}
