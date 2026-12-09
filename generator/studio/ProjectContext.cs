using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GnrcStudio
{
    // Текстовый контекст проекта: сохраняется рядом с книгой при каждом сохранении
    // и может быть целиком отправлен ИИ.
    public static class ProjectContext
    {
        static readonly string[] ColumnNames = new string[]
        {
            "A (тип)", "B (координата)", "C (имя)", "D (входы)", "E (выходы)",
            "F (прим)", "G (комментарий)", "H (+)", "I (значение)", "J (X)", "K (Y)"
        };

        public static string PathFor(string gnrcPath)
        {
            if (string.IsNullOrEmpty(gnrcPath)) return "";
            string dir = Path.GetDirectoryName(gnrcPath);
            return Path.Combine(dir, Path.GetFileNameWithoutExtension(gnrcPath) + ".context.md");
        }

        public static string Write(GnrcDocument doc, IList<RowUpdate> changes)
        {
            if (doc == null || doc.GnrcPath.Length == 0) return "";
            string path = PathFor(doc.GnrcPath);
            List<string> journal = ReadJournal(path);
            journal.Add(JournalEntry(changes));
            while (journal.Count > 20) journal.RemoveAt(0);
            File.WriteAllText(path, Build(doc, changes, journal), new UTF8Encoding(true));
            try { GlobalContext.Write(Path.GetDirectoryName(path)); }
            catch { }
            return path;
        }

        public static string Build(GnrcDocument doc, IList<RowUpdate> changes)
        {
            return Build(doc, changes, null);
        }

        public static string Build(GnrcDocument doc, IList<RowUpdate> changes, IList<string> journal)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("# ЦК201 — контекст проекта");
            b.AppendLine();
            b.AppendLine("Файл создан автоматически при сохранении. Его можно отправить ИИ целиком.");
            b.AppendLine();
            b.Append("- Проект: ").Append(Path.GetFileNameWithoutExtension(doc.GnrcPath)).AppendLine();
            b.Append("- Файл: ").Append(doc.GnrcPath).AppendLine();
            b.Append("- Сохранено: ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).AppendLine();
            b.AppendLine();

            List<InputState> states = doc.InputStates(null);
            int missing = 0;
            foreach (InputState s in states) if (!s.Provided) missing++;

            b.AppendLine("## Сводка");
            b.AppendLine();
            b.AppendLine("- Блоков: " + doc.AllNodes.Count + " (включено " + doc.Nodes.Count + ", выключено " + doc.DisabledNodes.Count + ")");
            b.AppendLine("- Связей: " + doc.Edges.Count);
            b.AppendLine("- Внешних сигналов: " + doc.Externals.Count);
            b.AppendLine("- Входов: " + states.Count + ", не задано: " + missing);
            b.AppendLine("- Сигналов с несколькими источниками: " + doc.MultipleDrivers);
            b.AppendLine();

            b.AppendLine("## Журнал работ (от старых к новым)");
            b.AppendLine();
            if (journal == null || journal.Count == 0)
            {
                b.AppendLine("Пока нет сохранений.");
            }
            else
            {
                foreach (string entry in journal) b.Append(entry);
            }
            b.AppendLine();

            b.AppendLine("## Изменения при сохранении");
            b.AppendLine();
            if (changes == null || changes.Count == 0)
            {
                b.AppendLine("Изменений нет.");
            }
            else
            {
                foreach (RowUpdate u in changes)
                {
                    b.Append("- строка ").Append(u.Row);
                    if (u.Coord.Length > 0) b.Append(", ").Append(u.Coord);
                    if (u.Deleted) b.Append(" — строка удалена");
                    b.AppendLine();
                    for (int c = 0; c < ColumnNames.Length; c++)
                    {
                        string oldValue = u.OldValues != null && c < u.OldValues.Length ? u.OldValues[c] : "";
                        string newValue = u.Values != null && c < u.Values.Length ? u.Values[c] : "";
                        if (string.Equals(oldValue, newValue, StringComparison.Ordinal)) continue;
                        b.Append("  - ").Append(ColumnNames[c]).Append(": ");
                        b.Append(oldValue.Length == 0 ? "(пусто)" : Inline(oldValue));
                        b.Append(" → ");
                        b.Append(newValue.Length == 0 ? "(пусто)" : Inline(newValue));
                        b.AppendLine();
                    }
                }
            }
            b.AppendLine();

            b.AppendLine("## Блоки");
            b.AppendLine();
            foreach (GnrcNode n in doc.AllNodes)
            {
                b.Append("### ").Append(n.Coord).Append(" · ").Append(n.Type);
                if (n.Name.Length > 0) b.Append(" · ").Append(n.Name);
                if (!n.Enabled) b.Append(" · ВЫКЛЮЧЕН (нет +)");
                b.AppendLine();

                foreach (InputPort p in n.Inputs)
                {
                    b.Append("- вход ").Append(p.Port).Append(" = ");
                    if (p.Signal.Length == 0)
                    {
                        b.Append("нет связи");
                    }
                    else
                    {
                        if (p.Inverted) b.Append("@");
                        b.Append(p.Signal);
                    }
                    if (p.HasValue) b.Append(" (значение: ").Append(Inline(p.Value)).Append(")");
                    b.AppendLine();
                }
                foreach (OutputPort p in n.Outputs)
                {
                    b.Append("- выход ").Append(p.Port).Append(" = ");
                    b.Append(p.Signal.Length == 0 ? "(не назван)" : p.Signal);
                    b.AppendLine();
                }
                foreach (NameValue p in n.Params)
                {
                    b.Append("- параметр ").Append(p.Name).Append(" = ").Append(Inline(p.Value));
                    if (p.Override.Length > 0) b.Append(" (значение: ").Append(Inline(p.Override)).Append(")");
                    b.AppendLine();
                }
                foreach (NameValue p in n.State)
                {
                    b.Append("- состояние ").Append(p.Name).Append(" = ").Append(Inline(p.Value));
                    if (p.Override.Length > 0) b.Append(" (значение: ").Append(Inline(p.Override)).Append(")");
                    b.AppendLine();
                }
                b.AppendLine();
            }
            return b.ToString();
        }

        public static string JournalEntry(IList<RowUpdate> changes)
        {
            StringBuilder e = new StringBuilder();
            e.Append("- ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(" · ");
            if (changes == null || changes.Count == 0)
            {
                e.Append("изменений нет").AppendLine();
                return e.ToString();
            }

            e.Append("строк: ").Append(changes.Count).AppendLine();
            int shown = 0;
            bool truncated = false;
            foreach (RowUpdate u in changes)
            {
                string label = u.Coord.Length > 0 ? u.Coord : "строка " + u.Row;
                if (u.Deleted)
                {
                    if (shown >= 20) { truncated = true; break; }
                    e.Append("  - ").Append(label).Append(" · строка удалена").AppendLine();
                    shown++;
                    continue;
                }
                for (int c = 0; c < ColumnNames.Length; c++)
                {
                    string oldValue = u.OldValues != null && c < u.OldValues.Length ? u.OldValues[c] : "";
                    string newValue = u.Values != null && c < u.Values.Length ? u.Values[c] : "";
                    if (string.Equals(oldValue, newValue, StringComparison.Ordinal)) continue;
                    if (shown >= 20) { truncated = true; break; }
                    e.Append("  - ").Append(label).Append(" · ").Append(ColumnNames[c]).Append(": ");
                    e.Append(oldValue.Length == 0 ? "(пусто)" : Inline(oldValue));
                    e.Append(" → ");
                    e.Append(newValue.Length == 0 ? "(пусто)" : Inline(newValue));
                    e.AppendLine();
                    shown++;
                }
                if (truncated) break;
            }
            if (truncated) e.Append("  - … остальные изменения не показаны").AppendLine();
            return e.ToString();
        }

        static List<string> ReadJournal(string path)
        {
            List<string> entries = new List<string>();
            if (!File.Exists(path)) return entries;
            string[] lines;
            try { lines = File.ReadAllLines(path, Encoding.UTF8); }
            catch { return entries; }

            bool inSection = false;
            StringBuilder current = null;
            foreach (string line in lines)
            {
                if (!inSection)
                {
                    if (line.Trim().StartsWith("## Журнал работ", StringComparison.Ordinal)) inSection = true;
                    continue;
                }
                if (line.StartsWith("## ", StringComparison.Ordinal)) break;
                if (line.StartsWith("- ", StringComparison.Ordinal))
                {
                    if (current != null) entries.Add(current.ToString());
                    current = new StringBuilder();
                    current.AppendLine(line);
                }
                else if (current != null && line.Trim().Length > 0)
                {
                    current.AppendLine(line);
                }
            }
            if (current != null) entries.Add(current.ToString());
            return entries;
        }

        static string Inline(string value)
        {
            if (value == null) return "";
            return value.Replace("\r", " ").Replace("\n", " ").Replace("`", "'");
        }
    }
}
