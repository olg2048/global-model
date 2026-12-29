using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GnrcStudio
{
    // Окно проверки и установки обновлений из ветки updates репозитория GitHub.
    public class UpdateWindow : Window
    {
        readonly int currentVersion;
        UpdateInfo latest;
        TextBox log;
        Button checkButton;
        Button installButton;
        Button closeButton;
        volatile bool busy;
        public bool RestartRequested;

        public UpdateWindow()
        {
            currentVersion = UpdateService.CurrentVersion();
            Title = "Обновления GlobalModelConfigurator";
            WindowSizing.Size(this, 760, 520, 560, 380);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));

            DockPanel panel = new DockPanel();
            panel.Margin = new Thickness(12);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.Margin = new Thickness(0, 8, 0, 0);
            checkButton = MakeButton("Проверить", delegate { BeginCheck(); }, "Проверить наличие обновлений в репозитории");
            buttons.Children.Add(checkButton);
            installButton = MakeButton("Скачать и установить", delegate { BeginInstall(); }, "Скачать новую версию, распаковать рядом и запустить");
            installButton.MinWidth = 150;
            buttons.Children.Add(installButton);
            Button repoButton = MakeButton("Открыть репозиторий", delegate { OpenRepository(); }, "Открыть страницу репозитория в браузере");
            repoButton.MinWidth = 150;
            buttons.Children.Add(repoButton);
            closeButton = MakeButton("Закрыть", delegate { Close(); }, "Закрыть окно");
            closeButton.IsCancel = true;
            buttons.Children.Add(closeButton);
            DockPanel.SetDock(buttons, Dock.Bottom);
            panel.Children.Add(buttons);

            TextBlock current = new TextBlock();
            current.Text = currentVersion > 0
                ? "Текущая версия: v" + currentVersion
                : "Текущая версия не определена (запуск из исходников)";
            current.FontWeight = FontWeights.SemiBold;
            current.Foreground = new SolidColorBrush(Color.FromRgb(0x2D, 0x3B, 0x45));
            current.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(current, Dock.Top);
            panel.Children.Add(current);

            TextBlock hint = new TextBlock();
            hint.Text = "Обновления скачиваются из публичного репозитория GitHub (ветка updates). " +
                "При установке новая версия распаковывается в соседнюю папку; папки progects и out копируются, старая папка остаётся.";
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
            hint.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(hint, Dock.Top);
            panel.Children.Add(hint);

            log = new TextBox();
            log.IsReadOnly = true;
            log.AcceptsReturn = true;
            log.TextWrapping = TextWrapping.Wrap;
            log.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            log.FontFamily = new FontFamily("Consolas");
            log.FontSize = 11.5;
            log.Padding = new Thickness(8);
            panel.Children.Add(log);

            Content = panel;
            SetBusy(false);
            Loaded += delegate { if (!busy) BeginCheck(); };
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

        void Append(string text)
        {
            log.AppendText(text + Environment.NewLine);
            log.ScrollToEnd();
        }

        void SetBusy(bool value)
        {
            busy = value;
            checkButton.IsEnabled = !busy;
            closeButton.IsEnabled = !busy;
            installButton.IsEnabled = !busy && latest != null && latest.Version > currentVersion;
        }

        void BeginCheck()
        {
            if (busy) return;
            latest = null;
            SetBusy(true);
            Append("Проверка обновлений...");
            Thread thread = new Thread(delegate()
            {
                try
                {
                    UpdateInfo info = UpdateService.FetchLatest();
                    Dispatcher.BeginInvoke(new Action(delegate { FinishCheck(info); }));
                }
                catch (Exception ex)
                {
                    string message = ex.Message;
                    Dispatcher.BeginInvoke(new Action(delegate { CheckFailed(message); }));
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        void FinishCheck(UpdateInfo info)
        {
            latest = info;
            if (info.Version > currentVersion)
            {
                Append("Доступна версия v" + info.Version + (info.Date.Length > 0 ? " от " + info.Date : "") + ".");
                if (info.Notes.Length > 0) Append("Что нового: " + info.Notes);
                Append("Файл: " + info.File);
                Append("Нажмите «Скачать и установить».");
            }
            else
            {
                Append("Установлена последняя версия: v" + currentVersion + ".");
                if (info.Notes.Length > 0) Append("Текущая версия: " + info.Notes);
            }
            SetBusy(false);
        }

        void CheckFailed(string message)
        {
            Append("Не удалось проверить обновления: " + message);
            Append("Проверьте подключение к интернету и повторите.");
            SetBusy(false);
        }

        void BeginInstall()
        {
            if (busy || latest == null || latest.Version <= currentVersion) return;
            string root = UpdateService.PackageRoot();
            string parent = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(parent)) parent = Path.GetTempPath();
            string target = UpdateService.ChooseTargetDir(parent, Path.GetFileNameWithoutExtension(latest.File));
            string message = "Скачать и установить v" + latest.Version + "?\n\n" +
                "Новая версия будет распакована в:\n" + target + "\n\n" +
                "Папки progects и out будут скопированы. Старая папка останется без изменений.";
            if (MessageBox.Show(this, message, "Обновление", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
                return;
            SetBusy(true);
            Append("Скачивание: " + latest.Url);
            Thread thread = new Thread(delegate()
            {
                string tempZip = Path.Combine(Path.GetTempPath(), UpdateService.SafeFileName(latest.File));
                bool installed = false;
                try
                {
                    if (File.Exists(tempZip)) File.Delete(tempZip);
                    long lastPercent = -1;
                    UpdateService.Download(latest.Url, tempZip, delegate(long received, long total)
                    {
                        if (total <= 0) return;
                        long percent = received * 100 / total;
                        if (percent == lastPercent) return;
                        lastPercent = percent;
                        Dispatcher.BeginInvoke(new Action(delegate { Append("Загружено: " + percent + "%"); }));
                    });
                    if (!string.IsNullOrEmpty(latest.Sha256))
                    {
                        string actual = UpdateService.ComputeSha256(tempZip);
                        if (!string.Equals(actual, latest.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Контрольная сумма архива не совпадает с указанной в репозитории.");
                    }
                    UpdateService.Install(tempZip, target, root);
                    installed = true;
                    try { File.Delete(tempZip); } catch { }
                    string exe = Path.Combine(target, "GlobalModelConfigurator.exe");
                    Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = target, UseShellExecute = true });
                    Dispatcher.BeginInvoke(new Action(delegate { FinishInstall(target); }));
                }
                catch (Exception ex)
                {
                    if (!installed)
                    {
                        try { File.Delete(tempZip); } catch { }
                        try { if (Directory.Exists(target)) Directory.Delete(target, true); } catch { }
                    }
                    string message2 = ex.Message;
                    Dispatcher.BeginInvoke(new Action(delegate { InstallFailed(message2); }));
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        void FinishInstall(string target)
        {
            Append("Установлено в: " + target);
            Append("Новая версия запущена. Текущее окно будет закрыто.");
            RestartRequested = true;
            busy = false;
            Close();
        }

        void InstallFailed(string message)
        {
            Append("Ошибка обновления: " + message);
            SetBusy(false);
        }

        void OpenRepository()
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = UpdateService.RepositoryUrl, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Append("Не удалось открыть браузер: " + ex.Message);
            }
        }
    }
}
