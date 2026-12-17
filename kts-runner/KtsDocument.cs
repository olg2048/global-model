using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KtsRunner
{
    public class KtsStartValue
    {
        public string Variable = "";
        public double Value;
    }

    public class KtsCondition
    {
        public string Variable = "";
        public string Operator = "=";
        public double Value;
        public double Value2;
        public string Text = "";

        public bool Check(double actual)
        {
            switch (Operator)
            {
                case "=": return actual == Value;
                case "!=": return actual != Value;
                case ">": return actual > Value;
                case ">=": return actual >= Value;
                case "<": return actual < Value;
                case "<=": return actual <= Value;
                case "..": return actual >= Value && actual <= Value2;
                default: return false;
            }
        }

        public string ExpectedText()
        {
            if (Operator == "..")
                return Variable + "=" + Format(Value) + ".." + Format(Value2);
            return Variable + Operator + Format(Value);
        }

        static string Format(double value)
        {
            return value.ToString("0.############", CultureInfo.InvariantCulture);
        }
    }

    public class KtsRow
    {
        public int Number;
        public int DurationSeconds;
        public List<KtsStartValue> WaitCommands = new List<KtsStartValue>();
        public List<KtsStartValue> WaitStates = new List<KtsStartValue>();
        public List<KtsCondition> Conditions = new List<KtsCondition>();
        public string CommandsText = "";
        public string StatesText = "";
        public string ConditionsText = "";
        public int LineNumber;

        public bool IsDisabled
        {
            get { return Number == 0; }
        }

        public string NumberText
        {
            get { return Number.ToString(CultureInfo.InvariantCulture); }
        }

        public string DurationText
        {
            get { return IsDisabled ? "" : DurationSeconds.ToString(CultureInfo.InvariantCulture); }
        }

        public string CommandsDisplay
        {
            get { return IsDisabled ? "строка пропускается" : CommandsText; }
        }

        public string StatesDisplay
        {
            get { return IsDisabled ? "" : StatesText; }
        }

        public string ConditionsDisplay
        {
            get { return IsDisabled ? "" : ConditionsText; }
        }
    }

    public class KtsDocument
    {
        public string Path = "";
        public List<KtsRow> Rows = new List<KtsRow>();
        public List<KtsRow> ActiveRows = new List<KtsRow>();
        public bool ChecksDisabled;

        public static KtsDocument Load(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Не указан файл KTs.");
            if (!File.Exists(path)) throw new FileNotFoundException("Файл KTs не найден.", path);

            KtsDocument doc = new KtsDocument();
            doc.Path = path;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            HashSet<int> usedNumbers = new HashSet<int>();
            bool headerChecked = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length > 0 && line[0] == '﻿') line = line.Substring(1);
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;

                string[] cells = line.Split('\t');
                if (!headerChecked)
                {
                    headerChecked = true;
                    string first = cells.Length > 0 ? cells[0].Trim() : "";
                    if (string.Equals(first, "N", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(first, "№", StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                int lineNo = i + 1;
                if (cells.Length < 1 || cells[0].Trim().Length == 0)
                    throw new FormatException("Строка " + lineNo + ": не указан номер КТ (N).");

                int number;
                if (!int.TryParse(cells[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                    throw new FormatException("Строка " + lineNo + ": номер КТ не является целым числом: «" + cells[0].Trim() + "».");

                KtsRow row = new KtsRow();
                row.Number = number;
                row.LineNumber = lineNo;
                doc.Rows.Add(row);

                if (number == 0)
                    continue;

                if (number < 0)
                    throw new FormatException("Строка " + lineNo + ": номер КТ не может быть отрицательным.");
                if (!usedNumbers.Add(number))
                    throw new FormatException("Строка " + lineNo + ": номер КТ " + number + " повторяется.");
                if (cells.Length < 5)
                    throw new FormatException("Строка " + lineNo + ": ожидаются 5 колонок (N, Команда персонала, Фактическое состояние, Длительность проверки, Условия проверки).");

                int duration;
                if (!int.TryParse(cells[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out duration) || duration <= 0)
                    throw new FormatException("Строка " + lineNo + ": длительность проверки должна быть целым числом секунд больше нуля.");

                row.DurationSeconds = duration;
                row.CommandsText = cells[1].Trim();
                row.StatesText = cells[2].Trim();
                row.ConditionsText = cells[4].Trim();

                ParseAssignments(row.CommandsText, row.WaitCommands, lineNo, "команда персонала");
                ParseAssignments(row.StatesText, row.WaitStates, lineNo, "фактическое состояние");
                foreach (string pair in SplitPairs(row.ConditionsText))
                    row.Conditions.Add(ParseCondition(pair, lineNo));

                if (row.Conditions.Count == 0)
                    throw new FormatException("Строка " + lineNo + ": не указаны условия проверки КТ " + number + ".");

                doc.ActiveRows.Add(row);
            }

            doc.ChecksDisabled = doc.ActiveRows.Count == 0;
            return doc;
        }

        static void ParseAssignments(string cell, List<KtsStartValue> target, int lineNo, string what)
        {
            foreach (string pair in SplitPairs(cell))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0)
                    throw new FormatException("Строка " + lineNo + ": " + what + " должно иметь вид ПОЗ=число: «" + pair + "».");
                KtsStartValue sv = new KtsStartValue();
                sv.Variable = pair.Substring(0, eq).Trim();
                if (sv.Variable.Length == 0)
                    throw new FormatException("Строка " + lineNo + ": пустое имя переменной в поле «" + what + "».");
                sv.Value = ParseNumber(pair.Substring(eq + 1).Trim(), lineNo, what);
                target.Add(sv);
            }
        }

        static string[] SplitPairs(string cell)
        {
            if (string.IsNullOrEmpty(cell)) return new string[0];
            string s = cell.Trim();
            if (s.Length == 0) return new string[0];
            char separator = ';';
            if (s.IndexOf(';') < 0)
            {
                if (s.IndexOf(',') >= 0) separator = ',';
                else if (s.IndexOf(':') >= 0) separator = ':';
            }
            List<string> result = new List<string>();
            foreach (string part in s.Split(separator))
            {
                string p = part.Trim();
                if (p.Length > 0) result.Add(p);
            }
            return result.ToArray();
        }

        static KtsCondition ParseCondition(string pair, int lineNo)
        {
            Match m = Regex.Match(pair, @"^\s*([^=<>!]+?)\s*(>=|<=|!=|==|=|>|<)\s*(.+?)\s*$");
            if (!m.Success)
                throw new FormatException("Строка " + lineNo + ": условие должно иметь вид ПОЗ=значение или ПОЗ=min..max: «" + pair + "».");
            KtsCondition c = new KtsCondition();
            c.Variable = m.Groups[1].Value.Trim();
            c.Operator = m.Groups[2].Value;
            if (c.Operator == "==") c.Operator = "=";
            c.Text = pair;
            string rhs = m.Groups[3].Value.Trim();
            if (c.Operator == "=" && rhs.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                string[] parts = rhs.Split(new string[] { ".." }, StringSplitOptions.None);
                if (parts.Length != 2)
                    throw new FormatException("Строка " + lineNo + ": диапазон должен иметь вид min..max: «" + pair + "».");
                c.Operator = "..";
                c.Value = ParseNumber(parts[0].Trim(), lineNo, "граница диапазона");
                c.Value2 = ParseNumber(parts[1].Trim(), lineNo, "граница диапазона");
                if (c.Value > c.Value2)
                    throw new FormatException("Строка " + lineNo + ": начало диапазона больше конца: «" + pair + "».");
            }
            else
            {
                c.Value = ParseNumber(rhs, lineNo, "значение условия");
            }
            return c;
        }

        static double ParseNumber(string text, int lineNo, string what)
        {
            double value;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new FormatException("Строка " + lineNo + ": " + what + " не является числом: «" + text + "».");
            return value;
        }
    }
}
