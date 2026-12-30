using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GnrcStudio
{
    public class MainWindow : Window
    {
        class InputChange
        {
            public string Coord = "";
            public string Port = "";
            public string Before = "";
            public string After = "";
            public bool IsValue;
        }

        class InputTag
        {
            public string Coord = "";
            public string Port = "";
            public bool IsValue;
            public InputTag(string coord, string port, bool isValue)
            {
                Coord = coord;
                Port = port;
                IsValue = isValue;
            }
        }

        class EditTag
        {
            public string Coord = "";
            public string Field = "";
            public string Name = "";
            public EditTag(string coord, string field, string name) { Coord = coord; Field = field; Name = name; }
        }

        class SheetRow
        {
            public string Number = "";
            public string Name = "";
            public int Count;
            public SheetRow(string number, string name, int count) { Number = number; Name = name; Count = count; }
            public override string ToString()
            {
                if (Number.Length == 0) return Name + " · " + Count;
                return Number + " · " + Name + " · " + Count;
            }
        }

        readonly string root;
        readonly string backupsDir;
        readonly string templatesDir;
        readonly string defaultOutput;
        readonly string projectsDir;

        string gnrcPath = "";
        string portsPath = "";
        string projectName = "GNRC";
        GnrcDocument doc;
        DiagramView diagram;
        StackPanel inspector;
        TextBlock statusText;
        TextBlock statsText;
        TextBox searchBox;
        ListBox sheetList;
        MenuItem undoMenu;
        MenuItem redoMenu;
        MenuItem saveMenu;
        Button saveButton;
        Button liveButton;
        DispatcherTimer liveTimer;
        LiveWindow liveWindow;
        bool liveActive;
        readonly Dictionary<string, double> liveValues = new Dictionary<string, double>(StringComparer.Ordinal);
        readonly Dictionary<string, double> liveOverrides = new Dictionary<string, double>(StringComparer.Ordinal);
        string currentSheet = "";
        bool rebuildingSheets;

        readonly Stack<InputChange> undoStack = new Stack<InputChange>();
        readonly Stack<InputChange> redoStack = new Stack<InputChange>();

        GnrcNode selectedNode;
        string selectedPort = "";
        GnrcEdge selectedEdge;
        AsusimExport asusimExport;
        AsusimInstanceInfo selectedDevice;
        string selectedDevicePort = "";
        bool rebuildingInspector;

        public MainWindow(string[] args)
        {
            root = FindRoot();
            backupsDir = Path.Combine(root, @"generator\data\backups");
            templatesDir = Path.Combine(root, @"templates");
            defaultOutput = Path.Combine(root, @"out\Программа С для АСУСИМ.txt");
            projectsDir = Path.Combine(root, "progects");
            Directory.CreateDirectory(projectsDir);
            EnsureInitialProject();
            try { GlobalContext.Write(projectsDir); } catch { }

            Title = "GlobalModelConfigurator";
            WindowSizing.MinSize(this, 1400, 850, 1000, 600);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowState = WindowState.Maximized;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            BuildUi();
            Loaded += delegate
            {
                string initial = Path.Combine(projectsDir, "example_Stender.xlsx");
                if (!File.Exists(initial)) initial = Path.Combine(projectsDir, "GNRC.xlsx");
                if (!File.Exists(initial)) initial = Path.Combine(root, @"generator\data\GNRC.xlsx");
                string select = "";
                bool explicitPath = false;
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--gnrc" && i + 1 < args.Length) { initial = args[i + 1]; explicitPath = true; }
                    if (args[i] == "--select" && i + 1 < args.Length) { select = args[i + 1]; explicitPath = true; }
                }
                LoadDocument(initial);
                if (select.Length > 0) diagram.SelectCoord(select, "");
                if (!explicitPath)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { ShowProjectList(true); }),
                        DispatcherPriority.ApplicationIdle);
                }
            };
            Closing += OnClosing;
        }

        // В пустой папке проектов создаётся начальный проект из исходной книги.
        void EnsureInitialProject()
        {
            try
            {
                string exampleDir = Path.Combine(root, @"examples\example_Stender");
                string example = Path.Combine(exampleDir, "example_Stender.xlsx");
                string exampleMap = Path.Combine(exampleDir, "example_Stender.technology.txt");
                string stender = Path.Combine(projectsDir, "example_Stender.xlsx");
                string stenderMap = Path.Combine(projectsDir, "example_Stender.technology.txt");
                string exampleTests = Path.Combine(exampleDir, "example_Stender.tests.tsv");
                string stenderTests = Path.Combine(projectsDir, "example_Stender.tests.tsv");

                if (Directory.GetFiles(projectsDir, "*.xlsx").Length == 0)
                {
                    string source = File.Exists(example) ? example : Path.Combine(root, @"generator\data\GNRC.xlsx");
                    if (!File.Exists(source)) return;
                    string name = File.Exists(example) ? "example_Stender.xlsx" : "GNRC.xlsx";
                    File.Copy(source, Path.Combine(projectsDir, name));
                }
                if (File.Exists(exampleMap) && File.Exists(stender) && !File.Exists(stenderMap))
                    File.Copy(exampleMap, stenderMap);
                if (File.Exists(exampleTests) && File.Exists(stender) && !File.Exists(stenderTests))
                    File.Copy(exampleTests, stenderTests);
            }
            catch
            {
            }
        }

        static string FindRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6; i++)
            {
                if (File.Exists(Path.Combine(dir, @"generator\data\ports.json"))) return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        void BuildUi()
        {
            DockPanel rootPanel = new DockPanel();
            Content = rootPanel;

            Menu menu = new Menu();
            MenuItem file = new MenuItem();
            file.Header = "_Файл";
            AddItem(file, "Новый проект", "Ctrl+N", delegate { NewProject(); });
            AddItem(file, "Открыть…", "Ctrl+O", delegate { OpenFile(); });
            AddItem(file, "Импорт АСУСИМ…", "", delegate { ImportAsusim(); });
            AddItem(file, "Проекты…", "Ctrl+Shift+O", delegate { ShowProjectList(false); });
            AddItem(file, "Переименовать проект…", "F2", delegate { RenameProject(); });
            saveMenu = AddItem(file, "Сохранить", "Ctrl+S", delegate { SaveDocument(); });
            AddItem(file, "Сохранить как…", "Ctrl+Shift+S", delegate { SaveAsDocument(); });
            AddItem(file, "Экспорт C#…", "Ctrl+E", delegate { ExportAs(); });
            file.Items.Add(new Separator());
            AddItem(file, "Выход", "", delegate { Close(); });
            menu.Items.Add(file);

            MenuItem edit = new MenuItem();
            edit.Header = "_Правка";
            undoMenu = AddItem(edit, "Отменить", "Ctrl+Z", delegate { Undo(); });
            redoMenu = AddItem(edit, "Повторить", "Ctrl+Y", delegate { Redo(); });
            edit.Items.Add(new Separator());
            AddItem(edit, "Добавить блок…", "Ctrl+B", delegate { AddBlock(); });
            AddItem(edit, "Удалить блок…", "Ctrl+Delete", delegate { DeleteSelectedBlock(); });
            edit.Items.Add(new Separator());
            AddItem(edit, "Новый лист…", "Ctrl+Alt+N", delegate { NewSheet(); });
            AddItem(edit, "Переименовать лист…", "", delegate { RenameSheet(); });
            AddItem(edit, "Удалить лист…", "", delegate { DeleteSheet(); });
            edit.Items.Add(new Separator());
            AddItem(edit, "Найти", "Ctrl+F", delegate { searchBox.Focus(); searchBox.SelectAll(); });
            menu.Items.Add(edit);

            MenuItem view = new MenuItem();
            view.Header = "_Вид";
            AddItem(view, "Вписать в окно", "", delegate { diagram.Fit(); });
            AddItem(view, "Разложить блоки по связям", "", delegate { ArrangeByConnections(); });
            AddItem(view, "Схема…", "", delegate { ShowScheme(); });
            AddItem(view, "Приблизить", "", delegate { diagram.ZoomIn(); });
            AddItem(view, "Отдалить", "", delegate { diagram.ZoomOut(); });
            MenuItem hand = AddItem(view, "Рука (перетаскивание схемы)", "Space + мышь", delegate { });
            hand.IsCheckable = true;
            hand.Click += delegate { diagram.HandMode = hand.IsChecked; };
            view.Items.Add(new Separator());
            AddItem(view, "Live-наладка (зонд)", "", delegate { ToggleLive(); });
            view.Items.Add(new Separator());
            AddItem(view, "Состояние входов…", "Ctrl+I", delegate { ShowInputStates(); });
            AddItem(view, "Проверить связи…", "Ctrl+Shift+V", delegate { ShowValidation(); });
            menu.Items.Add(view);

            MenuItem help = new MenuItem();
            help.Header = "_Справка";
            AddItem(help, "Как работать", "F1", delegate { ShowHelp(); });
            help.Items.Add(new Separator());
            AddItem(help, "Проверить обновления…", "", delegate { ShowUpdates(); });
            menu.Items.Add(help);

            DockPanel.SetDock(menu, Dock.Top);
            rootPanel.Children.Add(menu);

            Border toolbar = new Border();
            toolbar.Background = Brushes.White;
            toolbar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            toolbar.BorderThickness = new Thickness(0, 0, 0, 1);
            toolbar.Padding = new Thickness(8, 6, 8, 6);
            WrapPanel tools = new WrapPanel();
            toolbar.Child = tools;

            tools.Children.Add(MakeButton("Новый", delegate { NewProject(); }, "Создать пустой проект"));
            tools.Children.Add(MakeButton("Открыть", delegate { OpenFile(); }, "Открыть GNRC.xlsx"));
            tools.Children.Add(MakeButton("Имя", delegate { RenameProject(); }, "Переименовать проект (F2)"));
            tools.Children.Add(MakeButton("Блок +", delegate { AddBlock(); }, "Добавить блок в проект"));
            tools.Children.Add(MakeButton("Лист +", delegate { NewSheet(); }, "Создать лист FB-диаграммы"));
            tools.Children.Add(MakeButton("Проверка", delegate { ShowValidation(); }, "Проверить входы и связи (Ctrl+Shift+V)"));
            saveButton = MakeButton("Сохранить", delegate { SaveDocument(); }, "Записать изменения в GNRC.xlsx");
            tools.Children.Add(saveButton);
            tools.Children.Add(MakeButton("Экспорт C#…", delegate { ExportAs(); }, "Собрать программу C# с зондом для АСУСИМ"));
            liveButton = MakeButton("Live", delegate { ToggleLive(); }, "Live-наладка через зонд: значения и ручные задания входов");
            tools.Children.Add(liveButton);
            tools.Children.Add(Separator());
            tools.Children.Add(MakeButton("Вписать в окно", delegate { diagram.Fit(); }, "Показать всю схему"));
            tools.Children.Add(MakeButton("−", delegate { diagram.ZoomOut(); }, "Отдалить"));
            tools.Children.Add(MakeButton("+", delegate { diagram.ZoomIn(); }, "Приблизить"));
            tools.Children.Add(Separator());

            TextBlock searchLabel = new TextBlock();
            searchLabel.Text = "Поиск:";
            searchLabel.VerticalAlignment = VerticalAlignment.Center;
            searchLabel.Margin = new Thickness(4, 0, 6, 0);
            searchLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            tools.Children.Add(searchLabel);

            searchBox = new TextBox();
            searchBox.Width = 210;
            searchBox.Height = 28;
            searchBox.VerticalContentAlignment = VerticalAlignment.Center;
            searchBox.ToolTip = "Координата, тип, имя блока или сигнал. Enter — следующий.";
            searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    if (!diagram.FindNext(searchBox.Text)) SetStatus("Не найдено: " + searchBox.Text);
                    e.Handled = true;
                }
            };
            tools.Children.Add(searchBox);
            tools.Children.Add(MakeButton("Найти", delegate { if (!diagram.FindNext(searchBox.Text)) SetStatus("Не найдено: " + searchBox.Text); }, "Найти"));
            tools.Children.Add(MakeButton("?", delegate { ShowHelp(); }, "Справка по текущему контексту (F1)"));

            DockPanel.SetDock(toolbar, Dock.Top);
            rootPanel.Children.Add(toolbar);

            Border statusBar = new Border();
            statusBar.Background = Brushes.White;
            statusBar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            statusBar.BorderThickness = new Thickness(0, 1, 0, 0);
            statusBar.Padding = new Thickness(8, 4, 8, 4);
            DockPanel statusPanel = new DockPanel();
            statusText = new TextBlock();
            statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            statusText.VerticalAlignment = VerticalAlignment.Center;
            statsText = new TextBlock();
            statsText.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            statsText.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(statsText, Dock.Right);
            statusPanel.Children.Add(statsText);
            statusPanel.Children.Add(statusText);
            statusBar.Child = statusPanel;
            DockPanel.SetDock(statusBar, Dock.Bottom);
            rootPanel.Children.Add(statusBar);

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(370) });

            Border left = new Border();
            left.Background = Brushes.White;
            left.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            left.BorderThickness = new Thickness(0, 0, 1, 0);
            DockPanel leftPanel = new DockPanel();
            TextBlock leftHeader = new TextBlock();
            leftHeader.Text = "Листы FB-диаграммы";
            leftHeader.FontSize = 14;
            leftHeader.FontWeight = FontWeights.SemiBold;
            leftHeader.Margin = new Thickness(12, 10, 12, 2);
            DockPanel.SetDock(leftHeader, Dock.Top);
            leftPanel.Children.Add(leftHeader);
            TextBlock leftHint = new TextBlock();
            leftHint.Text = "Группы блоков по координате C<лист><блок>.";
            leftHint.FontSize = 10.5;
            leftHint.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            leftHint.TextWrapping = TextWrapping.Wrap;
            leftHint.Margin = new Thickness(12, 0, 12, 8);
            DockPanel.SetDock(leftHint, Dock.Top);
            leftPanel.Children.Add(leftHint);

            WrapPanel sheetButtons = new WrapPanel();
            sheetButtons.Margin = new Thickness(8, 6, 8, 8);
            sheetButtons.Children.Add(MakeButton("+", delegate { NewSheet(); }, "Создать лист"));
            sheetButtons.Children.Add(MakeButton("Имя", delegate { RenameSheet(); }, "Переименовать лист"));
            sheetButtons.Children.Add(MakeButton("−", delegate { DeleteSheet(); }, "Удалить пустой лист"));
            DockPanel.SetDock(sheetButtons, Dock.Bottom);
            leftPanel.Children.Add(sheetButtons);

            sheetList = new ListBox();
            sheetList.Margin = new Thickness(8, 0, 8, 4);
            sheetList.SelectionChanged += SheetSelected;
            leftPanel.Children.Add(sheetList);
            left.Child = leftPanel;
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            diagram = new DiagramView();
            diagram.SelectionChanged += OnSelectionChanged;
            diagram.EdgePicked += OnEdgeSelected;
            diagram.DeviceSelected += OnDeviceSelected;
            diagram.InputChanged += ApplyInput;
            diagram.PositionChanged += MoveBlockByDrag;
            diagram.StatusChanged += delegate(string text) { if (text.Length > 0) SetStatus(text); };
            diagram.RightClicked += delegate(Point point) { ShowDiagramMenu(); };
            Grid.SetColumn(diagram, 1);
            grid.Children.Add(diagram);

            Border right = new Border();
            right.Background = Brushes.White;
            right.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            right.BorderThickness = new Thickness(1, 0, 0, 0);
            DockPanel rightPanel = new DockPanel();
            TextBlock rightHeader = new TextBlock();
            rightHeader.Text = "Свойства";
            rightHeader.FontSize = 14;
            rightHeader.FontWeight = FontWeights.SemiBold;
            rightHeader.Margin = new Thickness(12, 10, 12, 8);
            DockPanel.SetDock(rightHeader, Dock.Top);
            rightPanel.Children.Add(rightHeader);
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            inspector = new StackPanel();
            inspector.Margin = new Thickness(12, 0, 12, 12);
            scroll.Content = inspector;
            rightPanel.Children.Add(scroll);
            right.Child = rightPanel;
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
            rootPanel.Children.Add(grid);

            PreviewKeyDown += OnPreviewKeyDown;
            RefreshSheetList();
            RenderInspector();
            UpdateStats();
            UpdateTitle();
        }

        static Button MakeButton(string text, RoutedEventHandler click, string tip)
        {
            Button b = new Button();
            b.Content = text;
            b.MinWidth = 78;
            b.Height = 28;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = tip;
            b.Click += click;
            return b;
        }

        static Border Separator()
        {
            Border b = new Border();
            b.Width = 1;
            b.Height = 24;
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Margin = new Thickness(6, 2, 10, 2);
            b.Background = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            return b;
        }

        static MenuItem AddItem(MenuItem parent, string header, string gesture, RoutedEventHandler click)
        {
            MenuItem item = new MenuItem();
            item.Header = header;
            item.InputGestureText = gesture;
            item.Click += click;
            parent.Items.Add(item);
            return item;
        }

        void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (ctrl && alt && key == Key.N) { NewSheet(); e.Handled = true; }
            else if (ctrl && key == Key.N) { NewProject(); e.Handled = true; }
            else if (ctrl && shift && key == Key.O) { ShowProjectList(false); e.Handled = true; }
            else if (ctrl && key == Key.O) { OpenFile(); e.Handled = true; }
            else if (ctrl && key == Key.S && shift) { SaveAsDocument(); e.Handled = true; }
            else if (ctrl && key == Key.S) { SaveDocument(); e.Handled = true; }
            else if (ctrl && key == Key.E) { ExportAs(); e.Handled = true; }
            else if (ctrl && key == Key.B) { AddBlock(); e.Handled = true; }
            else if (ctrl && key == Key.Delete) { DeleteSelectedBlock(); e.Handled = true; }
            else if (ctrl && key == Key.F) { searchBox.Focus(); searchBox.SelectAll(); e.Handled = true; }
            else if (ctrl && key == Key.I) { ShowInputStates(); e.Handled = true; }
            else if (ctrl && shift && key == Key.V) { ShowValidation(); e.Handled = true; }
            else if (key == Key.F2) { RenameProject(); e.Handled = true; }
            else if (ctrl && key == Key.Z && !(Keyboard.FocusedElement is TextBox)) { Undo(); e.Handled = true; }
            else if (ctrl && key == Key.Y && !(Keyboard.FocusedElement is TextBox)) { Redo(); e.Handled = true; }
            else if (key == Key.F1) { ShowHelp(); e.Handled = true; }
        }

        void LoadDocument(string path)
        {
            if (liveActive) StopLive();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                SetStatus("Не найден GNRC: " + path);
                RenderInspector();
                return;
            }
            try
            {
                string ports = Path.Combine(root, @"generator\data\ports.json");
                string nearby = Path.Combine(Path.GetDirectoryName(path), "ports.json");
                if (File.Exists(nearby)) ports = nearby;
                GnrcDocument loaded = GnrcDocument.Load(path, ports);
                doc = loaded;
                gnrcPath = path;
                projectName = Path.GetFileNameWithoutExtension(path);
                portsPath = ports;
                undoStack.Clear();
                redoStack.Clear();
                selectedNode = null;
                selectedPort = "";
                selectedEdge = null;
                selectedDevice = null;
                selectedDevicePort = "";
                asusimExport = LoadLatestAsusim(doc);
                currentSheet = "";
                diagram.SetSheetFilter("");
                diagram.SetAsusimExport(asusimExport);
                diagram.SetDocument(doc, true);
                searchBox.Text = "";
                RefreshSheetList();
                RenderInspector();
                UpdateTitle();
                UpdateStats();
                SetStatus("Открыт " + Path.GetFileName(path) + " · блоков " + doc.Nodes.Count + " · листов " + doc.Sheets.Items.Count);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не удалось открыть GNRC", MessageBoxButton.OK, MessageBoxImage.Error);
                SetStatus("Ошибка открытия: " + ex.Message);
            }
        }

        void NewProject()
        {
            if (liveActive) StopLive();
            if (!ConfirmSave()) return;
            string ports = portsPath;
            if (string.IsNullOrEmpty(ports)) ports = Path.Combine(root, @"generator\data\ports.json");
            try
            {
                doc = GnrcDocument.Create(ports);
                portsPath = ports;
                gnrcPath = "";
                projectName = NextProjectName();
                undoStack.Clear();
                redoStack.Clear();
                selectedNode = null;
                selectedPort = "";
                selectedEdge = null;
                selectedDevice = null;
                selectedDevicePort = "";
                asusimExport = null;
                currentSheet = "";
                diagram.SetSheetFilter("");
                diagram.SetAsusimExport(null);
                diagram.SetDocument(doc, true);
                searchBox.Text = "";
                RefreshSheetList();
                RenderInspector();
                UpdateTitle();
                UpdateStats();
                SetStatus("Новый проект " + projectName + ". Добавьте листы и блоки, затем сохраните в папку progects.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не удалось создать проект", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        string NextProjectName()
        {
            const string prefix = "noname";
            int number = 0;
            while (true)
            {
                number++;
                string candidate = prefix + number;
                if (File.Exists(Path.Combine(projectsDir, candidate + ".xlsx"))) continue;
                if (string.Equals(candidate, projectName, StringComparison.OrdinalIgnoreCase)) continue;
                return candidate;
            }
        }

        void RenameProject()
        {
            if (doc == null) return;
            RenameWindow dlg = new RenameWindow(projectName);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;

            string name = dlg.ProjectName.Trim();
            if (name.Length == 0) return;
            if (string.Equals(name, projectName, StringComparison.Ordinal)) return;

            string oldPath = gnrcPath;
            if (oldPath.Length > 0 && File.Exists(oldPath))
            {
                string baseGnrc = Path.Combine(root, @"generator\data\GNRC.xlsx");
                if (string.Equals(Path.GetFullPath(oldPath), Path.GetFullPath(baseGnrc), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, "Исходная книга GNRC.xlsx не переименовывается. Сохраните проект как отдельный файл и переименуйте его.",
                        "Не удалось переименовать", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                string dir = Path.GetDirectoryName(oldPath);
                string target = Path.Combine(dir, name + ".xlsx");
                if (string.Equals(oldPath, target, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(Path.GetFileName(oldPath), Path.GetFileName(target), StringComparison.Ordinal))
                    {
                        projectName = name;
                        UpdateTitle();
                        SetStatus("Проект переименован: " + name);
                        return;
                    }
                    string temp = oldPath + ".rename.tmp";
                    try
                    {
                        File.Move(oldPath, temp);
                        File.Move(temp, target);
                        MoveContext(oldPath, target);
                        gnrcPath = target;
                        doc.GnrcPath = target;
                    }
                    catch (Exception ex)
                    {
                        if (File.Exists(temp) && !File.Exists(oldPath))
                            File.Move(temp, oldPath);
                        MessageBox.Show(this, ex.Message, "Не удалось переименовать",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                    projectName = name;
                    UpdateTitle();
                    SetStatus("Проект переименован: " + name);
                    return;
                }
                string lockFile = Path.Combine(dir, "~$" + Path.GetFileName(oldPath));
                if (File.Exists(lockFile))
                {
                    MessageBox.Show(this, "Книга открыта в Excel. Закройте " + Path.GetFileName(oldPath) + " и повторите.",
                        "Не удалось переименовать", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (File.Exists(target))
                {
                    MessageBox.Show(this, "Проект с именем «" + name + "» уже существует.",
                        "Не удалось переименовать", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                try
                {
                    File.Move(oldPath, target);
                    MoveContext(oldPath, target);
                    gnrcPath = target;
                    doc.GnrcPath = target;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Не удалось переименовать",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            else if (File.Exists(Path.Combine(projectsDir, name + ".xlsx")))
            {
                MessageBox.Show(this, "Проект с именем «" + name + "» уже существует.",
                    "Не удалось переименовать", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            projectName = name;
            UpdateTitle();
            SetStatus("Проект переименован: " + name);
        }

        void ShowInputStates()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }

            List<InputState> states = doc.InputStates(selectedNode);
            StringBuilder report = new StringBuilder();
            if (selectedNode != null)
            {
                report.Append("Блок ").Append(selectedNode.Coord).Append(" (").Append(selectedNode.Type).Append(")");
                if (selectedNode.Name.Length > 0) report.Append(" ").Append(selectedNode.Name);
                report.AppendLine();
            }
            else
            {
                report.AppendLine("Все блоки проекта");
            }
            report.AppendLine();

            int total = 0;
            int missing = 0;
            int i = 0;
            while (i < states.Count)
            {
                string id = states[i].Id;
                int j = i;
                int nodeMissing = 0;
                while (j < states.Count && states[j].Id == id)
                {
                    if (!states[j].Provided) nodeMissing++;
                    j++;
                }
                total += j - i;
                missing += nodeMissing;
                report.Append(states[i].Coord).Append(" ").Append(states[i].Type);
                if (!states[i].Enabled) report.Append(" [выключен]");
                report.Append(": входов ").Append(j - i).Append(", не задано ").Append(nodeMissing);
                report.AppendLine();
                for (int k = i; k < j; k++)
                {
                    report.Append("  ").Append(states[k].Text);
                    if (states[k].Connected && states[k].Value.Length > 0)
                        report.Append(" (значение: ").Append(states[k].Value).Append(")");
                    report.AppendLine();
                }
                report.AppendLine();
                i = j;
            }
            report.Append("Всего входов: ").Append(total).Append(", не задано: ").Append(missing).Append(".");

            InputStateWindow window = new InputStateWindow(report.ToString());
            window.Owner = this;
            window.ShowDialog();
        }

        void AddBlock()
        {
            if (doc == null)
            {
                NewProject();
                if (doc == null) return;
            }
            string ports = portsPath;
            if (string.IsNullOrEmpty(ports)) ports = Path.Combine(root, @"generator\data\ports.json");
            AddBlockWindow dlg = new AddBlockWindow(doc.Ports, doc.SuggestCoord(currentSheet.Length > 0 ? currentSheet : "01"));
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            string error;
            GnrcNode node = doc.AddBlock(dlg.SelectedType, dlg.Coord, dlg.BlockName, out error);
            if (node == null)
            {
                MessageBox.Show(this, error, "Не удалось добавить блок", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            undoStack.Clear();
            redoStack.Clear();
            currentSheet = node.Sheet;
            RefreshSheetList();
            diagram.SetSheetFilter(currentSheet);
            RefreshAfterEdit(node.Coord, "");
            SetStatus("Добавлен блок " + node.Coord + " · " + node.Type + " · лист " + currentSheet);
        }

        void OpenFile()
        {
            if (!ConfirmSave()) return;
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Книга Excel (*.xlsx)|*.xlsx|Все файлы (*.*)|*.*";
            dlg.InitialDirectory = projectsDir;
            dlg.FileName = gnrcPath;
            if (dlg.ShowDialog(this) == true) LoadDocument(dlg.FileName);
        }

        void ShowProjectList(bool startup)
        {
            if (!startup && !ConfirmSave()) return;
            ProjectListWindow dlg = new ProjectListWindow(projectsDir, gnrcPath);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            if (dlg.CreateNew)
            {
                NewProject();
                return;
            }
            if (!string.IsNullOrEmpty(dlg.SelectedPath)) LoadDocument(dlg.SelectedPath);
        }

        void RefreshSheetList()
        {
            if (sheetList == null) return;
            rebuildingSheets = true;
            try
            {
                sheetList.Items.Clear();
                if (doc == null)
                {
                    currentSheet = "";
                    return;
                }
                sheetList.Items.Add(new SheetRow("", "Все листы", doc.AllNodes.Count));
                foreach (SheetInfo info in doc.Sheets.Items)
                {
                    sheetList.Items.Add(new SheetRow(info.Number, info.Name, info.Count));
                }
                int selected = 0;
                for (int i = 0; i < sheetList.Items.Count; i++)
                {
                    SheetRow row = sheetList.Items[i] as SheetRow;
                    if (row != null && row.Number == currentSheet) { selected = i; break; }
                }
                sheetList.SelectedIndex = selected;
                currentSheet = selected == 0 ? "" : ((SheetRow)sheetList.Items[selected]).Number;
            }
            finally
            {
                rebuildingSheets = false;
            }
        }

        void SheetSelected(object sender, SelectionChangedEventArgs e)
        {
            if (rebuildingSheets || doc == null) return;
            SheetRow row = sheetList.SelectedItem as SheetRow;
            currentSheet = row == null ? "" : row.Number;
            diagram.SetSheetFilter(currentSheet);
            diagram.Fit();
            SetStatus(currentSheet.Length == 0
                ? "Все листы FB-диаграммы"
                : "Лист " + currentSheet + " · " + row.Name);
        }

        void NewSheet()
        {
            if (doc == null)
            {
                NewProject();
                if (doc == null) return;
            }
            string number = doc.NextSheetNumber();
            if (number.Length == 0)
            {
                MessageBox.Show(this, "Свободных номеров листов нет (01…99).", "Новый лист",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            SheetWindow dlg = new SheetWindow("Новый лист FB-диаграммы", number, "Лист " + number, true);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            string error;
            if (doc.AddSheet(dlg.SheetNumber, dlg.SheetName, out error) == null)
            {
                MessageBox.Show(this, error, "Не удалось создать лист", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            currentSheet = dlg.SheetNumber;
            RefreshSheetList();
            diagram.SetSheetFilter(currentSheet);
            diagram.Fit();
            UpdateTitle();
            UpdateStats();
            SetStatus("Создан лист " + currentSheet + " · " + dlg.SheetName + ". Добавьте на него блоки.");
        }

        void RenameSheet()
        {
            if (doc == null) return;
            if (currentSheet.Length == 0)
            {
                SetStatus("Сначала выберите лист в списке слева.");
                return;
            }
            SheetInfo info = doc.Sheets.Find(currentSheet);
            if (info == null) { SetStatus("Лист не найден"); return; }
            SheetWindow dlg = new SheetWindow("Имя листа FB-диаграммы", info.Number, info.Name, false);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            string error;
            if (!doc.RenameSheet(info.Number, dlg.SheetName, out error))
            {
                MessageBox.Show(this, error, "Не удалось переименовать лист", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            RefreshSheetList();
            diagram.SetSheetFilter(currentSheet);
            UpdateTitle();
            SetStatus("Лист " + info.Number + " переименован: " + dlg.SheetName);
        }

        void DeleteSheet()
        {
            if (doc == null || currentSheet.Length == 0)
            {
                SetStatus("Сначала выберите лист в списке слева.");
                return;
            }
            string error;
            if (!doc.DeleteSheet(currentSheet, out error))
            {
                MessageBox.Show(this, error, "Не удалось удалить лист", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string deleted = currentSheet;
            currentSheet = "";
            RefreshSheetList();
            diagram.SetSheetFilter("");
            diagram.Fit();
            UpdateTitle();
            UpdateStats();
            SetStatus("Удалён пустой лист " + deleted);
        }

        void ArrangeByConnections()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }
            int moved = doc.ArrangeByConnections();
            undoStack.Clear();
            redoStack.Clear();
            diagram.SetDocument(doc, false);
            UpdateTitle();
            UpdateStats();
            SetStatus("Блоки разложены по связям: последовательные цепочки слева направо, параллельные ветви друг под другом. Изменено позиций: " + moved + ".");
        }

        void MoveBlockByDrag(string coord, int x, int y)
        {
            if (doc == null) return;
            string error;
            if (!doc.SetPosition(coord, x, y, out error))
            {
                SetStatus(error);
                return;
            }
            undoStack.Clear();
            redoStack.Clear();
            diagram.SetDocument(doc, false);
            diagram.SelectCoord(coord, "");
            UpdateTitle();
            UpdateStats();
            selectedNode = doc.FindCoord(coord);
            selectedPort = "";
            selectedEdge = null;
            RenderInspector();
            SetStatus("Блок " + coord + ": X=" + x + ", Y=" + y +
                ". Положение сохраняется вместе с книгой; связи перестроены.");
        }

        void ShowBlockCode(GnrcNode node)
        {
            if (doc == null || node == null) return;
            try
            {
                string code = doc.GenerateBlockCode(templatesDir, node);
                if (string.IsNullOrEmpty(code.Trim()))
                {
                    SetStatus("Для блока " + node.Coord + " код не сгенерирован.");
                    return;
                }
                BlockCodeWindow window = new BlockCodeWindow(node, code);
                window.Owner = this;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "C#", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void ShowDiagramMenu()
        {
            ContextMenu menu = new ContextMenu();
            MenuItem schemes = new MenuItem();
            schemes.Header = "Схема…";
            schemes.Click += delegate { ShowScheme(); };
            menu.Items.Add(schemes);
            menu.Items.Add(new Separator());
            MenuItem fit = new MenuItem();
            fit.Header = "Вписать в окно";
            fit.Click += delegate { diagram.Fit(); };
            menu.Items.Add(fit);
            MenuItem arrange = new MenuItem();
            arrange.Header = "Разложить блоки по связям";
            arrange.Click += delegate { ArrangeByConnections(); };
            menu.Items.Add(arrange);
            menu.Items.Add(new Separator());
            MenuItem help = new MenuItem();
            help.Header = "Справка";
            help.Click += delegate { ShowHelp(); };
            menu.Items.Add(help);
            menu.PlacementTarget = diagram;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        void ShowScheme()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }
            try
            {
                ConnectionSchemeWindow window = new ConnectionSchemeWindow(doc, projectName, currentSheet);
                window.Owner = this;
                window.ShowDialog();
                ReloadAsusimDiagram();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Схема", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void ImportAsusim()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Импорт экспорта АСУСИМ";
            dlg.Filter = "Экспорт АСУСИМ (*.json)|*.json|Все файлы (*.*)|*.*";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                string path = dlg.FileName;
                ConnectionSchemeWindow window = new ConnectionSchemeWindow(doc, projectName, currentSheet);
                window.Owner = this;
                window.Loaded += delegate { window.LoadAsusimExport(path); };
                window.ShowDialog();
                ReloadAsusimDiagram();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Импорт АСУСИМ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void ShowValidation()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }
            ValidationReport report = doc.Validate();
            ValidationWindow window = new ValidationWindow(report.BuildText());
            window.Owner = this;
            window.ShowDialog();
            SetStatus("Проверка: ошибок " + report.Errors + ", предупреждений " + report.Warnings);
        }

        bool SaveDocument()
        {
            if (doc == null) return false;
            if (doc.GnrcPath.Length == 0) return SaveAsDocument();
            if (!doc.HasChanges && !doc.IsNew)
            {
                string context = WriteContext(doc.Changes());
                SetStatus(context.Length > 0 ? "Изменений нет · контекст: " + Path.GetFileName(context) : "Изменений нет");
                return true;
            }
            return SaveTo(doc.GnrcPath);
        }

        bool SaveAsDocument()
        {
            if (doc == null) return false;
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "Книга Excel (*.xlsx)|*.xlsx|Все файлы (*.*)|*.*";
            dlg.FileName = gnrcPath.Length > 0 ? Path.GetFileName(gnrcPath) : projectName + ".xlsx";
            dlg.InitialDirectory = gnrcPath.Length > 0
                ? Path.GetDirectoryName(gnrcPath)
                : projectsDir;
            if (dlg.ShowDialog(this) != true) return false;
            try
            {
                SaveResult result = doc.SaveAs(dlg.FileName, backupsDir);
                gnrcPath = doc.GnrcPath;
                projectName = Path.GetFileNameWithoutExtension(gnrcPath);
                AfterSave();
                string context = result.ContextPath.Length > 0 ? " · контекст: " + Path.GetFileName(result.ContextPath) : "";
                SetStatus("Сохранено как " + gnrcPath + context);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не удалось сохранить GNRC", MessageBoxButton.OK, MessageBoxImage.Error);
                SetStatus("Ошибка сохранения: " + ex.Message);
                return false;
            }
        }

        bool SaveTo(string path)
        {
            try
            {
                SaveResult result = doc.SaveToExcel(backupsDir);
                gnrcPath = doc.GnrcPath;
                projectName = Path.GetFileNameWithoutExtension(gnrcPath);
                AfterSave();
                string backup = result.BackupPath.Length > 0 ? " · резервная копия: " + Path.GetFileName(result.BackupPath) : "";
                string context = result.ContextPath.Length > 0 ? " · контекст: " + Path.GetFileName(result.ContextPath) : "";
                SetStatus("Сохранено строк: " + result.Changed + backup + context);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не удалось сохранить GNRC", MessageBoxButton.OK, MessageBoxImage.Error);
                SetStatus("Ошибка сохранения: " + ex.Message);
                return false;
            }
        }

        void AfterSave()
        {
            undoStack.Clear();
            redoStack.Clear();
            UpdateTitle();
            UpdateStats();
            RefreshSheetList();
            RenderInspector();
        }

        string WriteContext(List<RowUpdate> changes)
        {
            try
            {
                return ProjectContext.Write(doc, changes);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Контекст не записан: " + ex.Message);
                return "";
            }
        }

        void MoveContext(string oldPath, string newPath)
        {
            MoveSidecar(ProjectContext.PathFor(oldPath), ProjectContext.PathFor(newPath));
            MoveSidecar(SheetCatalog.PathFor(oldPath), SheetCatalog.PathFor(newPath));
            MoveSidecar(TestsLayout.WidthsPathFor(oldPath), TestsLayout.WidthsPathFor(newPath));
            MoveSidecar(AsusimDeviceLayout.PathFor(oldPath), AsusimDeviceLayout.PathFor(newPath));
            try { GlobalContext.Write(projectsDir); } catch { }
        }

        static void MoveSidecar(string oldPath, string newPath)
        {
            if (oldPath.Length == 0 || newPath.Length == 0) return;
            if (string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(oldPath)) return;
            try
            {
                File.Copy(oldPath, newPath, true);
                File.Delete(oldPath);
            }
            catch { }
        }

        bool ConfirmSave()
        {
            if (doc == null || !doc.HasChanges) return true;
            MessageBoxResult r = MessageBox.Show(this, "В GNRC есть несохранённые изменения. Сохранить?",
                "GlobalModelConfigurator", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Yes) return SaveDocument();
            return r == MessageBoxResult.No;
        }

        void ExportAs()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "Текст (*.txt)|*.txt|Все файлы (*.*)|*.*";
            dlg.FileName = Path.GetFileName(defaultOutput);
            dlg.InitialDirectory = Path.GetDirectoryName(defaultOutput);
            if (dlg.ShowDialog(this) == true) ExportTo(dlg.FileName);
        }

        void ExportTo(string path)
        {
            if (doc == null) return;
            ValidationReport report = doc.Validate();
            if (report.Errors > 0)
            {
                MessageBoxResult answer = MessageBox.Show(this,
                    "Проверка нашла ошибок: " + report.Errors + ", предупреждений: " + report.Warnings +
                    ".\n\nЭкспортировать всё равно?",
                    "Проверка связей", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;
            }
            try
            {
                ExportResult result = doc.Export(templatesDir, path, true);
                if (result.Ok)
                {
                    SetStatus("Экспортировано с зондом: " + result.OutputPath);
                    MessageBox.Show(this, "Программа собрана с зондом:\n" + result.OutputPath,
                        "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string text = result.ErrorText.Length > 0 ? result.ErrorText : "Неизвестная ошибка генератора";
                    SetStatus("Ошибка экспорта");
                    MessageBox.Show(this, "Генератор сообщил об ошибках:\n\n" + text,
                        "Экспорт", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                SetStatus("Ошибка экспорта: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void ApplyInput(string coord, string port, string value)
        {
            if (doc == null) return;
            string before = doc.GetInputValue(coord, port);
            if (string.Equals(before, value == null ? "" : value.Trim(), StringComparison.Ordinal)) return;
            string error;
            if (!doc.SetInput(coord, port, value, out error))
            {
                SetStatus(error);
                return;
            }
            string after = doc.GetInputValue(coord, port);
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                InputChange change = new InputChange();
                change.Coord = coord;
                change.Port = port;
                change.Before = before;
                change.After = after;
                undoStack.Push(change);
                redoStack.Clear();
            }
            RefreshAfterEdit(coord, port);
            SetStatus(coord + "." + port + " = " + (after.Length > 0 ? after : "—"));
        }

        void ApplyValue(string coord, string port, string value)
        {
            if (doc == null) return;
            string before = doc.GetInputValueOverride(coord, port);
            if (string.Equals(before, value == null ? "" : value.Trim(), StringComparison.Ordinal)) return;
            string error;
            if (!doc.SetValue(coord, port, value, out error))
            {
                SetStatus(error);
                return;
            }
            string after = doc.GetInputValueOverride(coord, port);
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                InputChange change = new InputChange();
                change.Coord = coord;
                change.Port = port;
                change.Before = before;
                change.After = after;
                change.IsValue = true;
                undoStack.Push(change);
                redoStack.Clear();
            }
            RefreshAfterEdit(coord, port);
            SetStatus(coord + "." + port + " значение = " + (after.Length > 0 ? after : "—"));
        }

        void RefreshAfterEdit(string coord, string port)
        {
            diagram.SetDocument(doc, false);
            if (coord.Length > 0) diagram.SelectCoord(coord, port);
            UpdateTitle();
            UpdateStats();
            RefreshSheetList();
            UpdateEditMenus();
            RenderInspector();
        }

        void Undo()
        {
            if (doc == null || undoStack.Count == 0) { SetStatus("Нечего отменять"); return; }
            InputChange c = undoStack.Pop();
            string error;
            bool ok = c.IsValue
                ? doc.SetValue(c.Coord, c.Port, c.Before, out error)
                : doc.SetInput(c.Coord, c.Port, c.Before, out error);
            if (!ok) { SetStatus(error); return; }
            redoStack.Push(c);
            RefreshAfterEdit(c.Coord, c.Port);
            SetStatus("Отменено: " + c.Coord + "." + c.Port);
        }

        void Redo()
        {
            if (doc == null || redoStack.Count == 0) { SetStatus("Нечего повторять"); return; }
            InputChange c = redoStack.Pop();
            string error;
            bool ok = c.IsValue
                ? doc.SetValue(c.Coord, c.Port, c.After, out error)
                : doc.SetInput(c.Coord, c.Port, c.After, out error);
            if (!ok) { SetStatus(error); return; }
            undoStack.Push(c);
            RefreshAfterEdit(c.Coord, c.Port);
            SetStatus("Повторено: " + c.Coord + "." + c.Port);
        }

        void OnSelectionChanged(GnrcNode node, string port)
        {
            selectedNode = node;
            selectedPort = port == null ? "" : port;
            selectedEdge = null;
            selectedDevice = null;
            selectedDevicePort = "";
            RenderInspector();
        }

        void OnEdgeSelected(GnrcEdge edge)
        {
            selectedNode = null;
            selectedPort = "";
            selectedEdge = edge;
            selectedDevice = null;
            selectedDevicePort = "";
            RenderInspector();
        }

        void OnDeviceSelected(AsusimInstanceInfo instance, string port)
        {
            if (instance == null)
            {
                selectedDevice = null;
                selectedDevicePort = "";
                RenderInspector();
                return;
            }
            selectedNode = null;
            selectedPort = "";
            selectedEdge = null;
            selectedDevice = instance;
            selectedDevicePort = port == null ? "" : port;
            RenderInspector();
        }

        AsusimExport LoadLatestAsusim(GnrcDocument document)
        {
            if (document == null) return null;
            string path = AsusimHistory.LatestExchange(document);
            if (path.Length == 0) return null;
            try { return AsusimExport.Load(path); }
            catch { return null; }
        }

        void ReloadAsusimDiagram()
        {
            if (doc == null) return;
            asusimExport = LoadLatestAsusim(doc);
            selectedDevice = null;
            selectedDevicePort = "";
            diagram.SetAsusimExport(asusimExport);
            diagram.SetDocument(doc, false);
            RenderInspector();
        }

        void RenderInspector()
        {
            if (inspector == null) return;
            rebuildingInspector = true;
            try
            {
                inspector.Children.Clear();
                if (selectedEdge != null) { RenderEdgeInspector(selectedEdge); return; }
                if (selectedDevice != null) { RenderDeviceInspector(selectedDevice); return; }
                if (selectedNode == null)
                {
                    AddHint("Выберите блок на схеме.\n\nПротяните связь: нажмите выход → вход.\nПравая кнопка мыши — панорама, короткий правый клик — меню, колесо — масштаб.");
                    return;
                }
                RenderNodeInspector(selectedNode);
            }
            finally
            {
                rebuildingInspector = false;
                UpdateEditMenus();
            }
        }

        void RenderNodeInspector(GnrcNode node)
        {
            TextBlock coord = new TextBlock();
            coord.Text = node.Coord;
            coord.FontSize = 20;
            coord.FontWeight = FontWeights.SemiBold;
            coord.Foreground = new SolidColorBrush(Color.FromRgb(0x26, 0x32, 0x38));
            inspector.Children.Add(coord);

            TextBlock type = new TextBlock();
            type.Text = node.Type;
            type.FontSize = 13;
            type.Margin = new Thickness(0, 2, 0, 0);
            type.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
            inspector.Children.Add(type);

            TextBlock row = new TextBlock();
            row.Text = "Строка " + node.ExcelRow + " · лист " + (node.Sheet.Length > 0 ? node.Sheet : "—");
            row.FontSize = 11;
            row.Margin = new Thickness(0, 4, 0, 8);
            row.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            inspector.Children.Add(row);

            string blockHint = CommandHelp.BlockHint(node);
            if (blockHint.Length > 0)
            {
                Border hintBorder = new Border();
                hintBorder.Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xF7, 0xFB));
                hintBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xC9, 0xDD, 0xEC));
                hintBorder.BorderThickness = new Thickness(1);
                hintBorder.Padding = new Thickness(8, 6, 8, 6);
                hintBorder.Margin = new Thickness(0, 0, 0, 8);
                TextBlock hintText = new TextBlock();
                hintText.Text = blockHint;
                hintText.TextWrapping = TextWrapping.Wrap;
                hintText.FontSize = 11;
                hintText.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x4A, 0x5E));
                hintBorder.Child = hintText;
                inspector.Children.Add(hintBorder);
            }

            StackPanel codeActions = new StackPanel();
            codeActions.Orientation = Orientation.Horizontal;
            codeActions.Margin = new Thickness(0, 0, 0, 8);
            Button codeButton = MakeButton("C#", delegate { ShowBlockCode(node); }, "Показать сгенерированный C# этого блока");
            codeButton.MinWidth = 48;
            codeActions.Children.Add(codeButton);

            Button helpButton = MakeButton("?", delegate { ShowBlockHelp(node); }, "Справка по блоку");
            helpButton.MinWidth = 32;
            codeActions.Children.Add(helpButton);
            inspector.Children.Add(codeActions);

            AddFieldEdit("Координата", node.Coord, new EditTag(node.Coord, "coord", ""),
                "Координата C<лист><блок>. Можно перетащить блок мышью на диаграмме.");
            AddFieldEdit("Имя", node.Name, new EditTag(node.Coord, "name", ""), "Имя экземпляра (колонка C)");

            CheckBox plus = new CheckBox();
            plus.Content = "Включён в генерацию ( + )";
            plus.IsChecked = node.Enabled;
            plus.Margin = new Thickness(0, 2, 0, 10);
            plus.Tag = new EditTag(node.Coord, "plus", "");
            plus.Click += PlusClicked;
            inspector.Children.Add(plus);

            AddSection("Входы");
            foreach (InputPort p in node.Inputs)
                AddInputRow(node, p);

            AddSection("Выходы");
            foreach (OutputPort p in node.Outputs)
            {
                StackPanel block = new StackPanel();
                block.Margin = new Thickness(0, 0, 0, 7);
                AddFieldEdit("Выход " + p.Port, p.Signal, new EditTag(node.Coord, "output", p.Port),
                    "Имя выходного сигнала (колонка E)");

                List<string> consumers = new List<string>();
                foreach (GnrcEdge e in node.OutEdges)
                    if (e.FromPort == p.Port) consumers.Add(e.ToNode.Coord + "." + e.ToPort);
                if (consumers.Count > 0)
                {
                    TextBlock c = new TextBlock();
                    c.Text = "потребители: " + string.Join(", ", consumers.ToArray());
                    c.FontSize = 10.5;
                    c.Margin = new Thickness(0, 0, 0, 4);
                    c.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
                    c.TextWrapping = TextWrapping.Wrap;
                    block.Children.Add(c);
                }
                inspector.Children.Add(block);
            }

            if (node.Params.Count > 0)
            {
                AddSection("Параметры");
                foreach (NameValue p in node.Params)
                {
                    AddFieldEdit("P: " + p.Name, p.Value, new EditTag(node.Coord, "param", p.Name),
                        "Параметр. Пусто — удалить параметр.");
                    AddFieldEdit("P знач. " + p.Name, p.Override, new EditTag(node.Coord, "paramvalue", p.Name),
                        "Значение параметра (колонка I). Приоритетнее значения из колонки D.");
                }
            }
            if (node.State.Count > 0)
            {
                AddSection("Состояние");
                foreach (NameValue s in node.State)
                {
                    AddFieldEdit("S: " + s.Name, s.Value, new EditTag(node.Coord, "param", s.Name),
                        "Начальное состояние. Пусто — удалить.");
                    AddFieldEdit("S знач. " + s.Name, s.Override, new EditTag(node.Coord, "paramvalue", s.Name),
                        "Значение состояния (колонка I). Приоритетнее значения из колонки D.");
                }
            }

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.Margin = new Thickness(0, 16, 0, 0);
            Button delete = MakeButton("Удалить блок", delegate { DeleteBlock(node.Coord); }, "Удалить блок из проекта");
            delete.Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
            actions.Children.Add(delete);
            inspector.Children.Add(actions);
        }

        void AddFieldEdit(string label, string value, EditTag tag, string tooltip)
        {
            StackPanel block = new StackPanel();
            block.Margin = new Thickness(0, 0, 0, 7);
            TextBlock name = new TextBlock();
            name.Text = label;
            name.FontSize = 10.5;
            name.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
            name.Margin = new Thickness(0, 0, 0, 2);
            block.Children.Add(name);

            TextBox edit = new TextBox();
            edit.Text = value;
            edit.Tag = tag;
            edit.FontFamily = new FontFamily("Consolas");
            edit.Height = 26;
            edit.Padding = new Thickness(4, 2, 4, 2);
            edit.VerticalContentAlignment = VerticalAlignment.Center;
            edit.ToolTip = tooltip;
            edit.LostFocus += FieldLostFocus;
            edit.KeyDown += FieldKeyDown;
            block.Children.Add(edit);
            inspector.Children.Add(block);
        }

        void FieldLostFocus(object sender, RoutedEventArgs e)
        {
            if (rebuildingInspector) return;
            TextBox box = sender as TextBox;
            EditTag tag = box == null ? null : box.Tag as EditTag;
            if (tag == null) return;
            ApplyField(tag, box.Text);
        }

        void FieldKeyDown(object sender, KeyEventArgs e)
        {
            TextBox box = sender as TextBox;
            EditTag tag = box == null ? null : box.Tag as EditTag;
            if (tag == null) return;
            if (e.Key == Key.Enter)
            {
                ApplyField(tag, box.Text);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                RenderInspector();
                e.Handled = true;
            }
        }

        void ApplyField(EditTag tag, string value)
        {
            if (doc == null) return;
            string error;
            bool ok = true;
            string refreshCoord = tag.Coord;
            if (tag.Field == "name") ok = doc.SetName(tag.Coord, value, out error);
            else if (tag.Field == "coord")
            {
                ok = doc.SetCoord(tag.Coord, value, out error);
                if (ok) refreshCoord = value.Trim().ToUpperInvariant();
            }
            else if (tag.Field == "output") ok = doc.SetOutput(tag.Coord, tag.Name, value, out error);
            else if (tag.Field == "param") ok = doc.SetParam(tag.Coord, tag.Name, value, out error);
            else if (tag.Field == "paramvalue") ok = doc.SetParamValue(tag.Coord, tag.Name, value, out error);
            else return;
            if (!ok) { SetStatus(error); return; }
            if (tag.Field == "coord")
            {
                currentSheet = refreshCoord.Length >= 3 ? refreshCoord.Substring(1, 2) : currentSheet;
                RefreshSheetList();
                diagram.SetSheetFilter(currentSheet);
            }
            RefreshAfterEdit(refreshCoord, tag.Field == "output" ? tag.Name : "");
            SetStatus("Изменено: " + refreshCoord + " · " + tag.Field);
        }

        void PlusClicked(object sender, RoutedEventArgs e)
        {
            CheckBox box = sender as CheckBox;
            EditTag tag = box == null ? null : box.Tag as EditTag;
            if (tag == null || doc == null) return;
            string error;
            if (!doc.SetPlus(tag.Coord, box.IsChecked == true, out error)) { SetStatus(error); return; }
            RefreshAfterEdit(tag.Coord, "");
        }

        void DeleteSelectedBlock()
        {
            if (selectedNode == null)
            {
                SetStatus("Сначала выберите блок на схеме.");
                return;
            }
            DeleteBlock(selectedNode.Coord);
        }

        void DeleteBlock(string coord)
        {
            if (doc == null) return;
            if (MessageBox.Show(this, "Удалить блок " + coord + "?", "Удаление блока",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            string error;
            if (!doc.DeleteBlock(coord, out error)) { SetStatus(error); return; }
            undoStack.Clear();
            redoStack.Clear();
            selectedNode = null;
            selectedPort = "";
            selectedEdge = null;
            diagram.SetDocument(doc, false);
            RefreshSheetList();
            RenderInspector();
            UpdateTitle();
            UpdateStats();
            SetStatus("Удалён блок " + coord);
        }

        void AddInputRow(GnrcNode node, InputPort p)
        {
            StackPanel block = new StackPanel();
            block.Margin = new Thickness(0, 0, 0, 9);

            Grid line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });

            TextBlock name = new TextBlock();
            name.Text = p.Port;
            name.FontFamily = new FontFamily("Consolas");
            name.FontWeight = FontWeights.SemiBold;
            name.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(name, 0);
            line.Children.Add(name);

            TextBox edit = new TextBox();
            edit.Text = p.DisplayValue;
            edit.Tag = new InputTag(node.Coord, p.Port, false);
            edit.FontFamily = new FontFamily("Consolas");
            edit.Height = 26;
            edit.Padding = new Thickness(4, 2, 4, 2);
            edit.VerticalContentAlignment = VerticalAlignment.Center;
            edit.ToolTip = "Связь (колонка D). @ в начале — инверсия. Пусто — отключить.";
            edit.LostFocus += InputLostFocus;
            edit.KeyDown += InputKeyDown;
            Grid.SetColumn(edit, 1);
            line.Children.Add(edit);

            Button unlink = new Button();
            unlink.Content = "×";
            unlink.Width = 24;
            unlink.Height = 24;
            unlink.Margin = new Thickness(4, 0, 0, 0);
            unlink.ToolTip = "Отключить вход";
            InputTag tag = new InputTag(node.Coord, p.Port, false);
            unlink.Tag = tag;
            unlink.Click += delegate { ApplyInput(tag.Coord, tag.Port, ""); };
            Grid.SetColumn(unlink, 2);
            line.Children.Add(unlink);

            block.Children.Add(line);

            Grid valueLine = new Grid();
            valueLine.Margin = new Thickness(0, 3, 0, 0);
            valueLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            valueLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock valueLabel = new TextBlock();
            valueLabel.Text = "знач.";
            valueLabel.FontSize = 11;
            valueLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            valueLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(valueLabel, 0);
            valueLine.Children.Add(valueLabel);

            TextBox valueEdit = new TextBox();
            valueEdit.Text = p.Value;
            valueEdit.Tag = new InputTag(node.Coord, p.Port, true);
            valueEdit.FontFamily = new FontFamily("Consolas");
            valueEdit.Height = 24;
            valueEdit.Padding = new Thickness(4, 2, 4, 2);
            valueEdit.VerticalContentAlignment = VerticalAlignment.Center;
            valueEdit.ToolTip = "Значение (колонка I). Если задано — используется вместо связи.";
            valueEdit.LostFocus += InputLostFocus;
            valueEdit.KeyDown += InputKeyDown;
            Grid.SetColumn(valueEdit, 1);
            valueLine.Children.Add(valueEdit);

            block.Children.Add(valueLine);

            string source = SourceText(p);
            if (source.Length > 0)
            {
                TextBlock info = new TextBlock();
                info.Text = source;
                info.FontSize = 10.5;
                info.Margin = new Thickness(76, 2, 0, 0);
                info.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
                info.TextWrapping = TextWrapping.Wrap;
                block.Children.Add(info);
            }
            inspector.Children.Add(block);
        }

        static string SourceText(InputPort p)
        {
            string value = p.HasValue ? "значение: " + p.Value + " (приоритет над связью)" : "";
            string link = "";
            if (p.Kind == "empty") link = "не задан";
            else if (p.Kind == "constant") link = "константа";
            else if (p.Kind == "expression") link = "выражение";
            else if (p.Kind == "external") link = "внешний сигнал";
            else if (p.Producers.Count > 0)
            {
                List<string> list = new List<string>();
                foreach (GnrcNode n in p.Producers) list.Add(n.Coord);
                link = (p.Kind == "multiple" ? "несколько источников: " : "источник: ") + string.Join(", ", list.ToArray());
            }
            if (value.Length > 0 && link.Length > 0) return value + " · " + link;
            return value.Length > 0 ? value : link;
        }

        void InputLostFocus(object sender, RoutedEventArgs e)
        {
            if (rebuildingInspector) return;
            TextBox box = sender as TextBox;
            InputTag tag = box == null ? null : box.Tag as InputTag;
            if (tag == null) return;
            if (tag.IsValue) ApplyValue(tag.Coord, tag.Port, box.Text);
            else ApplyInput(tag.Coord, tag.Port, box.Text);
        }

        void InputKeyDown(object sender, KeyEventArgs e)
        {
            TextBox box = sender as TextBox;
            InputTag tag = box == null ? null : box.Tag as InputTag;
            if (tag == null) return;
            if (e.Key == Key.Enter)
            {
                if (tag.IsValue) ApplyValue(tag.Coord, tag.Port, box.Text);
                else ApplyInput(tag.Coord, tag.Port, box.Text);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (doc == null) box.Text = "";
                else box.Text = tag.IsValue
                    ? doc.GetInputValueOverride(tag.Coord, tag.Port)
                    : doc.GetInputValue(tag.Coord, tag.Port);
                e.Handled = true;
            }
        }

        void RenderEdgeInspector(GnrcEdge edge)
        {
            TextBlock title = new TextBlock();
            title.Text = "Связь";
            title.FontSize = 20;
            title.FontWeight = FontWeights.SemiBold;
            inspector.Children.Add(title);

            TextBlock line = new TextBlock();
            line.Text = edge.From + "." + edge.FromPort + "  →  " + edge.To + "." + edge.ToPort;
            line.FontFamily = new FontFamily("Consolas");
            line.FontSize = 13;
            line.Margin = new Thickness(0, 8, 0, 4);
            line.TextWrapping = TextWrapping.Wrap;
            inspector.Children.Add(line);

            TextBlock signal = new TextBlock();
            signal.Text = "сигнал: " + edge.Signal + (edge.Inverted ? "  (инверсия)" : "") + (edge.Multiple ? "  (несколько драйверов)" : "");
            signal.FontSize = 11;
            signal.Margin = new Thickness(0, 0, 0, 14);
            signal.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            signal.TextWrapping = TextWrapping.Wrap;
            inspector.Children.Add(signal);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            Button disconnect = MakeButton("Отключить", delegate
            {
                ApplyInput(edge.To, edge.ToPort, "");
                selectedEdge = null;
                RenderInspector();
            }, "Убрать вход у приёмника");
            buttons.Children.Add(disconnect);
            Button go = MakeButton("К источнику", delegate { diagram.SelectId(edge.From); }, "Показать блок-источник");
            buttons.Children.Add(go);
            inspector.Children.Add(buttons);
        }

        void AddHint(string text)
        {
            TextBlock hint = new TextBlock();
            hint.Text = text;
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            hint.Margin = new Thickness(0, 4, 0, 0);
            inspector.Children.Add(hint);
        }

        void AddSection(string title)
        {
            TextBlock header = new TextBlock();
            header.Text = title;
            header.FontSize = 12;
            header.FontWeight = FontWeights.SemiBold;
            header.Margin = new Thickness(0, 12, 0, 6);
            header.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            inspector.Children.Add(header);
        }

        void AddInfoLine(string text)
        {
            TextBlock line = new TextBlock();
            line.Text = text;
            line.FontFamily = new FontFamily("Consolas");
            line.FontSize = 11.5;
            line.TextWrapping = TextWrapping.Wrap;
            line.Margin = new Thickness(0, 0, 0, 3);
            line.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            inspector.Children.Add(line);
        }

        void RenderDeviceInspector(AsusimInstanceInfo inst)
        {
            TextBlock name = new TextBlock();
            name.Text = inst.Display;
            name.FontSize = 20;
            name.FontWeight = FontWeights.SemiBold;
            name.TextWrapping = TextWrapping.Wrap;
            name.Foreground = new SolidColorBrush(Color.FromRgb(0x26, 0x32, 0x38));
            inspector.Children.Add(name);

            TextBlock template = new TextBlock();
            template.Text = "Устройство АСУСИМ · " + (inst.TemplateName.Length > 0 ? inst.TemplateName : "шаблон не найден");
            template.FontSize = 13;
            template.Margin = new Thickness(0, 2, 0, 0);
            template.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
            inspector.Children.Add(template);

            TextBlock id = new TextBlock();
            id.Text = "Id " + inst.Id + " · портов: входов " + inst.Inputs.Count + ", выходов " + inst.Outputs.Count + ", внешних " + inst.Externals.Count;
            id.FontSize = 11;
            id.Margin = new Thickness(0, 4, 0, 8);
            id.TextWrapping = TextWrapping.Wrap;
            id.Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
            inspector.Children.Add(id);

            AddSection("Связи с проектом");
            List<string> links = asusimExport != null && doc != null
                ? asusimExport.ProjectLinks(doc, inst) : new List<string>();
            if (links.Count == 0)
                AddHint("Прямых связей с блоками проекта не найдено.");
            else
                foreach (string link in links) AddInfoLine(link);

            AddSection("Входы");
            if (inst.Inputs.Count == 0)
                AddHint("нет");
            else
            {
                foreach (string port in inst.Inputs)
                {
                    string value = "";
                    inst.InputMap.TryGetValue(port, out value);
                    AsusimInputExt ext;
                    inst.InputMapExt.TryGetValue(port, out ext);
                    bool unused = string.IsNullOrEmpty(value) || value == "_Не используется";
                    string text;
                    if (ext != null && ext.IsConstant)
                        text = "константа " + ext.Value;
                    else if (unused)
                        text = "не используется";
                    else
                        text = value;
                    AddInfoLine(port + " = " + text);
                }
            }

            AddSection("Выходы");
            if (inst.Outputs.Count == 0)
                AddHint("нет");
            else
                foreach (string port in inst.Outputs)
                    AddInfoLine(port + " → " + inst.Name + "_" + port);

            AddSection("Внешние сигналы и команды");
            if (inst.Externals.Count == 0)
                AddHint("нет");
            else
                foreach (string port in inst.Externals)
                    AddInfoLine(port + " → " + inst.Name + "_" + port);

            AddSection("Шаблон");
            AddValueLine("шаблон", inst.TemplateName);
            AddValueLine("Id шаблона", inst.TemplateId.ToString());
            AddHint("Устройства и шаблоны создаются в АСУСИМ. Здесь только просмотр свойств и связей. Привязки создаются на вкладке «АСУСИМ» окна «Схема» («Создать привязки…»). Квадратик устройства можно перетаскивать по листу.");

            if (selectedDevicePort.Length > 0)
            {
                AddSection("Выбранный порт");
                AddInfoLine(selectedDevicePort);
            }
        }

        void AddValueLine(string name, string value)
        {
            TextBlock line = new TextBlock();
            line.Text = name + (value.Length > 0 ? " = " + value : "");
            line.FontFamily = new FontFamily("Consolas");
            line.FontSize = 11.5;
            line.TextWrapping = TextWrapping.Wrap;
            line.Margin = new Thickness(0, 0, 0, 3);
            line.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            inspector.Children.Add(line);
        }

        void UpdateTitle()
        {
            string name = projectName.Length > 0
                ? projectName
                : (gnrcPath.Length > 0 ? Path.GetFileNameWithoutExtension(gnrcPath) : "GNRC");
            bool dirty = doc != null && doc.HasChanges;
            Title = "GlobalModelConfigurator — " + name + (dirty ? " *" : "");
            UpdateSaveState(dirty);
        }

        void UpdateSaveState(bool dirty)
        {
            if (saveButton != null)
            {
                saveButton.IsEnabled = dirty;
                saveButton.Content = dirty ? "Сохранить *" : "Сохранить";
                saveButton.ToolTip = dirty
                    ? "Есть несохранённые изменения. Записать GNRC.xlsx."
                    : "Изменений нет.";
            }
            if (saveMenu != null) saveMenu.IsEnabled = dirty;
        }

        void UpdateStats()
        {
            if (doc == null) { statsText.Text = ""; return; }
            statsText.Text = "Блоков: " + doc.Nodes.Count + " · связей: " + doc.Edges.Count +
                " · внешних: " + doc.Externals.Count + " · мультидрайверов: " + doc.MultipleDrivers;
        }

        void UpdateEditMenus()
        {
            if (undoMenu != null) undoMenu.IsEnabled = undoStack.Count > 0;
            if (redoMenu != null) redoMenu.IsEnabled = redoStack.Count > 0;
        }

        void SetStatus(string text)
        {
            if (statusText != null) statusText.Text = text;
        }

        void ToggleLive()
        {
            if (liveActive) StopLive(); else StartLive();
        }

        void StartLive()
        {
            if (doc == null)
            {
                SetStatus("Нет открытого проекта.");
                return;
            }
            StopLive();
            liveOverrides.Clear();
            liveValues.Clear();
            try { LiveBridge.ClearCommands(); } catch { }
            liveActive = true;
            if (liveButton != null) liveButton.Content = "Live ●";
            diagram.SetLiveValues(liveValues, new HashSet<string>(StringComparer.Ordinal));
            liveWindow = new LiveWindow(doc);
            liveWindow.Owner = this;
            liveWindow.OverrideChanged += OnLiveOverrideChanged;
            liveWindow.ClearAllRequested += OnLiveClearAll;
            liveWindow.StopRequested += OnLiveStopRequested;
            liveWindow.Show();
            liveTimer = new DispatcherTimer();
            liveTimer.Interval = TimeSpan.FromMilliseconds(150);
            liveTimer.Tick += delegate { LiveTick(); };
            liveTimer.Start();
            LiveTick();
            SetStatus(liveValues.Count > 0
                ? "Live-наладка: данные зонда получены · ручных заданий: " + liveOverrides.Count
                : "Live-наладка: ожидание зонда в " + LiveBridge.StatePath);
        }

        void StopLive()
        {
            if (liveTimer != null)
            {
                liveTimer.Stop();
                liveTimer = null;
            }
            bool wasActive = liveActive;
            liveActive = false;
            if (liveButton != null) liveButton.Content = "Live";
            if (liveWindow != null)
            {
                LiveWindow window = liveWindow;
                liveWindow = null;
                try { window.CloseByApp(); } catch { }
            }
            liveOverrides.Clear();
            try { LiveBridge.ClearCommands(); } catch { }
            liveValues.Clear();
            if (diagram != null) diagram.SetLiveValues(null, null);
            if (wasActive) SetStatus("Live-наладка остановлена");
        }

        void OnLiveStopRequested()
        {
            StopLive();
        }

        void OnLiveOverrideChanged(string name, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                liveOverrides.Remove(name);
            }
            else
            {
                double value;
                if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value))
                {
                    liveOverrides[name] = value;
                }
            }
            LiveBridge.WriteCommands(liveOverrides);
            LiveTick();
        }

        void OnLiveClearAll()
        {
            liveOverrides.Clear();
            LiveBridge.ClearCommands();
            LiveTick();
        }

        void LiveTick()
        {
            if (!liveActive) return;
            Dictionary<string, double> values;
            long ticks;
            string message;
            bool ok = LiveBridge.TryReadState(out values, out ticks, out message);
            HashSet<string> forced = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in liveOverrides.Keys)
                forced.Add("__in[\"" + name + "\"]");
            if (ok) liveValues.Clear();
            if (ok)
            {
                foreach (KeyValuePair<string, double> kv in values) liveValues[kv.Key] = kv.Value;
            }
            diagram.SetLiveValues(liveValues, forced);
            string status = ok
                ? message + " · ручных заданий: " + liveOverrides.Count
                : message + " · " + LiveBridge.StatePath;
            if (liveWindow != null) liveWindow.UpdateState(liveValues, forced, status);
        }

        void ShowUpdates()
        {
            UpdateWindow window = new UpdateWindow();
            window.Owner = this;
            window.ShowDialog();
            if (window.RestartRequested) Close();
        }

        void ShowHelp()
        {
            if (selectedNode != null)
            {
                ShowBlockHelp(selectedNode);
                return;
            }
            HelpWindow window = new HelpWindow(HelpContext.General);
            window.Owner = this;
            window.ShowDialog();
        }

        void ShowBlockHelp(GnrcNode node)
        {
            if (node == null) return;
            HelpWindow window = new HelpWindow("Справка: блок " + node.Coord, CommandHelp.BuildBlockText(node));
            window.Owner = this;
            window.ShowDialog();
        }

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (liveActive) StopLive();
            if (!ConfirmSave()) e.Cancel = true;
        }
    }
}
