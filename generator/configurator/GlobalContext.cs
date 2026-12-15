using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GnrcStudio
{
    // Общий контекст conf_GM: собирает контексты всех проектов из progects
    // в один файл, который можно целиком отправить ИИ.
    public static class GlobalContext
    {
        public const string FileName = "conf_GM.context.md";

        public static string PathFor(string projectsDir)
        {
            if (string.IsNullOrEmpty(projectsDir)) return "";
            DirectoryInfo parent = Directory.GetParent(projectsDir);
            if (parent == null) return "";
            if (!string.Equals(parent.Name, "conf_GM", StringComparison.OrdinalIgnoreCase)) return "";
            return Path.Combine(parent.FullName, FileName);
        }

        public static string Write(string projectsDir)
        {
            string path = PathFor(projectsDir);
            if (path.Length == 0) return "";
            File.WriteAllText(path, Build(projectsDir), new UTF8Encoding(true));
            return path;
        }

        public static string Build(string projectsDir)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("# ЦК201 — общий контекст conf_GM");
            b.AppendLine();
            b.AppendLine("Файл создан автоматически при сохранении проекта. Его можно отправить ИИ целиком.");
            b.AppendLine();
            b.Append("- Каталог: ").Append(Path.GetDirectoryName(projectsDir)).AppendLine();
            b.Append("- Обновлено: ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).AppendLine();
            b.AppendLine();

            List<string> files = new List<string>();
            if (Directory.Exists(projectsDir))
            {
                foreach (string file in Directory.GetFiles(projectsDir, "*.context.md"))
                {
                    if (string.Equals(Path.GetFileName(file), FileName, StringComparison.OrdinalIgnoreCase)) continue;
                    files.Add(file);
                }
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);

            b.AppendLine("## Проекты");
            b.AppendLine();
            if (files.Count == 0)
            {
                b.AppendLine("Пока нет сохранённых проектов.");
            }
            else
            {
                b.AppendLine("| Проект | Блоков | Связей | Входов без связи | Сохранён |");
                b.AppendLine("|---|---:|---:|---:|---|");
                foreach (string file in files)
                {
                    string text = ReadText(file);
                    b.Append("| ").Append(ProjectName(file));
                    b.Append(" | ").Append(NumberPart(Summary(text, "- Блоков:")));
                    b.Append(" | ").Append(NumberPart(Summary(text, "- Связей:")));
                    b.Append(" | ").Append(MissingPart(Summary(text, "- Входов:")));
                    b.Append(" | ").Append(Summary(text, "- Сохранено:"));
                    b.AppendLine(" |");
                }
            }
            b.AppendLine();

            b.AppendLine("## Полные контексты проектов");
            b.AppendLine();
            if (files.Count == 0)
            {
                b.AppendLine("Пока нет сохранённых проектов.");
            }
            else
            {
                foreach (string file in files)
                {
                    b.Append("### ").Append(ProjectName(file)).AppendLine();
                    b.AppendLine();
                    b.AppendLine(ReadText(file).Trim());
                    b.AppendLine();
                }
            }

            AppendLayout(b, projectsDir);
            AppendDocs(b, projectsDir);
            return b.ToString();
        }

        static void AppendLayout(StringBuilder b, string projectsDir)
        {
            DirectoryInfo parent = Directory.GetParent(projectsDir);
            if (parent == null) return;
            string root = parent.FullName;

            b.AppendLine("## Состав conf_GM");
            b.AppendLine();
            b.AppendLine("Каталог conf_GM содержит всё для работы и является рабочей копией проекта.");
            b.AppendLine();
            AppendItem(b, root, "GlobalModelConfigurator.exe", "приложение GlobalModelConfigurator");
            AppendItem(b, root, @"generator\data", "GNRC.xlsx и ports.json");
            AppendItem(b, root, "templates", "исполняемые шаблоны");
            AppendItem(b, root, "progects", "проекты конфигурации");
            AppendItem(b, root, "out", "результат экспорта C#");
            AppendItem(b, root, "docs", "описания и решения");
            AppendItem(b, root, @"generator\runner", "исходники генератора C#");
            AppendItem(b, root, @"generator\configurator", "исходники приложения");
            AppendItem(b, root, @"generator\tests", "тесты и эталон");
            AppendItem(b, root, "AGENTS.md", "правила работы");
            AppendItem(b, root, "README.md", "краткое описание проекта");
            b.AppendLine();
            b.AppendLine("Сборка приложения: `generator\\configurator\\build-configurator.cmd`. Тесты: `generator\\tests\\run-tests.cmd`.");
            b.AppendLine();
        }

        static void AppendItem(StringBuilder b, string root, string relative, string note)
        {
            string path = Path.Combine(root, relative);
            if (!File.Exists(path) && !Directory.Exists(path)) return;
            b.Append("- `").Append(relative).Append("` — ").Append(note).AppendLine();
        }

        static void AppendDocs(StringBuilder b, string projectsDir)
        {
            DirectoryInfo parent = Directory.GetParent(projectsDir);
            if (parent == null) return;
            string docs = Path.Combine(parent.FullName, "docs");
            if (!Directory.Exists(docs)) return;

            List<string> files = new List<string>();
            try
            {
                foreach (string file in Directory.GetFiles(docs, "*.md", SearchOption.AllDirectories))
                    files.Add(file);
            }
            catch
            {
                return;
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            if (files.Count == 0) return;

            b.AppendLine("## Описания");
            b.AppendLine();
            foreach (string file in files)
            {
                string relative = file.Substring(parent.FullName.Length).TrimStart('\\', '/');
                b.Append("- ").Append(relative).AppendLine();
            }
            b.AppendLine();
        }

        static string ReadText(string path)
        {
            try { return File.ReadAllText(path, Encoding.UTF8); }
            catch { return ""; }
        }

        static string ProjectName(string path)
        {
            string name = Path.GetFileName(path);
            const string suffix = ".context.md";
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - suffix.Length);
            return Path.GetFileNameWithoutExtension(path);
        }

        static string Summary(string text, string prefix)
        {
            string[] lines = text.Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                    return line.Substring(prefix.Length).Trim();
            }
            return "";
        }

        static string NumberPart(string value)
        {
            int space = value.IndexOf(' ');
            return space < 0 ? value : value.Substring(0, space);
        }

        static string MissingPart(string value)
        {
            int index = value.IndexOf("без связи:", StringComparison.Ordinal);
            if (index < 0) return "";
            string rest = value.Substring(index + "без связи:".Length).Trim();
            int comma = rest.IndexOf(',');
            return comma < 0 ? rest : rest.Substring(0, comma).Trim();
        }
    }
}
