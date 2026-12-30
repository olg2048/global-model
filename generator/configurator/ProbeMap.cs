using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnrcStudio
{
    // Карта переменных зонда: выражения C# для чтения входов/выходов блоков
    // и модель внешних входов, которые можно изменять в Live-режиме.
    public static class ProbeMap
    {
        public const string StatePath = @"C:\Users\Public\gm-probe-state.txt";
        public const string CommandPath = @"C:\Users\Public\gm-probe-cmd.txt";

        public class InputInfo
        {
            public string Name = "";
            public string Variable = "";
        }

        public static string InputVariable(InputPort p)
        {
            if (p == null || p.HasValue || string.IsNullOrEmpty(p.Signal)) return "";
            string s = p.Signal.Trim();
            if (s.StartsWith("@", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length == 0 || IsNumericLiteral(s)) return "";
            if (s.IndexOf('-') >= 0) return "__in[\"" + s.Replace("-", "_") + "\"]";
            return "__private[\"" + s + "\"]";
        }

        public static string OutputVariable(OutputPort p)
        {
            if (p == null || string.IsNullOrEmpty(p.Signal)) return "";
            string s = p.Signal.Trim();
            if (s.Length == 0 || IsNumericLiteral(s)) return "";
            if (s.IndexOf('-') >= 0) return "__out[\"" + s.Replace("-", "_") + "\"]";
            return "__private[\"" + s + "\"]";
        }

        public static string InputVariable(GnrcNode node, InputPort p)
        {
            return InputVariable(p);
        }

        public static string OutputVariable(GnrcNode node, OutputPort p)
        {
            return OutputVariable(p);
        }

        static bool IsNumericLiteral(string s)
        {
            double value;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public static string DeviceSourceVariable(string instance, string port)
        {
            return "__in[\"" + (instance ?? "") + "_" + (port ?? "") + "\"]";
        }

        public static string DeviceTargetVariable(string instance, string port)
        {
            return "__out[\"" + (instance ?? "") + "_" + (port ?? "") + "\"]";
        }

        public static List<string> AllVariables(GnrcDocument doc)
        {
            SortedSet<string> result = new SortedSet<string>(StringComparer.Ordinal);
            if (doc == null) return new List<string>();
            foreach (GnrcNode node in doc.Nodes)
            {
                if (node == null || !node.Enabled) continue;
                foreach (InputPort p in node.Inputs)
                {
                    string v = InputVariable(p);
                    if (v.Length > 0) result.Add(v);
                }
                foreach (OutputPort o in node.Outputs)
                {
                    string v = OutputVariable(o);
                    if (v.Length > 0) result.Add(v);
                }
            }
            return new List<string>(result);
        }

        public static List<InputInfo> Inputs(GnrcDocument doc)
        {
            SortedDictionary<string, InputInfo> result = new SortedDictionary<string, InputInfo>(StringComparer.Ordinal);
            if (doc == null) return new List<InputInfo>();
            foreach (GnrcNode node in doc.Nodes)
            {
                if (node == null || !node.Enabled) continue;
                foreach (InputPort p in node.Inputs)
                {
                    if (p.HasValue || string.IsNullOrEmpty(p.Signal)) continue;
                    string s = p.Signal.Trim();
                    if (s.StartsWith("@", StringComparison.Ordinal)) s = s.Substring(1);
                    if (s.IndexOf('-') < 0) continue;
                    string name = s.Replace("-", "_");
                    if (!result.ContainsKey(name))
                    {
                        InputInfo info = new InputInfo();
                        info.Name = name;
                        info.Variable = "__in[\"" + name + "\"]";
                        result[name] = info;
                    }
                }
            }
            return new List<InputInfo>(result.Values);
        }

        public static string EscapeLiteral(string text)
        {
            if (text == null) return "";
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }

    public static class LiveBridge
    {
        public const string StatePath = ProbeMap.StatePath;
        public const string CommandPath = ProbeMap.CommandPath;

        public static bool TryReadState(out Dictionary<string, double> values, out long ticks, out string status)
        {
            values = new Dictionary<string, double>(StringComparer.Ordinal);
            ticks = 0;
            status = "";
            if (!System.IO.File.Exists(StatePath))
            {
                status = "Файл состояния зонда ещё не создан";
                return false;
            }
            try
            {
                List<string> lines = new List<string>();
                using (System.IO.FileStream stream = new System.IO.FileStream(StatePath,
                    System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
                using (System.IO.StreamReader reader = new System.IO.StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null) lines.Add(line);
                }
                bool end = false;
                foreach (string raw in lines)
                {
                    string line = raw ?? "";
                    if (line == "#END") { end = true; break; }
                    if (line.StartsWith("#T\t", StringComparison.Ordinal))
                    {
                        long.TryParse(line.Substring(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks);
                        continue;
                    }
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    string key = line.Substring(0, tab);
                    string text = line.Substring(tab + 1);
                    double value;
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                        values[key] = value;
                }
                if (!end)
                {
                    status = "Файл состояния зонда записан не полностью";
                    return false;
                }
                status = "Live: " + values.Count + " значений" + (ticks > 0 ? " · " + new DateTime(ticks).ToString("HH:mm:ss.fff") : "");
                return true;
            }
            catch (Exception ex)
            {
                status = "Ожидание зонда: " + ex.Message;
                return false;
            }
        }

        public static void WriteCommands(Dictionary<string, double> overrides)
        {
            WriteCommandLines(overrides);
        }

        public static void WriteCommandLines(Dictionary<string, double> overrides)
        {
            List<string> lines = new List<string>();
            if (overrides != null)
            {
                foreach (KeyValuePair<string, double> kv in overrides)
                    lines.Add(kv.Key + "\t" + kv.Value.ToString("R", CultureInfo.InvariantCulture));
            }
            WriteLines(CommandPath, lines);
        }

        public static void ClearCommands()
        {
            WriteLines(CommandPath, new List<string>());
        }

        static void WriteLines(string path, List<string> lines)
        {
            try
            {
                using (System.IO.FileStream stream = new System.IO.FileStream(path,
                    System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite))
                using (System.IO.StreamWriter writer = new System.IO.StreamWriter(stream, new UTF8Encoding(false)))
                {
                    foreach (string line in lines) writer.WriteLine(line);
                }
            }
            catch
            {
            }
        }
    }

    // Генерация фрагментов зонда, вставляемых в экспортируемый C#.
    public static class ProbeGenerator
    {
        public static string BuildPre(GnrcDocument doc)
        {
            List<ProbeMap.InputInfo> inputs = ProbeMap.Inputs(doc);
            if (inputs.Count == 0) return "// GM-PROBE-PRE: внешних входов нет\r\n";
            StringBuilder b = new StringBuilder();
            b.AppendLine("// GM-PROBE-PRE-BEGIN");
            b.AppendLine("try");
            b.AppendLine("{");
            b.AppendLine("    System.IO.FileStream gmPFs = new System.IO.FileStream(@\"" + ProbeMap.CommandPath + "\", System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);");
            b.AppendLine("    System.IO.StreamReader gmPR = new System.IO.StreamReader(gmPFs);");
            b.AppendLine("    string gmPLine = \"\";");
            b.AppendLine("    while ((gmPLine = gmPR.ReadLine()) != null)");
            b.AppendLine("    {");
            b.AppendLine("        string[] gmPParts = gmPLine.Split('\\t');");
            b.AppendLine("        if (gmPParts.Length < 2) continue;");
            b.AppendLine("        double gmPValue = 0;");
            b.AppendLine("        if (!double.TryParse(gmPParts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gmPValue)) continue;");
            foreach (ProbeMap.InputInfo input in inputs)
            {
                b.AppendLine("        if (gmPParts[0] == \"" + ProbeMap.EscapeLiteral(input.Name) + "\") { " +
                    input.Variable + " = gmPValue; }");
            }
            b.AppendLine("    }");
            b.AppendLine("    gmPR.Close();");
            b.AppendLine("    gmPFs.Close();");
            b.AppendLine("}");
            b.AppendLine("catch (System.Exception) { }");
            b.AppendLine("// GM-PROBE-PRE-END");
            return b.ToString();
        }

        public static string BuildPost(GnrcDocument doc)
        {
            List<string> vars = ProbeMap.AllVariables(doc);
            StringBuilder b = new StringBuilder();
            b.AppendLine("// GM-PROBE-POST-BEGIN");
            b.AppendLine("try");
            b.AppendLine("{");
            b.AppendLine("    System.IO.FileStream gmOFs = new System.IO.FileStream(@\"" + ProbeMap.StatePath + "\", System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite);");
            b.AppendLine("    System.IO.StreamWriter gmOW = new System.IO.StreamWriter(gmOFs);");
            b.AppendLine("    gmOW.WriteLine(\"#T\\t\" + System.DateTime.Now.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));");
            foreach (string v in vars)
            {
                b.AppendLine("    gmOW.Write(\"" + ProbeMap.EscapeLiteral(v) + "\");");
                b.AppendLine("    gmOW.Write('\\t');");
                b.AppendLine("    gmOW.WriteLine((" + v + ").ToString(\"R\", System.Globalization.CultureInfo.InvariantCulture));");
            }
            b.AppendLine("    gmOW.WriteLine(\"#END\");");
            b.AppendLine("    gmOW.Close();");
            b.AppendLine("    gmOFs.Close();");
            b.AppendLine("}");
            b.AppendLine("catch (System.Exception) { }");
            b.AppendLine("// GM-PROBE-POST-END");
            return b.ToString();
        }
    }
}
