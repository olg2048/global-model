using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GnrcStudio
{
    public class ConnectionSchemeWindow : Window
    {
        class SheetChoice
        {
            public string Number = "";
            public string Name = "";
            public int Blocks;
            public override string ToString()
            {
                if (Number.Length == 0) return "Все листы";
                if (Name.Length == 0) return "Лист " + Number;
                return Number + " · " + Name;
            }
        }

        readonly ConnectionSchemeView view;
        readonly TechnologySchemeView technology;
        readonly TestsTableView tests;
        readonly AsusimConnectionsView asusim;
        readonly ScaleTransform scale = new ScaleTransform(1, 1);
        readonly ScaleTransform techScale = new ScaleTransform(1, 1);
        ScrollViewer scroll;
        ScrollViewer techScroll;
        TextBlock status;
        ComboBox sheetBox;
        TabControl tabs;
        TabItem testsTab;
        TabItem asusimTab;
        string projectName;
        string currentSheet = "";
        GnrcDocument document;

        public ConnectionSchemeWindow(GnrcDocument doc, string projectName, string initialSheet)
        {
            this.projectName = projectName;
            document = doc;
            Title = "Схема — " + projectName;
            Width = 1200;
            Height = 800;
            MinWidth = 720;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Brushes.White;

            DockPanel root = new DockPanel();
            Content = root;

            StackPanel tools = new StackPanel();
            tools.Orientation = Orientation.Horizontal;
            tools.Margin = new Thickness(8, 6, 8, 6);

            TextBlock sheetLabel = new TextBlock();
            sheetLabel.Text = "Лист:";
            sheetLabel.VerticalAlignment = VerticalAlignment.Center;
            sheetLabel.Margin = new Thickness(2, 0, 6, 0);
            sheetLabel.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            tools.Children.Add(sheetLabel);

            sheetBox = new ComboBox();
            sheetBox.Width = 200;
            sheetBox.Height = 28;
            sheetBox.Margin = new Thickness(0, 0, 10, 0);
            sheetBox.SelectionChanged += delegate { SelectSheet(); };
            tools.Children.Add(sheetBox);

            tools.Children.Add(MakeButton("Вписать в окно", delegate { Fit(); }, "Показать схему целиком"));
            tools.Children.Add(MakeButton("−", delegate { Zoom(0.8); }, "Отдалить"));
            tools.Children.Add(MakeButton("+", delegate { Zoom(1.25); }, "Приблизить"));
            tools.Children.Add(MakeButton("PNG связей", delegate { ExportPng(); }, "Сохранить схему связей в PNG"));
            tools.Children.Add(MakeButton("Открыть схему…", delegate { OpenTechnology(); }, "Привязать технологическую схему к листу"));
            tools.Children.Add(MakeButton("?", delegate { ShowHelp(); }, "Справка по текущей вкладке"));

            Border bar = new Border();
            bar.Background = Brushes.White;
            bar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.Child = tools;
            DockPanel.SetDock(bar, Dock.Top);
            root.Children.Add(bar);

            status = new TextBlock();
            status.Margin = new Thickness(10, 4, 10, 4);
            status.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            Border statusBar = new Border();
            statusBar.Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF7, 0xFA));
            statusBar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            statusBar.BorderThickness = new Thickness(0, 1, 0, 0);
            statusBar.Child = status;
            DockPanel.SetDock(statusBar, Dock.Bottom);
            root.Children.Add(statusBar);

            view = new ConnectionSchemeView();
            view.HorizontalAlignment = HorizontalAlignment.Left;
            view.VerticalAlignment = VerticalAlignment.Top;
            view.LayoutTransform = scale;

            scroll = new ScrollViewer();
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.CanContentScroll = false;
            scroll.Content = view;
            scroll.HorizontalContentAlignment = HorizontalAlignment.Left;
            scroll.VerticalContentAlignment = VerticalAlignment.Top;

            technology = new TechnologySchemeView();
            technology.HorizontalAlignment = HorizontalAlignment.Left;
            technology.VerticalAlignment = VerticalAlignment.Top;
            technology.LayoutTransform = techScale;

            techScroll = new ScrollViewer();
            techScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            techScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            techScroll.CanContentScroll = false;
            techScroll.Content = technology;
            techScroll.HorizontalContentAlignment = HorizontalAlignment.Left;
            techScroll.VerticalContentAlignment = VerticalAlignment.Top;

            tests = new TestsTableView();
            asusim = new AsusimConnectionsView();

            tabs = new TabControl();
            TabItem connectionsTab = new TabItem();
            connectionsTab.Header = "Связи";
            connectionsTab.Content = scroll;
            TabItem technologyTab = new TabItem();
            technologyTab.Header = "Технология";
            technologyTab.Content = techScroll;
            testsTab = new TabItem();
            testsTab.Header = "Испытания";
            testsTab.Content = tests;
            asusimTab = new TabItem();
            asusimTab.Header = "АСУСИМ";
            asusimTab.Content = asusim;
            tabs.Items.Add(connectionsTab);
            tabs.Items.Add(technologyTab);
            tabs.Items.Add(testsTab);
            tabs.Items.Add(asusimTab);
            tabs.SelectionChanged += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    OnTabChanged();
                    Fit();
                }), DispatcherPriority.Loaded);
            };
            root.Children.Add(tabs);

            tests.SetProject(document, projectName);
            asusim.SetProject(document, projectName);
            FillSheets(initialSheet);
            Loaded += delegate { Fit(); };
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
            HelpContext context = HelpContext.Schemes;
            if (testsTab != null && tabs != null && tabs.SelectedItem == testsTab)
                context = HelpContext.Tests;
            else if (asusimTab != null && tabs != null && tabs.SelectedItem == asusimTab)
                context = HelpContext.Asusim;
            HelpWindow window = new HelpWindow(context);
            window.Owner = this;
            window.ShowDialog();
        }

        public void LoadAsusimExport(string path)
        {
            if (tabs != null) tabs.SelectedIndex = 3;
            if (asusim != null) asusim.ImportFile(path);
            OnTabChanged();
            if (asusim != null && asusim.LastError.Length > 0)
                MessageBox.Show(this, asusim.LastError, "Импорт АСУСИМ", MessageBoxButton.OK, MessageBoxImage.Error);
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

        void FillSheets(string initialSheet)
        {
            List<SheetChoice> choices = new List<SheetChoice>();
            if (document != null)
            {
                foreach (SheetInfo info in document.Sheets.Items)
                {
                    SheetChoice c = new SheetChoice();
                    c.Number = info.Number;
                    c.Name = info.Name;
                    choices.Add(c);
                }
                foreach (GnrcNode n in document.Nodes)
                {
                    if (string.IsNullOrEmpty(n.Sheet)) continue;
                    bool found = false;
                    foreach (SheetChoice c in choices)
                        if (c.Number == n.Sheet) { found = true; break; }
                    if (!found)
                    {
                        SheetChoice c = new SheetChoice();
                        c.Number = n.Sheet;
                        c.Name = document.Sheets.NameOf(n.Sheet);
                        choices.Add(c);
                    }
                }
                foreach (SheetChoice c in choices) c.Blocks = 0;
                foreach (GnrcNode n in document.Nodes)
                {
                    if (!n.Enabled) continue;
                    foreach (SheetChoice c in choices)
                        if (c.Number == n.Sheet) { c.Blocks++; break; }
                }
            }
            if (choices.Count == 0)
            {
                SheetChoice all = new SheetChoice();
                choices.Add(all);
            }
            foreach (SheetChoice c in choices) sheetBox.Items.Add(c);
            int index = -1;
            if (!string.IsNullOrEmpty(initialSheet))
            {
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].Number == initialSheet && choices[i].Blocks > 0) { index = i; break; }
            }
            if (index < 0)
            {
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].Blocks > 0) { index = i; break; }
            }
            if (index < 0) index = 0;
            currentSheet = choices[index].Number;
            sheetBox.SelectedIndex = index;
            ApplySheet();
        }

        void SelectSheet()
        {
            SheetChoice choice = sheetBox.SelectedItem as SheetChoice;
            if (choice == null) return;
            currentSheet = choice.Number;
            ApplySheet();
        }

        void ApplySheet()
        {
            view.SetDocument(document, projectName, currentSheet);
            technology.SetSheet(document, projectName, currentSheet);
            OnTabChanged();
            Fit();
        }

        void OnTabChanged()
        {
            if (status == null) return;
            string sheetText = currentSheet.Length == 0 ? "все" : currentSheet;
            if (tabs != null && tabs.SelectedIndex == 3)
            {
                status.Text = "Лист " + sheetText + " · " + asusim.StatusText;
            }
            else if (tabs != null && tabs.SelectedIndex == 2)
            {
                status.Text = "Лист " + sheetText + " · " + tests.StatusText;
            }
            else if (tabs != null && tabs.SelectedIndex == 1)
            {
                status.Text = "Лист " + sheetText + " · " + technology.StatusText;
            }
            else
            {
                status.Text = "Лист " + sheetText + " · блоков " + view.NodeCount + " · связей " + view.EdgeCount;
            }
        }

        void Fit()
        {
            if (tabs == null) return;
            if (tabs.SelectedIndex == 1) { FitTechnology(); return; }
            if (tabs.SelectedIndex >= 2) return;
            if (view == null || scroll == null) return;
            double vw = scroll.ViewportWidth;
            double vh = scroll.ViewportHeight;
            if (vw <= 0) vw = scroll.ActualWidth;
            if (vh <= 0) vh = scroll.ActualHeight;
            if (vw <= 0 || vh <= 0) return;

            double sx = (vw - 24) / Math.Max(1, view.ExtentWidth);
            double sy = (vh - 24) / Math.Max(1, view.ExtentHeight);
            double s = Math.Min(sx, sy);
            if (s > 1.0) s = 1.0;
            if (s < 0.15) s = 0.15;
            scale.ScaleX = s;
            scale.ScaleY = s;
            scroll.ScrollToHorizontalOffset(0);
            scroll.ScrollToVerticalOffset(0);
        }

        void FitTechnology()
        {
            if (technology == null || techScroll == null) return;
            double vw = techScroll.ViewportWidth;
            double vh = techScroll.ViewportHeight;
            if (vw <= 0) vw = techScroll.ActualWidth;
            if (vh <= 0) vh = techScroll.ActualHeight;
            if (vw <= 0 || vh <= 0) return;
            technology.Fit(vw, vh, techScale);
            techScroll.ScrollToHorizontalOffset(0);
            techScroll.ScrollToVerticalOffset(0);
        }

        void Zoom(double factor)
        {
            if (tabs != null && tabs.SelectedIndex >= 2) return;
            if (tabs != null && tabs.SelectedIndex == 1)
            {
                double ts = techScale.ScaleX * factor;
                if (ts < 0.15) ts = 0.15;
                if (ts > 4.0) ts = 4.0;
                techScale.ScaleX = ts;
                techScale.ScaleY = ts;
                return;
            }
            double s = scale.ScaleX * factor;
            if (s < 0.15) s = 0.15;
            if (s > 4.0) s = 4.0;
            scale.ScaleX = s;
            scale.ScaleY = s;
        }

        void ExportPng()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "Сохранить схему связей";
            dlg.Filter = "PNG (*.png)|*.png";
            dlg.DefaultExt = ".png";
            dlg.AddExtension = true;
            dlg.FileName = "Схема_связей_" + SafeName(projectName) + "_" + SafeName(currentSheet) + ".png";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                view.ExportPng(dlg.FileName, 2.0);
                status.Text = "Сохранено: " + dlg.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Схема связей", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void OpenTechnology()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Технологическая схема листа " + (currentSheet.Length == 0 ? "все" : currentSheet);
            dlg.Filter = "Изображения (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Все файлы (*.*)|*.*";
            if (dlg.ShowDialog(this) != true) return;
            technology.SetImage(dlg.FileName);
            technology.SaveMapping(document, currentSheet, dlg.FileName);
            tabs.SelectedIndex = 1;
            Fit();
        }

        static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "GNRC";
            char[] bad = Path.GetInvalidFileNameChars();
            string result = name;
            foreach (char c in bad) result = result.Replace(c, '_');
            return result;
        }
    }

    // Read-only raster view of the technology scheme for the selected sheet.
    public class TechnologySchemeView : Grid
    {
        readonly Image image = new Image();
        readonly TextBlock hint = new TextBlock();

        public string StatusText = "";
        public string CurrentPath = "";

        public TechnologySchemeView()
        {
            image.Stretch = Stretch.None;
            image.HorizontalAlignment = HorizontalAlignment.Left;
            image.VerticalAlignment = VerticalAlignment.Top;
            Children.Add(image);

            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(24);
            hint.FontSize = 13;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x5D, 0x6D, 0x7C));
            hint.Visibility = Visibility.Collapsed;
            Children.Add(hint);
        }

        public double ExtentWidth { get { return image.Source == null ? 0 : image.Width; } }
        public double ExtentHeight { get { return image.Source == null ? 0 : image.Height; } }

        public void SetSheet(GnrcDocument doc, string projectName, string sheet)
        {
            string path = FindImage(doc, sheet);
            if (path.Length == 0)
            {
                ShowHint("Технологическая схема для листа " + (sheet.Length == 0 ? "все" : sheet) +
                    " не найдена. Положите файл «Технологическая_схема.png» рядом с книгой проекта " +
                    "или нажмите «Открыть схему…».");
                return;
            }
            SetImage(path);
        }

        public void SetImage(string path)
        {
            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                image.Source = bitmap;
                image.Width = bitmap.Width;
                image.Height = bitmap.Height;
                image.Visibility = Visibility.Visible;
                hint.Visibility = Visibility.Collapsed;
                CurrentPath = path;
                StatusText = "технологическая схема: " + Path.GetFileName(path);
            }
            catch (Exception ex)
            {
                ShowHint("Не удалось открыть схему: " + ex.Message);
            }
        }

        public void ShowHint(string text)
        {
            image.Source = null;
            image.Visibility = Visibility.Collapsed;
            hint.Text = text;
            hint.Visibility = Visibility.Visible;
            CurrentPath = "";
            StatusText = "технологическая схема не найдена";
        }

        public void Fit(double viewportWidth, double viewportHeight, ScaleTransform scale)
        {
            if (ExtentWidth <= 0 || ExtentHeight <= 0) return;
            double sx = (viewportWidth - 24) / ExtentWidth;
            double sy = (viewportHeight - 24) / ExtentHeight;
            double s = Math.Min(sx, sy);
            if (s > 1.0) s = 1.0;
            if (s < 0.1) s = 0.1;
            scale.ScaleX = s;
            scale.ScaleY = s;
        }

        public void SaveMapping(GnrcDocument doc, string sheet, string path)
        {
            if (doc == null || string.IsNullOrEmpty(doc.GnrcPath)) return;
            try
            {
                string folder = Path.GetDirectoryName(doc.GnrcPath);
                string relative = path;
                if (!string.IsNullOrEmpty(folder) &&
                    path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    relative = path.Substring(folder.Length + 1);
                string map = Path.ChangeExtension(doc.GnrcPath, ".technology.txt");
                List<string> lines = new List<string>();
                if (File.Exists(map)) lines.AddRange(File.ReadAllLines(map));
                bool replaced = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    string[] parts = lines[i].Split('\t');
                    if (parts.Length >= 1 && parts[0] == sheet)
                    {
                        lines[i] = sheet + "\t" + relative;
                        replaced = true;
                        break;
                    }
                }
                if (!replaced) lines.Add(sheet + "\t" + relative);
                File.WriteAllLines(map, lines.ToArray(), new System.Text.UTF8Encoding(true));
            }
            catch
            {
            }
        }

        static string FindImage(GnrcDocument doc, string sheet)
        {
            if (doc == null || string.IsNullOrEmpty(doc.GnrcPath)) return "";
            string folder = Path.GetDirectoryName(doc.GnrcPath);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return "";
            string baseName = Path.GetFileNameWithoutExtension(doc.GnrcPath);

            string map = Path.ChangeExtension(doc.GnrcPath, ".technology.txt");
            if (File.Exists(map))
            {
                foreach (string line in File.ReadAllLines(map))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2 || parts[0] != sheet) continue;
                    string candidate = parts[1];
                    if (!Path.IsPathRooted(candidate)) candidate = Path.Combine(folder, candidate);
                    if (File.Exists(candidate)) return candidate;
                }
            }

            List<string> bases = new List<string>();
            if (!string.IsNullOrEmpty(sheet))
            {
                bases.Add(baseName + "." + sheet + ".technology");
                bases.Add("Технологическая_схема_" + sheet);
                bases.Add("Технологическая_схема" + sheet);
            }
            bases.Add("Технологическая_схема");
            bases.Add(baseName + ".technology");
            foreach (string bas in bases)
            {
                string found = FindWithExtensions(folder, bas);
                if (found.Length > 0) return found;
            }
            return "";
        }

        static string FindWithExtensions(string folder, string baseName)
        {
            string[] extensions = new string[] { ".png", ".jpg", ".jpeg" };
            foreach (string ext in extensions)
            {
                string path = Path.Combine(folder, baseName + ext);
                if (File.Exists(path)) return path;
            }
            return "";
        }
    }

    // Draws a layered block-and-signal scheme.
    public class ConnectionSchemeView : FrameworkElement
    {
        class Terminal
        {
            public Rect Rect;
            public string Label = "";
        }

        class SchemeEdge
        {
            public Point Start;
            public Point End;
            public string Label = "";
            public bool Inverted;
            public bool Multiple;
            public bool ShowLabel = true;
        }

        const double NodeW = 220;
        const double NodeH = 110;
        const double GapX = 110;
        const double GapY = 60;
        const double SchemeMargin = 60;
        const double TitleH = 110;
        const double LegendH = 60;
        const double TerminalW = 150;

        static readonly Brush EdgeBrush = new SolidColorBrush(Color.FromRgb(0x5B, 0x7C, 0x99));
        static readonly Brush EdgeInverted = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
        static readonly Brush EdgeMultiple = new SolidColorBrush(Color.FromRgb(0xE6, 0x7E, 0x22));
        static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x33));
        static readonly Brush MutedBrush = new SolidColorBrush(Color.FromRgb(0x5D, 0x6D, 0x7C));
        static readonly Brush NodeBlue = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2));
        static readonly Brush NodeGreen = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x4F));
        static readonly Brush NodePurple = new SolidColorBrush(Color.FromRgb(0x7A, 0x4E, 0xA3));
        static readonly Brush NodeGray = new SolidColorBrush(Color.FromRgb(0x6B, 0x7A, 0x88));

        GnrcDocument doc;
        string projectName = "GNRC";
        readonly Dictionary<GnrcNode, Rect> rects = new Dictionary<GnrcNode, Rect>();
        readonly List<SchemeEdge> edges = new List<SchemeEdge>();
        readonly List<Terminal> terminals = new List<Terminal>();
        double extentW = 480;
        double extentH = 240;
        string sheetFilter = "";

        public double ExtentWidth { get { return extentW; } }
        public double ExtentHeight { get { return extentH; } }
        public int NodeCount { get { return rects.Count; } }
        public int EdgeCount { get { return edges.Count; } }

        public void SetDocument(GnrcDocument document, string name, string sheet)
        {
            doc = document;
            projectName = string.IsNullOrEmpty(name) ? "GNRC" : name;
            sheetFilter = sheet == null ? "" : sheet;
            BuildLayout();
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(extentW, extentH);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            return new Size(extentW, extentH);
        }

        void BuildLayout()
        {
            rects.Clear();
            edges.Clear();
            terminals.Clear();
            extentW = 520;
            extentH = 260;

            if (doc == null || doc.Nodes.Count == 0) return;

            List<GnrcNode> nodes = new List<GnrcNode>();
            foreach (GnrcNode n in doc.Nodes)
                if (n.Enabled && (sheetFilter.Length == 0 || n.Sheet == sheetFilter)) nodes.Add(n);
            if (nodes.Count == 0 && sheetFilter.Length == 0) nodes.AddRange(doc.Nodes);

            bool usePositions = true;
            foreach (GnrcNode n in nodes)
            {
                if (!n.HasPosition) { usePositions = false; break; }
            }

            HashSet<GnrcNode> set = new HashSet<GnrcNode>(nodes);
            Dictionary<GnrcNode, int> indeg = new Dictionary<GnrcNode, int>();
            Dictionary<GnrcNode, List<GnrcEdge>> outEdges = new Dictionary<GnrcNode, List<GnrcEdge>>();
            foreach (GnrcNode n in nodes)
            {
                indeg[n] = 0;
                outEdges[n] = new List<GnrcEdge>();
            }
            foreach (GnrcEdge e in doc.Edges)
            {
                if (e.FromNode == null || e.ToNode == null) continue;
                if (!set.Contains(e.FromNode) || !set.Contains(e.ToNode)) continue;
                if (e.FromNode == e.ToNode) continue;
                outEdges[e.FromNode].Add(e);
                indeg[e.ToNode] = indeg[e.ToNode] + 1;
            }

            Dictionary<GnrcNode, int> layers = new Dictionary<GnrcNode, int>();
            HashSet<GnrcNode> done = new HashSet<GnrcNode>();
            Queue<GnrcNode> queue = new Queue<GnrcNode>();
            foreach (GnrcNode n in nodes)
            {
                layers[n] = 0;
                if (indeg[n] == 0) queue.Enqueue(n);
            }

            while (queue.Count > 0)
            {
                GnrcNode n = queue.Dequeue();
                done.Add(n);
                int layer = layers[n];
                foreach (GnrcEdge e in outEdges[n])
                {
                    if (layers[e.ToNode] < layer + 1) layers[e.ToNode] = layer + 1;
                    indeg[e.ToNode] = indeg[e.ToNode] - 1;
                    if (indeg[e.ToNode] == 0) queue.Enqueue(e.ToNode);
                }
            }

            int maxLayer = 0;
            foreach (GnrcNode n in nodes) if (layers[n] > maxLayer) maxLayer = layers[n];

            // Cycles and isolated leftovers: put them after the processed layers.
            foreach (GnrcNode n in nodes)
            {
                if (done.Contains(n)) continue;
                int layer = maxLayer + 1;
                foreach (GnrcEdge e in doc.Edges)
                {
                    if (e.ToNode == n && e.FromNode != null && done.Contains(e.FromNode))
                    {
                        int candidate = layers[e.FromNode] + 1;
                        if (candidate > layer) layer = candidate;
                    }
                }
                layers[n] = layer;
                if (layer > maxLayer) maxLayer = layer;
            }

            Dictionary<int, List<GnrcNode>> columns = new Dictionary<int, List<GnrcNode>>();
            for (int i = 0; i <= maxLayer; i++) columns[i] = new List<GnrcNode>();
            foreach (GnrcNode n in nodes) columns[layers[n]].Add(n);

            Dictionary<GnrcNode, List<GnrcNode>> preds = new Dictionary<GnrcNode, List<GnrcNode>>();
            foreach (GnrcNode n in nodes) preds[n] = new List<GnrcNode>();
            foreach (GnrcEdge e in doc.Edges)
            {
                if (e.FromNode == null || e.ToNode == null) continue;
                if (!set.Contains(e.FromNode) || !set.Contains(e.ToNode)) continue;
                if (e.FromNode == e.ToNode) continue;
                preds[e.ToNode].Add(e.FromNode);
            }

            for (int i = 0; i <= maxLayer; i++)
            {
                columns[i].Sort(delegate(GnrcNode a, GnrcNode b)
                {
                    int ya = a.HasPosition ? a.PosY : 0;
                    int yb = b.HasPosition ? b.PosY : 0;
                    if (ya != yb) return ya.CompareTo(yb);
                    return string.CompareOrdinal(a.Coord, b.Coord);
                });
            }
            OrderColumns(columns, layers, maxLayer, preds);

            int maxCount = 0;
            for (int i = 0; i <= maxLayer; i++)
                if (columns[i].Count > maxCount) maxCount = columns[i].Count;

            double maxHeight = maxCount * NodeH + Math.Max(0, maxCount - 1) * GapY;
            double left = SchemeMargin + TerminalW + 40;

            for (int layer = 0; layer <= maxLayer; layer++)
            {
                List<GnrcNode> column = columns[layer];
                double colHeight = column.Count * NodeH + Math.Max(0, column.Count - 1) * GapY;
                double x = left + layer * (NodeW + GapX);
                double y0 = TitleH + (maxHeight - colHeight) / 2.0;
                for (int i = 0; i < column.Count; i++)
                {
                    Rect r = new Rect(x, y0 + i * (NodeH + GapY), NodeW, NodeH);
                    rects[column[i]] = r;
                }
            }

            // If the project has its own X/Y layout, keep the author's columns
            // and rows: this is the layout seen in the FB diagram and the example.
            if (usePositions)
            {
                rects.Clear();
                List<int> xs = new List<int>();
                List<int> ys = new List<int>();
                foreach (GnrcNode n in nodes)
                {
                    if (!xs.Contains(n.PosX)) xs.Add(n.PosX);
                    if (!ys.Contains(n.PosY)) ys.Add(n.PosY);
                }
                xs.Sort();
                ys.Sort();
                foreach (GnrcNode n in nodes)
                {
                    int column = xs.IndexOf(n.PosX);
                    int row = ys.IndexOf(n.PosY);
                    rects[n] = new Rect(left + column * (NodeW + GapX),
                        TitleH + row * (NodeH + GapY), NodeW, NodeH);
                }
                maxLayer = xs.Count - 1;
                maxHeight = ys.Count * NodeH + Math.Max(0, ys.Count - 1) * GapY;
            }

            foreach (GnrcEdge e in doc.Edges)
            {
                if (e.FromNode == null || e.ToNode == null) continue;
                if (!rects.ContainsKey(e.FromNode) || !rects.ContainsKey(e.ToNode)) continue;
                Rect from = rects[e.FromNode];
                Rect to = rects[e.ToNode];
                SchemeEdge se = new SchemeEdge();
                se.Start = new Point(from.Right, from.Top + from.Height / 2.0);
                se.End = new Point(to.Left, to.Top + to.Height / 2.0);
                se.Label = e.Signal;
                se.Inverted = e.Inverted;
                se.Multiple = e.Multiple;
                edges.Add(se);
            }

            List<ExternalSignal> externalList = new List<ExternalSignal>();
            Dictionary<ExternalSignal, double> desired = new Dictionary<ExternalSignal, double>();
            foreach (ExternalSignal ext in doc.Externals)
            {
                List<GnrcNode> consumers = new List<GnrcNode>();
                foreach (GnrcNode n in ext.ConsumerNodes) if (rects.ContainsKey(n)) consumers.Add(n);
                if (consumers.Count == 0) continue;
                double sum = 0;
                foreach (GnrcNode n in consumers) sum += rects[n].Top + rects[n].Height / 2.0;
                desired[ext] = sum / consumers.Count - 22;
                externalList.Add(ext);
            }
            externalList.Sort(delegate(ExternalSignal a, ExternalSignal b)
            {
                return desired[a].CompareTo(desired[b]);
            });

            double terminalY = TitleH + 8;
            double maxTerminalBottom = terminalY;
            foreach (ExternalSignal ext in externalList)
            {
                if (desired[ext] > terminalY) terminalY = desired[ext];
                Rect tr = new Rect(SchemeMargin, terminalY, TerminalW, 44);
                Terminal t = new Terminal();
                t.Rect = tr;
                t.Label = ext.Signal;
                terminals.Add(t);
                foreach (GnrcNode n in ext.ConsumerNodes)
                {
                    if (!rects.ContainsKey(n)) continue;
                    Rect nr = rects[n];
                    SchemeEdge se = new SchemeEdge();
                    se.Start = new Point(tr.Right, tr.Top + tr.Height / 2.0);
                    se.End = new Point(nr.Left, nr.Top + nr.Height / 2.0);
                    se.Label = ext.Signal;
                    se.ShowLabel = false;
                    edges.Add(se);
                }
                terminalY += 58;
                if (tr.Bottom > maxTerminalBottom) maxTerminalBottom = tr.Bottom;
            }

            extentW = left + maxLayer * (NodeW + GapX) + NodeW + SchemeMargin;
            extentH = Math.Max(TitleH + maxHeight + LegendH + SchemeMargin,
                maxTerminalBottom + LegendH + SchemeMargin);
            if (extentW < 520) extentW = 520;
            if (extentH < 260) extentH = 260;
        }

        static void OrderColumns(Dictionary<int, List<GnrcNode>> columns, Dictionary<GnrcNode, int> layers,
            int maxLayer, Dictionary<GnrcNode, List<GnrcNode>> preds)
        {
            for (int pass = 0; pass < 4; pass++)
                for (int layer = 1; layer <= maxLayer; layer++)
                    ReorderColumn(columns, layers, layer, preds);
        }

        static void ReorderColumn(Dictionary<int, List<GnrcNode>> columns, Dictionary<GnrcNode, int> layers,
            int layer, Dictionary<GnrcNode, List<GnrcNode>> links)
        {
            List<GnrcNode> column = columns[layer];
            if (column.Count < 2) return;
            Dictionary<GnrcNode, double> key = new Dictionary<GnrcNode, double>();
            Dictionary<GnrcNode, int> first = new Dictionary<GnrcNode, int>();
            for (int i = 0; i < column.Count; i++)
            {
                GnrcNode node = column[i];
                double sum = 0;
                int count = 0;
                int min = int.MaxValue;
                foreach (GnrcNode other in links[node])
                {
                    int otherLayer;
                    if (!layers.TryGetValue(other, out otherLayer)) continue;
                    if (otherLayer == layer) continue;
                    List<GnrcNode> otherColumn = columns[otherLayer];
                    int index = otherColumn.IndexOf(other);
                    if (index < 0) continue;
                    sum += index;
                    count++;
                    if (index < min) min = index;
                }
                key[node] = count > 0 ? sum / count : i;
                first[node] = count > 0 ? min : i;
            }
            column.Sort(delegate(GnrcNode a, GnrcNode b)
            {
                int result = key[a].CompareTo(key[b]);
                if (result != 0) return result;
                result = first[a].CompareTo(first[b]);
                if (result != 0) return result;
                return string.CompareOrdinal(a.Coord, b.Coord);
            });
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, Math.Max(ActualWidth, extentW), Math.Max(ActualHeight, extentH)));

            DrawText(dc, projectName + " — схема связей", SchemeMargin, 22, 20, true, TextBrush);
            DrawText(dc, "Лист: " + (sheetFilter.Length == 0 ? "все" : sheetFilter) + " · блоков " + rects.Count +
                " · связей " + edges.Count + " · внешних " + terminals.Count,
                SchemeMargin, 54, 11, false, MutedBrush);

            if (doc == null || rects.Count == 0)
            {
                string empty = sheetFilter.Length == 0
                    ? "В проекте нет блоков для построения схемы."
                    : "На листе " + sheetFilter + " нет блоков для построения схемы.";
                DrawText(dc, empty, SchemeMargin, TitleH, 13, false, MutedBrush);
                DrawLegend(dc);
                return;
            }

            foreach (Terminal t in terminals) DrawTerminal(dc, t);
            foreach (SchemeEdge e in edges) DrawEdge(dc, e);
            foreach (KeyValuePair<GnrcNode, Rect> kv in rects) DrawNode(dc, kv.Key, kv.Value);
            DrawLegend(dc);
        }

        void DrawEdge(DrawingContext dc, SchemeEdge e)
        {
            List<Point> points = new List<Point>();
            points.Add(e.Start);
            if (e.End.X > e.Start.X + 24)
            {
                double mid = (e.Start.X + e.End.X) / 2.0;
                points.Add(new Point(mid, e.Start.Y));
                points.Add(new Point(mid, e.End.Y));
            }
            else
            {
                double mid = Math.Max(e.Start.X, e.End.X) + 50;
                points.Add(new Point(mid, e.Start.Y));
                points.Add(new Point(mid, e.End.Y));
            }
            points.Add(e.End);

            Brush brush = e.Multiple ? EdgeMultiple : (e.Inverted ? EdgeInverted : EdgeBrush);
            Pen pen = new Pen(brush, e.Multiple ? 2.0 : 1.4);
            StreamGeometry geometry = new StreamGeometry();
            using (StreamGeometryContext ctx = geometry.Open())
            {
                ctx.BeginFigure(points[0], false, false);
                ctx.PolyLineTo(points.GetRange(1, points.Count - 1), true, false);
            }
            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);

            if (e.ShowLabel && !string.IsNullOrEmpty(e.Label))
            {
                string label = e.Label + (e.Inverted ? "  @" : "") + (e.Multiple ? "  ×" : "");
                double lx;
                double ly;
                if (points[1].X == points[2].X)
                {
                    lx = points[1].X + 5;
                    ly = (points[1].Y + points[2].Y) / 2.0 - 8;
                }
                else
                {
                    lx = points[0].X + 8;
                    ly = points[0].Y - 15;
                }
                FormattedText ft = MakeText(label, 9, false, brush);
                dc.DrawRectangle(Brushes.White, null, new Rect(lx - 2, ly - 1, ft.Width + 4, ft.Height + 2));
                dc.DrawText(ft, new Point(lx, ly));
            }
        }

        void DrawNode(DrawingContext dc, GnrcNode n, Rect r)
        {
            Brush accent = NodeBrush(n.Type);
            dc.DrawRoundedRectangle(Brushes.White, new Pen(accent, 2.0), r, 8, 8);
            dc.DrawRectangle(accent, null, new Rect(r.Left, r.Top + 8, 6, r.Height - 16));

            dc.PushClip(new RectangleGeometry(new Rect(r.Left + 14, r.Top + 2, r.Width - 22, r.Height - 4)));
            string title = string.IsNullOrEmpty(n.Name) ? n.Coord : n.Name;
            DrawText(dc, title, r.Left + 18, r.Top + 12, 13, true, TextBrush);
            string sub = n.Type;
            if (!string.IsNullOrEmpty(n.Coord)) sub = sub + " · " + n.Coord;
            DrawText(dc, sub, r.Left + 18, r.Top + 38, 10, false, MutedBrush);
            if (!string.IsNullOrEmpty(n.Sheet))
                DrawText(dc, "лист " + n.Sheet, r.Left + 18, r.Top + 58, 10, false, MutedBrush);
            dc.Pop();
        }

        void DrawTerminal(DrawingContext dc, Terminal t)
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xF4, 0xF7, 0xFA)), new Pen(NodeGray, 1.2), t.Rect, 6, 6);
            dc.PushClip(new RectangleGeometry(t.Rect));
            DrawText(dc, string.IsNullOrEmpty(t.Label) ? "вход" : t.Label, t.Rect.Left + 8, t.Rect.Top + 13, 10, false, TextBrush);
            dc.Pop();
        }

        void DrawLegend(DrawingContext dc)
        {
            double y = extentH - 30;
            double x = SchemeMargin;
            DrawLegendItem(dc, ref x, y, EdgeBrush, "связь");
            DrawLegendItem(dc, ref x, y, EdgeInverted, "инверсия @");
            DrawLegendItem(dc, ref x, y, EdgeMultiple, "несколько источников");
        }

        void DrawLegendItem(DrawingContext dc, ref double x, double y, Brush brush, string label)
        {
            dc.DrawLine(new Pen(brush, 2.0), new Point(x, y + 7), new Point(x + 26, y + 7));
            FormattedText ft = MakeText(label, 10, false, MutedBrush);
            dc.DrawText(ft, new Point(x + 32, y));
            x += 32 + ft.Width + 28;
        }

        static Brush NodeBrush(string type)
        {
            string t = type == null ? "" : type.ToUpperInvariant();
            if (t == "AI") return NodeBlue;
            if (t == "VALVE" || t == "PUMP" || t == "PUMP1") return NodeGreen;
            if (t == "PRESS_DYN" || t == "LOCKED" || t == "FOLLOW") return NodePurple;
            return NodeGray;
        }

        static void DrawText(DrawingContext dc, string text, double x, double y, double size, bool bold, Brush brush)
        {
            FormattedText ft = MakeText(text, size, bold, brush);
            dc.DrawText(ft, new Point(x, y));
        }

        static FormattedText MakeText(string text, double size, bool bold, Brush brush)
        {
            Typeface typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            return new FormattedText(text == null ? "" : text, CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, size, brush);
        }

        public void ExportPng(string path, double scale)
        {
            ConnectionSchemeView export = new ConnectionSchemeView();
            export.SetDocument(doc, projectName, sheetFilter);
            Size size = new Size(export.ExtentWidth, export.ExtentHeight);
            export.Measure(size);
            export.Arrange(new Rect(0, 0, size.Width, size.Height));
            export.UpdateLayout();

            int pixelW = (int)Math.Ceiling(size.Width * scale);
            int pixelH = (int)Math.Ceiling(size.Height * scale);
            if (pixelW < 1) pixelW = 1;
            if (pixelH < 1) pixelH = 1;
            RenderTargetBitmap bitmap = new RenderTargetBitmap(pixelW, pixelH, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
            bitmap.Render(export);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
            {
                encoder.Save(stream);
            }
        }
    }
}
