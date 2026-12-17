using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KtsRunner
{
    public class MainWindow : Window
    {
        TextBox modelBox;
        TextBox ktsBox;
        TextBox journalBox;
        TextBlock statusText;
        TextBlock resultText;
        TextBlock reminderText;
        ListView ktsList;
        Button startButton;
        Button stopButton;
        Button commandButton;
        Button traceButton;
        Button journalButton;

        KtsDocument document;
        KtsCompiledModel compiledModel;
        string compiledPath = "";
        DateTime compiledTime;
        long compiledLength = -1;
        bool running;
        volatile bool stopRequested;
        List<KtsTraceEntry> lastTrace;
        string lastKtsPath = "";
        string lastJournalPath = "";
        KtsExternalState externalState;
        KtsRow waitingForCommands;
        KtsDeviceSet currentDevices;

        public MainWindow(string[] args)
        {
            Title = "KTsRunner — автономная проверка FB-проекта";
            Width = 1120;
            Height = 760;
            MinWidth = 760;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            BuildUi();

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--model" && i + 1 < args.Length) modelBox.Text = args[++i];
                    else if (args[i] == "--kts" && i + 1 < args.Length) ktsBox.Text = args[++i];
                }
            }
            if (ktsBox.Text.Trim().Length > 0) LoadKts();
            Closing += delegate { stopRequested = true; };
        }

        void BuildUi()
        {
            Grid root = new Grid();
            root.Margin = new Thickness(10);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.2, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Content = root;

            // Входные файлы.
            Grid inputs = new Grid();
            inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(inputs, 0);
            root.Children.Add(inputs);

            inputs.Children.Add(MakeLabel("Модель C#:", 0, 0));
            modelBox = new TextBox();
            modelBox.Height = 26;
            modelBox.Margin = new Thickness(6, 2, 6, 2);
            Grid.SetRow(modelBox, 0); Grid.SetColumn(modelBox, 1);
            inputs.Children.Add(modelBox);
            Button browseModel = MakeButton("Обзор…", delegate { BrowseModel(); }, "Выбрать сгенерированный C# модели");
            Grid.SetRow(browseModel, 0); Grid.SetColumn(browseModel, 2);
            inputs.Children.Add(browseModel);

            inputs.Children.Add(MakeLabel("Документ KTs:", 1, 0));
            ktsBox = new TextBox();
            ktsBox.Height = 26;
            ktsBox.Margin = new Thickness(6, 2, 6, 2);
            Grid.SetRow(ktsBox, 1); Grid.SetColumn(ktsBox, 1);
            inputs.Children.Add(ktsBox);
            Button browseKts = MakeButton("Обзор…", delegate { BrowseKts(); }, "Выбрать документ KTs");
            Grid.SetRow(browseKts, 1); Grid.SetColumn(browseKts, 2);
            inputs.Children.Add(browseKts);
            Button refresh = MakeButton("Обновить", delegate { LoadKts(); }, "Перечитать документ KTs");
            Grid.SetRow(refresh, 1); Grid.SetColumn(refresh, 3);
            inputs.Children.Add(refresh);

            // Кнопки управления.
            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.Margin = new Thickness(0, 6, 0, 6);
            Grid.SetRow(actions, 1);
            root.Children.Add(actions);

            startButton = MakeButton("Запустить проверку", delegate { StartRun(); }, "Одна кнопка запуска: инженер запускает прогон всех КТ");
            actions.Children.Add(startButton);
            stopButton = MakeButton("Остановить", delegate { RequestStop(); }, "Остановить текущий прогон");
            stopButton.IsEnabled = false;
            actions.Children.Add(stopButton);
            commandButton = MakeButton("Подать команды персонала", delegate { SubmitPersonnelCommands(); }, "Подать команды персонала для текущего ожидаемого КТ");
            commandButton.IsEnabled = false;
            actions.Children.Add(commandButton);
            traceButton = MakeButton("Сохранить трассу…", delegate { SaveTrace(); }, "Сохранить полную историю значений по циклам");
            traceButton.IsEnabled = false;
            actions.Children.Add(traceButton);
            journalButton = MakeButton("Открыть журнал", delegate { OpenJournal(); }, "Открыть файл журнала");
            journalButton.IsEnabled = false;
            actions.Children.Add(journalButton);

            // Результат и состояние.
            StackPanel resultPanel = new StackPanel();
            resultPanel.Margin = new Thickness(0, 0, 0, 4);
            Grid.SetRow(resultPanel, 2);
            root.Children.Add(resultPanel);
            resultText = new TextBlock();
            resultText.FontSize = 15;
            resultText.FontWeight = FontWeights.SemiBold;
            resultText.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
            resultPanel.Children.Add(resultText);
            statusText = new TextBlock();
            statusText.Margin = new Thickness(0, 2, 0, 0);
            statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            resultPanel.Children.Add(statusText);
            reminderText = new TextBlock();
            reminderText.Margin = new Thickness(0, 4, 0, 0);
            reminderText.FontWeight = FontWeights.SemiBold;
            reminderText.Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0x5A, 0x00));
            resultPanel.Children.Add(reminderText);

            // Таблица KTs.
            ktsList = new ListView();
            ktsList.Margin = new Thickness(0, 0, 0, 6);
            GridView view = new GridView();
            view.Columns.Add(MakeColumn("N", 45, "NumberText"));
            view.Columns.Add(MakeColumn("Команда персонала", 220, "CommandsDisplay"));
            view.Columns.Add(MakeColumn("Фактическое состояние", 220, "StatesDisplay"));
            view.Columns.Add(MakeColumn("Длительность, с", 95, "DurationText"));
            view.Columns.Add(MakeColumn("Условия проверки", 400, "ConditionsDisplay"));
            ktsList.View = view;
            Grid.SetRow(ktsList, 3);
            root.Children.Add(ktsList);

            // Журнал.
            TextBlock journalLabel = new TextBlock();
            journalLabel.Text = "Журнал прогона:";
            journalLabel.Margin = new Thickness(0, 0, 0, 2);
            Grid.SetRow(journalLabel, 4);
            root.Children.Add(journalLabel);
            journalBox = new TextBox();
            journalBox.IsReadOnly = true;
            journalBox.AcceptsReturn = true;
            journalBox.AcceptsTab = true;
            journalBox.FontFamily = new FontFamily("Consolas");
            journalBox.FontSize = 12;
            journalBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            journalBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            journalBox.TextWrapping = TextWrapping.NoWrap;
            journalBox.Padding = new Thickness(6);
            Grid.SetRow(journalBox, 5);
            root.Children.Add(journalBox);
        }

        static TextBlock MakeLabel(string text, int row, int col)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(0, 2, 0, 2);
            Grid.SetRow(t, row); Grid.SetColumn(t, col);
            return t;
        }

        static GridViewColumn MakeColumn(string header, double width, string binding)
        {
            GridViewColumn c = new GridViewColumn();
            c.Header = header;
            c.Width = width;
            c.DisplayMemberBinding = new Binding(binding);
            return c;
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

        void BrowseModel()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Выберите сгенерированный C# модели";
            dlg.Filter = "C# модель (*.txt;*.cs)|*.txt;*.cs|Все файлы (*.*)|*.*";
            if (modelBox.Text.Trim().Length > 0)
            {
                try
                {
                    string dir = Path.GetDirectoryName(modelBox.Text.Trim());
                    if (Directory.Exists(dir)) dlg.InitialDirectory = dir;
                }
                catch { }
            }
            if (dlg.ShowDialog(this) == true) modelBox.Text = dlg.FileName;
        }

        void BrowseKts()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Выберите документ KTs";
            dlg.Filter = "Документ KTs (*.tsv;*.txt)|*.tsv;*.txt|Все файлы (*.*)|*.*";
            if (ktsBox.Text.Trim().Length > 0)
            {
                try
                {
                    string dir = Path.GetDirectoryName(ktsBox.Text.Trim());
                    if (Directory.Exists(dir)) dlg.InitialDirectory = dir;
                }
                catch { }
            }
            if (dlg.ShowDialog(this) == true)
            {
                ktsBox.Text = dlg.FileName;
                LoadKts();
            }
        }

        bool LoadKts()
        {
            document = null;
            ktsList.Items.Clear();
            resultText.Text = "";
            string path = ktsBox.Text.Trim();
            if (path.Length == 0)
            {
                statusText.Text = "Укажите документ KTs.";
                return false;
            }
            try
            {
                KtsDocument doc = KtsDocument.Load(path);
                document = doc;
                foreach (KtsRow row in doc.Rows) ktsList.Items.Add(row);
                if (doc.ChecksDisabled)
                    statusText.Text = "КТ: активных строк нет — проверки отключены (N=0).";
                else
                    statusText.Text = "КТ: строк " + doc.Rows.Count + ", активных " + doc.ActiveRows.Count + ".";
                return true;
            }
            catch (Exception ex)
            {
                statusText.Text = "Ошибка KTs: " + ex.Message;
                return false;
            }
        }

        void StartRun()
        {
            if (running) return;
            string modelPath = modelBox.Text.Trim();
            string ktsPath = ktsBox.Text.Trim();
            if (modelPath.Length == 0 || !File.Exists(modelPath))
            {
                resultText.Text = "ОШИБКА";
                resultText.Foreground = Brushes.Firebrick;
                statusText.Text = "Не найден файл модели C#.";
                return;
            }
            if (!LoadKts()) return;
            KtsDocument doc = document;

            running = true;
            stopRequested = false;
            startButton.IsEnabled = false;
            stopButton.IsEnabled = true;
            traceButton.IsEnabled = false;
            journalButton.IsEnabled = false;
            lastTrace = null;
            lastKtsPath = ktsPath;
            lastJournalPath = JournalPath(ktsPath);
            journalBox.Text = "";
            reminderText.Text = "";
            waitingForCommands = null;
            externalState = new KtsExternalState();
            currentDevices = KtsDeviceSet.LoadNear(ktsPath);
            resultText.Text = "Выполняется…";
            resultText.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
            statusText.Text = currentDevices.Devices.Count > 0
                ? "Подготовка модели… устройств: " + currentDevices.Devices.Count
                : "Подготовка модели…";

            Thread worker = new Thread(new ThreadStart(delegate
            {
                try
                {
                    SetStatus("Компиляция модели C#…");
                    KtsCompiledModel model = GetCompiled(modelPath);
                    KtsRunEngine engine = new KtsRunEngine(doc, model, currentDevices, externalState);
                    engine.modelDescription = modelPath;
                    KtsRunResult result = engine.Run(
                        delegate { return stopRequested; },
                        delegate(string text) { SetStatus(text); },
                        delegate(KtsRow row) { OnWaitCommandsChanged(row); },
                        delegate(string text) { SetReminder(text); });
                    Dispatcher.BeginInvoke(new Action(delegate { FinishRun(result); }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { FinishError(ex); }));
                }
            }));
            worker.IsBackground = true;
            worker.Start();
        }

        KtsCompiledModel GetCompiled(string path)
        {
            FileInfo fi = new FileInfo(path);
            if (compiledModel != null && compiledPath == path &&
                compiledTime == fi.LastWriteTimeUtc && compiledLength == fi.Length)
                return compiledModel;
            KtsCompiledModel model = KtsModelCompiler.Compile(path);
            compiledModel = model;
            compiledPath = path;
            compiledTime = fi.LastWriteTimeUtc;
            compiledLength = fi.Length;
            return model;
        }

        void RequestStop()
        {
            if (!running) return;
            stopRequested = true;
            stopButton.IsEnabled = false;
            SetStatus("Остановка…");
        }

        void OnWaitCommandsChanged(KtsRow row)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                waitingForCommands = row;
                if (row == null || row.WaitCommands.Count == 0)
                {
                    commandButton.IsEnabled = false;
                    commandButton.Content = "Подать команды персонала";
                }
                else
                {
                    commandButton.Content = "Подать команды КТ " + row.Number;
                    commandButton.IsEnabled = running;
                }
            }));
        }

        void SubmitPersonnelCommands()
        {
            if (waitingForCommands == null || externalState == null) return;
            KtsRow row = waitingForCommands;
            externalState.SetAll(row.WaitCommands);
            commandButton.IsEnabled = false;
            reminderText.Text = "Команды переданы: " + row.CommandsText;
        }

        void SetReminder(string text)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string>(SetReminder), text);
                return;
            }
            reminderText.Text = text;
        }

        void FinishRun(KtsRunResult result)
        {
            running = false;
            startButton.IsEnabled = true;
            stopButton.IsEnabled = false;
            if (commandButton != null) { commandButton.IsEnabled = false; commandButton.Content = "Подать команды персонала"; }
            waitingForCommands = null;
            lastTrace = result.Trace;
            traceButton.IsEnabled = lastTrace != null && lastTrace.Count > 0;
            journalBox.Text = result.JournalText;

            if (lastJournalPath.Length > 0)
            {
                try
                {
                    File.WriteAllText(lastJournalPath, result.JournalText, new UTF8Encoding(true));
                    journalButton.IsEnabled = true;
                }
                catch (Exception ex)
                {
                    statusText.Text = "Не удалось записать журнал: " + ex.Message;
                }
            }

            if (result.Success) resultText.Foreground = new SolidColorBrush(Color.FromRgb(0x00, 0x7A, 0x33));
            else if (result.Stopped) resultText.Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0x6A, 0x00));
            else resultText.Foreground = Brushes.Firebrick;
            resultText.Text = "Итог: " + result.Verdict;
            if (result.ChecksDisabled)
                statusText.Text = "Проверки отключены · циклов " + result.TotalCycles;
            else
                statusText.Text = "Циклов " + result.TotalCycles + " · КТ пройдено " + result.PassedKts + " из " + result.TotalKts;
        }

        void FinishError(Exception ex)
        {
            running = false;
            startButton.IsEnabled = true;
            stopButton.IsEnabled = false;
            if (commandButton != null) { commandButton.IsEnabled = false; commandButton.Content = "Подать команды персонала"; }
            waitingForCommands = null;
            Exception inner = ex is System.Reflection.TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
            resultText.Text = "ИТОГ: ОШИБКА";
            resultText.Foreground = Brushes.Firebrick;
            statusText.Text = inner.Message;
            journalBox.Text = inner.ToString();
            if (lastJournalPath.Length > 0)
            {
                try
                {
                    File.WriteAllText(lastJournalPath, "KTsRunner — журнал прогона\r\nИтог: ОШИБКА\r\n" + inner.Message + "\r\n", new UTF8Encoding(true));
                    journalButton.IsEnabled = true;
                }
                catch { }
            }
        }

        static string JournalPath(string ktsPath)
        {
            try
            {
                string dir = Path.GetDirectoryName(ktsPath);
                string name = Path.GetFileNameWithoutExtension(ktsPath) + ".journal.txt";
                return Path.Combine(dir ?? "", name);
            }
            catch { return ""; }
        }

        void SetStatus(string text)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string>(SetStatus), text);
                return;
            }
            statusText.Text = text;
        }

        void SaveTrace()
        {
            if (lastTrace == null || lastTrace.Count == 0) return;
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "Сохранить трассу значений";
            dlg.Filter = "TSV (*.tsv)|*.tsv|Все файлы (*.*)|*.*";
            try
            {
                string dir = Path.GetDirectoryName(lastKtsPath);
                if (Directory.Exists(dir)) dlg.InitialDirectory = dir;
                dlg.FileName = Path.GetFileNameWithoutExtension(lastKtsPath) + ".trace.tsv";
            }
            catch { dlg.FileName = "trace.tsv"; }
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                KtsRunEngine.SaveTrace(dlg.FileName, lastTrace);
                statusText.Text = "Трасса сохранена: " + dlg.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "KTsRunner", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void OpenJournal()
        {
            if (lastJournalPath.Length == 0 || !File.Exists(lastJournalPath)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(lastJournalPath);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "KTsRunner", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
