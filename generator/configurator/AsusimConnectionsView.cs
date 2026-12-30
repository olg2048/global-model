using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace GnrcStudio
{
    // Вкладка «АСУСИМ»: импорт JSON-экспорта АСУСИМ и показ полного набора связей.
    public class AsusimConnectionsView : Grid
    {
        readonly TextBox text = new TextBox();
        readonly TextBlock statusText = new TextBlock();
        readonly CheckBox showAll = new CheckBox();
        GnrcDocument document;
        string projectName = "";

        public AsusimExport Export;
        public string LastError = "";

        public string StatusText
        {
            get { return statusText.Text; }
        }

        public string ReportText
        {
            get { return text.Text; }
        }

        public AsusimConnectionsView()
        {
            Background = Brushes.White;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel tools = new StackPanel();
            tools.Orientation = Orientation.Horizontal;
            tools.Margin = new Thickness(8, 6, 8, 6);

            Button load = MakeButton("Импорт из АСУСИМ…", delegate { ChooseFile(); }, "Выбрать JSON, сохранённый командой экспорта АСУСИМ");
            tools.Children.Add(load);
            Button refresh = MakeButton("Обновить", delegate { Render(); }, "Перестроить отчёт по текущему проекту");
            tools.Children.Add(refresh);
            Button bind = MakeButton("Создать привязки…", delegate { AutoBind(); }, "Автоматически создать input_map привязки модели и устройств по сигналам проекта");
            tools.Children.Add(bind);
            Button folder = MakeButton("Папка обмена", delegate { OpenHistoryFolder(); }, "Открыть папку истории обмена с АСУСИМ рядом с проектом");
            tools.Children.Add(folder);

            showAll.Content = "Все связи экспорта";
            showAll.VerticalAlignment = VerticalAlignment.Center;
            showAll.Margin = new Thickness(4, 0, 10, 0);
            showAll.ToolTip = "Показать весь экспорт АСУСИМ, а не только связи и устройства по сигналам проекта";
            showAll.Checked += delegate { Render(); };
            showAll.Unchecked += delegate { Render(); };
            tools.Children.Add(showAll);

            statusText.Margin = new Thickness(10, 0, 0, 0);
            statusText.VerticalAlignment = VerticalAlignment.Center;
            statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
            statusText.Text = "Экспорт АСУСИМ не загружен";
            tools.Children.Add(statusText);

            Border bar = new Border();
            bar.Background = Brushes.White;
            bar.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.Child = tools;
            Grid.SetRow(bar, 0);
            Children.Add(bar);

            Border header = new Border();
            header.Background = new SolidColorBrush(Color.FromRgb(0xE9, 0xEF, 0xF4));
            header.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE6));
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(8, 4, 8, 4);
            TextBlock hint = new TextBlock();
            hint.Text = "В АСУСИМ: Экспорт → здесь: Импорт из АСУСИМ…; связи «источник → приёмник», устройства и проверка сигналов проекта";
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
            header.Child = hint;
            Grid.SetRow(header, 1);
            Children.Add(header);

            text.IsReadOnly = true;
            text.AcceptsReturn = true;
            text.AcceptsTab = true;
            text.TextWrapping = TextWrapping.NoWrap;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.FontFamily = new FontFamily("Consolas");
            text.FontSize = 12;
            text.Padding = new Thickness(8);
            text.Text = "Нажмите «Импорт из АСУСИМ…» и выберите JSON-файл, сохранённый командой экспорта АСУСИМ (верхнее меню).";
            Grid.SetRow(text, 2);
            Children.Add(text);
        }

        static Button MakeButton(string textValue, RoutedEventHandler click, string tip)
        {
            Button b = new Button();
            b.Content = textValue;
            b.MinWidth = 120;
            b.Height = 28;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = tip;
            b.Click += click;
            return b;
        }

        public void SetProject(GnrcDocument doc, string name)
        {
            document = doc;
            projectName = name ?? "";
            if (Export == null)
            {
                string latest = AsusimHistory.LatestExchange(document);
                if (latest.Length > 0) LoadFile(latest);
            }
            Render();
        }

        // Импорт выбранного файла: копия сохраняется в <проект>.asusim\import-*.json.
        public void ImportFile(string path)
        {
            if (document != null)
            {
                try
                {
                    path = AsusimHistory.SaveImported(document, path);
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    statusText.Text = "Ошибка сохранения истории АСУСИМ: " + ex.Message;
                    return;
                }
            }
            LoadFile(path);
        }

        public void LoadFile(string path)
        {
            LastError = "";
            try
            {
                Export = AsusimExport.Load(path);
                Render();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                statusText.Text = "Ошибка экспорта АСУСИМ: " + ex.Message;
            }
        }

        void OpenHistoryFolder()
        {
            string dir = AsusimHistory.DirFor(document);
            if (dir.Length == 0)
            {
                statusText.Text = "У проекта нет пути для папки обмена";
                return;
            }
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
                statusText.Text = "Папка обмена: " + dir;
            }
            catch (Exception ex)
            {
                statusText.Text = "Не удалось открыть папку обмена: " + ex.Message;
            }
        }

        void AutoBind()
        {
            if (Export == null)
            {
                statusText.Text = "Сначала загрузите экспорт АСУСИМ";
                return;
            }
            if (document == null)
            {
                statusText.Text = "Нет открытого проекта";
                return;
            }
            try
            {
                AsusimAutoBindResult res = Export.AutoBind(document);
                if (res.Json.Length == 0 || res.ModelInstance.Length == 0)
                {
                    statusText.Text = "Автопривязки: " + res.Summary();
                    MessageBox.Show("Автопривязки: " + res.Summary(), "Привязки АСУСИМ", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                string suggested = AsusimHistory.SuggestBindingsPath(document, Export.FilePath);
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Title = "Сохранить экспорт АСУСИМ с привязками";
                dlg.Filter = "Экспорт АСУСИМ (*.json)|*.json|Все файлы (*.*)|*.*";
                dlg.FileName = Path.GetFileName(suggested);
                dlg.InitialDirectory = Path.GetDirectoryName(suggested);
                if (dlg.ShowDialog() != true) return;
                File.WriteAllText(dlg.FileName, res.Json, new UTF8Encoding(false));
                AsusimHistory.LogBindings(document, dlg.FileName);
                string summary = res.Summary();
                LoadFile(dlg.FileName);
                StringBuilder info = new StringBuilder();
                info.AppendLine("АВТОПРИВЯЗКИ АСУСИМ");
                info.AppendLine(summary);
                foreach (AsusimAutoBindChange c in res.Changes)
                    info.AppendLine("  + " + c.Instance + "." + c.Port + " = " + c.Value + "   (" + c.Kind + ")");
                foreach (string u in res.Unmatched)
                    info.AppendLine("  - " + u);
                info.AppendLine();
                text.Text = info.ToString() + text.Text;
                text.CaretIndex = 0;
                statusText.Text = "Привязки созданы: " + res.Changes.Count + " · файл " + Path.GetFileName(dlg.FileName);
            }
            catch (Exception ex)
            {
                statusText.Text = "Ошибка автопривязок: " + ex.Message;
            }
        }

        void ChooseFile()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Импорт из АСУСИМ";
            dlg.Filter = "Экспорт АСУСИМ (*.json)|*.json|Все файлы (*.*)|*.*";
            if (dlg.ShowDialog() != true) return;
            ImportFile(dlg.FileName);
        }

        void Render()
        {
            if (Export == null)
            {
                if (statusText.Text.Length == 0 || statusText.Text.StartsWith("АСУСИМ", StringComparison.Ordinal))
                    statusText.Text = "Экспорт АСУСИМ не загружен";
                return;
            }
            try
            {
                text.Text = Export.BuildReport(document, document != null && showAll.IsChecked != true);
                int links = 0, constants = 0;
                foreach (AsusimConnection c in Export.Connections)
                {
                    if (c.IsConstant) constants++;
                    else if (c.SourceSignal.Length > 0) links++;
                }
                statusText.Text = "АСУСИМ: " + Path.GetFileName(Export.FilePath) +
                    " · шаблонов " + Export.Templates.Count +
                    " · экземпляров " + Export.Instances.Count +
                    " · связей " + links +
                    " · констант " + constants;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                statusText.Text = "Ошибка отчёта АСУСИМ: " + ex.Message;
            }
        }
    }
}
