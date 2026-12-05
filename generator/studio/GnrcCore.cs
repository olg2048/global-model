using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace GnrcStudio
{
    // Описание типа блока из generator/data/ports.json.
    public class PortInfo
    {
        public string Kind = "";
        public string Passport = "";
        public List<string> Inputs = new List<string>();
        public List<string> Outputs = new List<string>();
        public List<string> Params = new List<string>();
        public List<string> State = new List<string>();
        public bool VariableInputs;
    }

    public class PortRegistry
    {
        public Dictionary<string, PortInfo> Types = new Dictionary<string, PortInfo>(StringComparer.Ordinal);

        public static PortRegistry Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Не найден ports.json", path);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            PortRegistry registry = new PortRegistry();
            object typesObject;
            if (!root.TryGetValue("types", out typesObject)) return registry;
            Dictionary<string, object> types = typesObject as Dictionary<string, object>;
            if (types == null) return registry;
            foreach (KeyValuePair<string, object> kv in types)
            {
                Dictionary<string, object> d = kv.Value as Dictionary<string, object>;
                if (d == null) continue;
                PortInfo p = new PortInfo();
                p.Kind = GetString(d, "kind");
                p.Passport = GetString(d, "passport");
                p.Inputs = GetList(d, "inputs");
                p.Outputs = GetList(d, "outputs");
                p.Params = GetList(d, "params");
                p.State = GetList(d, "state");
                object variable;
                p.VariableInputs = d.TryGetValue("variableInputs", out variable) && Convert.ToBoolean(variable);
                registry.Types[kv.Key] = p;
            }
            return registry;
        }

        static string GetString(Dictionary<string, object> d, string key)
        {
            object o;
            return d.TryGetValue(key, out o) && o != null ? Convert.ToString(o) : "";
        }

        static List<string> GetList(Dictionary<string, object> d, string key)
        {
            List<string> result = new List<string>();
            object o;
            if (!d.TryGetValue(key, out o) || o == null) return result;
            IEnumerable items = o as IEnumerable;
            if (items == null || o is string) return result;
            foreach (object item in items) result.Add(Convert.ToString(item));
            return result;
        }
    }

    public class InputPort
    {
        public string Port = "";
        public string Signal = "";     // связь: имя сигнала из колонки D
        public string Value = "";      // значение из колонки I; приоритетнее связи
        public bool Inverted;
        public string Kind = "";       // empty, value, constant, expression, edge, multiple, external
        public List<GnrcNode> Producers = new List<GnrcNode>();

        public bool HasValue
        {
            get { return Value.Length > 0; }
        }

        public string DisplayValue
        {
            get { return (Inverted ? "@" : "") + Signal; }
        }
    }

    // Состояние входа для команды «Состояние входов».
    public class InputState
    {
        public string Id = "";
        public string Coord = "";
        public string Type = "";
        public string Port = "";
        public string Signal = "";
        public string Value = "";
        public bool Inverted;
        public bool Enabled = true;

        public bool Connected
        {
            get { return Signal.Length > 0; }
        }

        public string Text
        {
            get
            {
                if (!Connected) return Port + " = нет связи";
                return Port + " = " + (Inverted ? "@" : "") + Signal;
            }
        }
    }

    public class OutputPort
    {
        public string Port = "";
        public string Signal = "";
    }

    public class NameValue
    {
        public string Name = "";
        public string Value = "";
        public string Override = "";

        public NameValue() { }
        public NameValue(string name, string value) { Name = name; Value = value; }
    }

    public class GnrcNode
    {
        public string Id = "";
        public string Type = "";
        public string Coord = "";
        public string Name = "";
        public string Sheet = "";
        public string Block = "";
        public int ExcelRow;
        public bool Enabled = true;    // в колонке H стоит "+"
        public string InputsText = "";
        public PortInfo Info = new PortInfo();
        public List<InputPort> Inputs = new List<InputPort>();
        public List<OutputPort> Outputs = new List<OutputPort>();
        public List<NameValue> Params = new List<NameValue>();
        public List<NameValue> State = new List<NameValue>();
        public List<GnrcEdge> InEdges = new List<GnrcEdge>();
        public List<GnrcEdge> OutEdges = new List<GnrcEdge>();

        public InputPort FindInput(string port)
        {
            foreach (InputPort p in Inputs) if (string.Equals(p.Port, port, StringComparison.Ordinal)) return p;
            return null;
        }

        public OutputPort FindOutput(string port)
        {
            foreach (OutputPort p in Outputs) if (string.Equals(p.Port, port, StringComparison.Ordinal)) return p;
            return null;
        }
    }

    public class GnrcEdge
    {
        public string From = "";
        public string FromPort = "";
        public string To = "";
        public string ToPort = "";
        public string Signal = "";
        public bool Inverted;
        public bool Multiple;
        public GnrcNode FromNode;
        public GnrcNode ToNode;
    }

    public class ExternalSignal
    {
        public string Signal = "";
        public List<InputPort> Consumers = new List<InputPort>();
        public List<GnrcNode> ConsumerNodes = new List<GnrcNode>();
    }

    public class RowUpdate
    {
        public int Row;
        public string Coord = "";
        public string Inputs = "";
        public string[] Values;
        public string[] OldValues;
        public bool Deleted;
    }

    public class SaveResult
    {
        public bool Ok;
        public int Changed;
        public string BackupPath = "";
        public string ContextPath = "";
    }

    public class ExportResult
    {
        public bool Ok;
        public int Errors;
        public string OutputPath = "";
        public string ErrorText = "";
    }

    public class GnrcDocument
    {
        public string GnrcPath = "";
        public string PortsPath = "";
        public bool IsNew;
        public List<string[]> Rows = new List<string[]>();
        public List<GnrcNode> Nodes = new List<GnrcNode>();          // включённые (H+)
        public List<GnrcNode> DisabledNodes = new List<GnrcNode>();  // есть в таблице, но H без "+"
        public List<GnrcEdge> Edges = new List<GnrcEdge>();
        public List<ExternalSignal> Externals = new List<ExternalSignal>();
        public int MultipleDrivers;
        public PortRegistry Ports = new PortRegistry();

        public static readonly string[] Header = new string[]
        {
            "Tип сегмента", "Kоордината", "HаимЭкземпляра", "Bходы", "Bыходы", "Прим", "Kомментарий", "//", "Значение"
        };

        List<string[]> originalRows = new List<string[]>();
        Dictionary<string, GnrcNode> byId = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);
        Dictionary<string, GnrcNode> byCoord = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);

        public static GnrcDocument Load(string gnrcPath, string portsPath)
        {
            GnrcDocument doc = new GnrcDocument();
            doc.GnrcPath = Path.GetFullPath(gnrcPath);
            doc.PortsPath = Path.GetFullPath(portsPath);
            doc.Ports = PortRegistry.Load(doc.PortsPath);
            doc.Rows = Program.LoadRows(doc.GnrcPath);
            doc.NormalizeRows();
            doc.BuildGraph();
            doc.CaptureOriginal();
            return doc;
        }

        // Пустой проект: только строка заголовка. Путь задаётся при первом сохранении.
        public static GnrcDocument Create(string portsPath)
        {
            GnrcDocument doc = new GnrcDocument();
            doc.PortsPath = Path.GetFullPath(portsPath);
            doc.Ports = PortRegistry.Load(doc.PortsPath);
            doc.IsNew = true;
            doc.Rows.Add((string[])Header.Clone());
            doc.BuildGraph();
            doc.CaptureOriginal();
            return doc;
        }

        public List<GnrcNode> AllNodes
        {
            get
            {
                List<GnrcNode> list = new List<GnrcNode>(Nodes);
                list.AddRange(DisabledNodes);
                return list;
            }
        }

        void NormalizeRows()
        {
            for (int r = 0; r < Rows.Count; r++)
            {
                string[] row = Rows[r];
                if (row.Length >= 9) continue;
                string[] wider = new string[9];
                for (int c = 0; c < 9; c++) wider[c] = Field(row, c);
                Rows[r] = wider;
            }
        }

        void CaptureOriginal()
        {
            originalRows.Clear();
            foreach (string[] row in Rows)
            {
                string[] copy = new string[9];
                for (int i = 0; i < 9; i++) copy[i] = Field(row, i);
                originalRows.Add(copy);
            }
        }

        public GnrcNode FindNode(string id)
        {
            GnrcNode n;
            return byId.TryGetValue(id, out n) ? n : null;
        }

        public GnrcNode FindCoord(string coord)
        {
            GnrcNode n;
            return byCoord.TryGetValue(coord, out n) ? n : null;
        }

        // Идентификатор узла совпадает с координатой, кроме повторных координат (#2, #3…).
        public GnrcNode FindId(string id)
        {
            return FindNode(id);
        }

        public bool HasChanges
        {
            get
            {
                if (Rows.Count != originalRows.Count) return true;
                for (int r = 0; r < Rows.Count; r++)
                    for (int c = 0; c < 9; c++)
                        if (!string.Equals(Field(Rows[r], c), Field(originalRows[r], c), StringComparison.Ordinal))
                            return true;
                return false;
            }
        }

        public string GetInputValue(string coord, string port)
        {
            GnrcNode n = FindCoord(coord);
            if (n == null) return "";
            InputPort p = n.FindInput(port);
            return p == null ? "" : p.DisplayValue;
        }

        // Входы выбранного блока или всех блоков проекта; пустой Signal — «нет связи».
        public List<InputState> InputStates(GnrcNode only)
        {
            List<InputState> result = new List<InputState>();
            IEnumerable<GnrcNode> nodes = only != null
                ? (IEnumerable<GnrcNode>)new GnrcNode[] { only }
                : AllNodes;
            foreach (GnrcNode n in nodes)
            {
                foreach (InputPort p in n.Inputs)
                {
                    InputState s = new InputState();
                    s.Id = n.Id;
                    s.Coord = n.Coord;
                    s.Type = n.Type;
                    s.Port = p.Port;
                    s.Signal = p.Signal;
                    s.Value = p.Value;
                    s.Inverted = p.Inverted;
                    s.Enabled = n.Enabled;
                    result.Add(s);
                }
            }
            return result;
        }

        public bool SetInput(string coord, string port, string value, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            InputPort input = node.FindInput(port);
            if (input == null) { error = "У блока " + coord + " нет входа " + port; return false; }

            string v = value == null ? "" : value.Trim();
            if (v.IndexOf(',') >= 0 || v.IndexOf('=') >= 0)
            {
                error = "Вход не должен содержать запятую или знак равенства";
                return false;
            }
            if (v == "@") v = "";

            string updated;
            try
            {
                int index = node.Info.Inputs.IndexOf(port);
                updated = GnrcInputs.Set(node.Info.Kind, node.InputsText, port, index, node.Info.VariableInputs, v);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            if (string.Equals(updated, node.InputsText, StringComparison.Ordinal)) return true;
            if (node.ExcelRow < 1 || node.ExcelRow > Rows.Count)
            {
                error = "Строка блока " + coord + " вне таблицы";
                return false;
            }
            Rows[node.ExcelRow - 1][3] = updated;
            BuildGraph();
            return true;
        }

        public string GetInputValueOverride(string coord, string port)
        {
            GnrcNode n = FindCoord(coord);
            if (n == null) return "";
            InputPort p = n.FindInput(port);
            return p == null ? "" : p.Value;
        }

        // Колонка I: значение входа. Пусто — используется связь из колонки D.
        public bool SetValue(string coord, string port, string value, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            InputPort input = node.FindInput(port);
            if (input == null) { error = "У блока " + coord + " нет входа " + port; return false; }

            string v = value == null ? "" : value.Trim();
            if (v.IndexOf(',') >= 0 || v.IndexOf('=') >= 0)
            {
                error = "Значение не должно содержать запятую или знак равенства";
                return false;
            }

            NormalizeRows();
            string[] row = Rows[node.ExcelRow - 1];
            string updated = GnrcInputs.Set("template", Field(row, 8), port, -1, false, v);
            row[8] = updated;
            BuildGraph();
            return true;
        }

        public string GetOutputValue(string coord, string port)
        {
            GnrcNode n = FindCoord(coord);
            if (n == null) return "";
            OutputPort p = n.FindOutput(port);
            return p == null ? "" : p.Signal;
        }

        public string GetParamValue(string coord, string name)
        {
            GnrcNode n = FindCoord(coord);
            if (n == null) return "";
            foreach (NameValue p in n.Params) if (p.Name == name) return p.Value;
            foreach (NameValue p in n.State) if (p.Name == name) return p.Value;
            return "";
        }

        public string GetParamValueOverride(string coord, string name)
        {
            GnrcNode n = FindCoord(coord);
            if (n == null) return "";
            foreach (NameValue p in n.Params) if (p.Name == name) return p.Override;
            foreach (NameValue p in n.State) if (p.Name == name) return p.Override;
            return "";
        }

        public bool SetParamValue(string coord, string name, string value, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            bool known = false;
            foreach (NameValue p in node.Params) if (p.Name == name) known = true;
            foreach (NameValue p in node.State) if (p.Name == name) known = true;
            if (!known) { error = "У блока " + coord + " нет параметра " + name; return false; }

            string v = value == null ? "" : value.Trim();
            if (v.IndexOf(',') >= 0 || v.IndexOf('=') >= 0)
            {
                error = "Значение не должно содержать запятую или знак равенства";
                return false;
            }

            NormalizeRows();
            string[] row = Rows[node.ExcelRow - 1];
            row[8] = GnrcInputs.Set("template", Field(row, 8), name, -1, false, v);
            BuildGraph();
            return true;
        }

        public bool SetName(string coord, string name, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            string value = name == null ? "" : name.Trim();
            Rows[node.ExcelRow - 1][2] = value;
            BuildGraph();
            return true;
        }

        public bool SetOutput(string coord, string port, string value, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            OutputPort output = node.FindOutput(port);
            if (output == null) { error = "У блока " + coord + " нет выхода " + port; return false; }

            string v = value == null ? "" : value.Trim();
            if (v.IndexOf(',') >= 0 || v.IndexOf('=') >= 0)
            {
                error = "Выход не должен содержать запятую или знак равенства";
                return false;
            }
            string text = Field(Rows[node.ExcelRow - 1], 4).Trim();
            if (node.Info.Kind == "builtin")
            {
                Rows[node.ExcelRow - 1][4] = v;
            }
            else
            {
                Rows[node.ExcelRow - 1][4] = SetOutputText(text, port, v);
            }
            BuildGraph();
            return true;
        }

        public bool SetParam(string coord, string name, string value, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            bool known = false;
            foreach (NameValue p in node.Params) if (p.Name == name) known = true;
            foreach (NameValue p in node.State) if (p.Name == name) known = true;
            if (!known) { error = "У блока " + coord + " нет параметра " + name; return false; }

            string v = value == null ? "" : value.Trim();
            if (v.IndexOf(',') >= 0 || v.IndexOf('=') >= 0)
            {
                error = "Параметр не должен содержать запятую или знак равенства";
                return false;
            }
            string updated = GnrcInputs.Set(node.Info.Kind, node.InputsText, name, -1, false, v);
            Rows[node.ExcelRow - 1][3] = updated;
            BuildGraph();
            return true;
        }

        public bool SetPlus(string coord, bool enabled, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            Rows[node.ExcelRow - 1][7] = enabled ? "+" : "";
            BuildGraph();
            return true;
        }

        public GnrcNode AddBlock(string type, string coord, string name, out string error)
        {
            error = "";
            string t = type == null ? "" : type.Trim();
            string c = coord == null ? "" : coord.Trim().ToUpperInvariant();
            if (!Ports.Types.ContainsKey(t)) { error = "Неизвестный тип блока: " + t; return null; }
            if (!ValidCoord(c)) { error = "Координата должна быть вида C02001"; return null; }
            if (FindCoord(c) != null) { error = "Координата уже есть: " + c; return null; }

            TrimTrailingEmptyRows();
            string[] row = new string[9];
            row[0] = t;
            row[1] = c;
            row[2] = name == null ? "" : name.Trim();
            row[3] = "";
            row[4] = "";
            row[5] = "";
            row[6] = "";
            row[7] = "+";
            row[8] = "";
            Rows.Add(row);
            BuildGraph();
            return FindCoord(c);
        }

        public bool DeleteBlock(string coord, out string error)
        {
            error = "";
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            Rows.RemoveAt(node.ExcelRow - 1);
            BuildGraph();
            return true;
        }

        public string SuggestCoord()
        {
            int max = 0;
            foreach (GnrcNode n in AllNodes)
            {
                if (n.Sheet != "01") continue;
                int value;
                if (int.TryParse(n.Block, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > max)
                    max = value;
            }
            return "C01" + (max + 1).ToString("000", CultureInfo.InvariantCulture);
        }

        static bool ValidCoord(string coord)
        {
            if (coord.Length < 4 || coord[0] != 'C') return false;
            for (int i = 1; i < coord.Length; i++)
                if (coord[i] < '0' || coord[i] > '9') return false;
            return true;
        }

        void TrimTrailingEmptyRows()
        {
            while (Rows.Count > 1)
            {
                bool empty = true;
                for (int c = 0; c < 9; c++) if (Field(Rows[Rows.Count - 1], c).Trim().Length > 0) { empty = false; break; }
                if (!empty) break;
                Rows.RemoveAt(Rows.Count - 1);
            }
        }

        static string SetOutputText(string text, string port, string value)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(text))
                foreach (string raw in text.Split(',')) if (raw.Trim().Length > 0) parts.Add(raw.Trim());

            for (int i = 0; i < parts.Count; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq < 0) continue;
                if (string.Equals(parts[i].Substring(eq + 1).Trim(), port, StringComparison.Ordinal))
                {
                    if (value.Length == 0) parts.RemoveAt(i);
                    else parts[i] = value + "=" + port;
                    return string.Join(",", parts.ToArray());
                }
            }
            if (value.Length > 0) parts.Add(value + "=" + port);
            return string.Join(",", parts.ToArray());
        }

        public List<RowUpdate> Changes()
        {
            List<RowUpdate> list = new List<RowUpdate>();
            int count = Math.Max(Rows.Count, originalRows.Count);
            for (int r = 0; r < count; r++)
            {
                bool changed = r >= Rows.Count || r >= originalRows.Count;
                if (!changed)
                {
                    for (int c = 0; c < 9; c++)
                        if (!string.Equals(Field(Rows[r], c), Field(originalRows[r], c), StringComparison.Ordinal)) { changed = true; break; }
                }
                if (!changed) continue;
                RowUpdate u = new RowUpdate();
                u.Row = r + 1;
                u.Deleted = r >= Rows.Count;
                u.Coord = r < Rows.Count ? Field(Rows[r], 1) : (r < originalRows.Count ? Field(originalRows[r], 1) : "");
                u.Inputs = r < Rows.Count ? Field(Rows[r], 3) : "";
                u.Values = new string[9];
                u.OldValues = new string[9];
                for (int c = 0; c < 9; c++)
                {
                    u.Values[c] = r < Rows.Count ? Field(Rows[r], c) : "";
                    u.OldValues[c] = r < originalRows.Count ? Field(originalRows[r], c) : "";
                }
                list.Add(u);
            }
            return list;
        }

        public SaveResult SaveAs(string path, string backupDir)
        {
            if (string.IsNullOrEmpty(path)) throw new Exception("Не задан путь для сохранения");
            string oldContext = ProjectContext.PathFor(GnrcPath);
            GnrcPath = Path.GetFullPath(path);
            string newContext = ProjectContext.PathFor(GnrcPath);
            if (oldContext.Length > 0 && !string.Equals(oldContext, newContext, StringComparison.OrdinalIgnoreCase) && File.Exists(oldContext))
            {
                try { File.Copy(oldContext, newContext, true); }
                catch { }
            }
            IsNew = true;
            return SaveToExcel(backupDir);
        }

        public SaveResult SaveToExcel(string backupDir)
        {
            SaveResult result = new SaveResult();
            List<RowUpdate> changes = Changes();
            result.Changed = changes.Count;
            if (GnrcPath.Length == 0) throw new Exception("Не задан путь для сохранения");
            if (result.Changed == 0 && !IsNew) { result.Ok = true; return result; }

            string lockFile = Path.Combine(Path.GetDirectoryName(GnrcPath), "~$" + Path.GetFileName(GnrcPath));
            if (File.Exists(lockFile))
                throw new Exception("Книга открыта в Excel. Закройте " + Path.GetFileName(GnrcPath) + " и повторите.");

            if (File.Exists(GnrcPath)) result.BackupPath = Backup(backupDir);
            ExcelWriter.ApplyAll(GnrcPath, Rows, IsNew || !File.Exists(GnrcPath));
            IsNew = false;
            CaptureOriginal();
            try { result.ContextPath = ProjectContext.Write(this, changes); }
            catch { }
            result.Ok = true;
            return result;
        }

        string Backup(string backupDir)
        {
            Directory.CreateDirectory(backupDir);
            string path = Path.Combine(backupDir, "GNRC-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xlsx");
            File.Copy(GnrcPath, path, true);
            try
            {
                string[] files = Directory.GetFiles(backupDir, "GNRC-*.xlsx");
                Array.Sort(files, StringComparer.Ordinal);
                for (int i = 0; i < files.Length - 100; i++) File.Delete(files[i]);
            }
            catch { }
            return path;
        }

        public ExportResult Export(string templatesDir, string outPath)
        {
            ExportResult result = new ExportResult();
            result.OutputPath = Path.GetFullPath(outPath);
            string dir = Path.GetDirectoryName(result.OutputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            TextWriter oldError = Console.Error;
            StringWriter errors = new StringWriter();
            Program.Errors = 0;
            Program.TemplatesDir = templatesDir;
            try
            {
                Console.SetError(errors);
                Program.Writer = new StreamWriter(result.OutputPath, false, Encoding.GetEncoding(1251));
                Program.Writer.NewLine = "\r\n";
                try
                {
                    Program.Cmain(Rows);
                }
                finally
                {
                    Program.Writer.Close();
                }
            }
            catch (Exception ex)
            {
                errors.WriteLine(ex.Message);
                Program.Errors++;
            }
            finally
            {
                Console.SetError(oldError);
            }

            result.Errors = Program.Errors;
            result.ErrorText = errors.ToString().Trim();
            result.Ok = result.Errors == 0 && File.Exists(result.OutputPath);
            return result;
        }

        void BuildGraph()
        {
            Nodes = new List<GnrcNode>();
            DisabledNodes = new List<GnrcNode>();
            Edges = new List<GnrcEdge>();
            Externals = new List<ExternalSignal>();
            MultipleDrivers = 0;
            byId = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);
            byCoord = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);

            Dictionary<string, int> idCount = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, List<KeyValuePair<GnrcNode, string>>> producers =
                new Dictionary<string, List<KeyValuePair<GnrcNode, string>>>(StringComparer.Ordinal);
            Dictionary<string, ExternalSignal> externalMap =
                new Dictionary<string, ExternalSignal>(StringComparer.Ordinal);

            for (int r = 1; r < Rows.Count; r++)
            {
                string[] row = Rows[r];
                if (row.Length == 0) break;
                string type = Field(row, 0).Trim();
                if (type.Length == 0) break;
                if (type == "//") continue;
                bool enabled = Field(row, 7).Contains("+");

                string coord = Field(row, 1).Trim();
                string name = Field(row, 2).Trim();
                string ins = Field(row, 3).Trim();
                string outs = Field(row, 4).Trim();

                string id = coord;
                int count;
                if (idCount.TryGetValue(id, out count))
                {
                    count++;
                    idCount[id] = count;
                    id = coord + "#" + count.ToString(CultureInfo.InvariantCulture);
                }
                else idCount[id] = 1;

                PortInfo info;
                if (!Ports.Types.TryGetValue(type, out info)) info = new PortInfo();

                GnrcNode node = new GnrcNode();
                node.Id = id;
                node.Type = type;
                node.Coord = coord;
                node.Name = name;
                node.ExcelRow = r + 1;
                node.Enabled = enabled;
                node.InputsText = ins;
                node.Info = info;
                node.Sheet = coord.Length >= 3 && coord[0] == 'C' ? coord.Substring(1, 2) : "";
                node.Block = coord.Length > 3 ? coord.Substring(3) : "";

                Dictionary<string, string> dmap = Assignments(ins);
                Dictionary<string, string> emap = Outputs(outs);
                Dictionary<string, string> imap = Assignments(Field(row, 8).Trim());

                if (info.Kind == "builtin")
                {
                    Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
                    Dictionary<string, string> links = new Dictionary<string, string>(StringComparer.Ordinal);
                    List<string> inPorts = new List<string>();
                    foreach (string p in info.Inputs) inPorts.Add(p);
                    string[] parts = ins.Length == 0 ? new string[0] : ins.Split(',');
                    int idx = 0;
                    foreach (string part in parts)
                    {
                        string val = part.Trim();
                        string portName;
                        if (type == "MOVE") portName = "IN";
                        else if (type == "AND" || type == "OR" || type == "NUMBITS") portName = PortName(idx);
                        else portName = idx == 0 ? "A" : "B";
                        if (val.Length > 0)
                        {
                            values[portName] = val;
                            links[portName] = val;
                            if (!inPorts.Contains(portName)) inPorts.Add(portName);
                        }
                        idx++;
                    }
                    foreach (string k in imap.Keys)
                    {
                        values[k] = imap[k];
                        if (!inPorts.Contains(k)) inPorts.Add(k);
                    }
                    foreach (string p in inPorts)
                        AddInput(node.Inputs, p, links.ContainsKey(p) ? links[p] : "",
                            imap.ContainsKey(p) ? imap[p] : "");
                    string outPort = type == "MOVE" ? "OUT" : "Q";
                    string outSignal = outs.Length > 0 ? outs : coord;
                    if (enabled) AddOutput(node.Outputs, producers, node, outPort, outSignal);
                    else AddOutput(node.Outputs, null, node, outPort, outSignal);
                }
                else
                {
                    List<string> inPorts = new List<string>();
                    if (info.VariableInputs)
                    {
                        foreach (string k in dmap.Keys)
                            if (!info.Params.Contains(k) && !info.State.Contains(k)) inPorts.Add(k);
                    }
                    else
                    {
                        foreach (string p in info.Inputs) inPorts.Add(p);
                        foreach (string k in dmap.Keys)
                            if (!info.Inputs.Contains(k) && !info.Params.Contains(k) && !info.State.Contains(k)) inPorts.Add(k);
                    }
                    foreach (string k in imap.Keys)
                        if (!info.Params.Contains(k) && !info.State.Contains(k) && !inPorts.Contains(k)) inPorts.Add(k);
                    foreach (string p in inPorts)
                    {
                        string val = dmap.ContainsKey(p) ? dmap[p] : "";
                        AddInput(node.Inputs, p, val, imap.ContainsKey(p) ? imap[p] : "");
                    }

                    List<string> outPorts = new List<string>();
                    foreach (string p in info.Outputs) outPorts.Add(p);
                    foreach (string p in emap.Keys) if (!outPorts.Contains(p)) outPorts.Add(p);
                    foreach (string p in outPorts)
                    {
                        string signal = emap.ContainsKey(p) ? emap[p] : "";
                        if (signal.Length == 0) signal = coord + "_" + p;
                        if (enabled) AddOutput(node.Outputs, producers, node, p, signal);
                        else AddOutput(node.Outputs, null, node, p, signal);
                    }
                }

                foreach (string p in info.Params)
                {
                    NameValue nv = new NameValue(p, dmap.ContainsKey(p) ? dmap[p] : "");
                    nv.Override = imap.ContainsKey(p) ? imap[p] : "";
                    node.Params.Add(nv);
                }
                foreach (string p in info.State)
                {
                    NameValue nv = new NameValue(p, dmap.ContainsKey(p) ? dmap[p] : "");
                    nv.Override = imap.ContainsKey(p) ? imap[p] : "";
                    node.State.Add(nv);
                }

                if (enabled) Nodes.Add(node);
                else DisabledNodes.Add(node);
                byId[id] = node;
                if (!byCoord.ContainsKey(coord) || (enabled && !byCoord[coord].Enabled)) byCoord[coord] = node;
            }

            foreach (KeyValuePair<string, List<KeyValuePair<GnrcNode, string>>> kv in producers)
                if (kv.Value.Count > 1) MultipleDrivers++;

            foreach (GnrcNode node in Nodes)
            {
                foreach (InputPort input in node.Inputs)
                {
                    if (input.Signal.Length == 0) continue;
                    if (input.Kind == "expression") continue;
                    if (IsLiteral(input.Signal)) { input.Kind = "constant"; continue; }

                    List<KeyValuePair<GnrcNode, string>> list;
                    if (producers.TryGetValue(input.Signal, out list))
                    {
                        input.Kind = list.Count > 1 ? "multiple" : "edge";
                        foreach (KeyValuePair<GnrcNode, string> prod in list)
                        {
                            GnrcEdge edge = new GnrcEdge();
                            edge.From = prod.Key.Id;
                            edge.FromPort = prod.Value;
                            edge.To = node.Id;
                            edge.ToPort = input.Port;
                            edge.Signal = input.Signal;
                            edge.Inverted = input.Inverted;
                            edge.Multiple = list.Count > 1;
                            edge.FromNode = prod.Key;
                            edge.ToNode = node;
                            Edges.Add(edge);
                            prod.Key.OutEdges.Add(edge);
                            node.InEdges.Add(edge);
                            input.Producers.Add(prod.Key);
                        }
                    }
                    else
                    {
                        input.Kind = "external";
                        ExternalSignal ext;
                        if (!externalMap.TryGetValue(input.Signal, out ext))
                        {
                            ext = new ExternalSignal();
                            ext.Signal = input.Signal;
                            externalMap[input.Signal] = ext;
                        }
                        ext.Consumers.Add(input);
                        ext.ConsumerNodes.Add(node);
                    }
                }
            }
            Externals.AddRange(externalMap.Values);
        }

        static void AddInput(List<InputPort> list, string port, string val, string over)
        {
            bool inverted = val.StartsWith("@", StringComparison.Ordinal);
            string signal = inverted ? val.Substring(1) : val;
            InputPort p = new InputPort();
            p.Port = port;
            p.Signal = signal;
            p.Value = over == null ? "" : over.Trim();
            p.Inverted = inverted;
            if (signal.Length == 0) p.Kind = p.Value.Length > 0 ? "value" : "empty";
            else if (IsLiteral(signal)) p.Kind = "constant";
            else if (HasOperator(signal)) p.Kind = "expression";
            else p.Kind = "unresolved";
            list.Add(p);
        }

        static void AddOutput(List<OutputPort> list,
            Dictionary<string, List<KeyValuePair<GnrcNode, string>>> producers,
            GnrcNode node, string port, string signal)
        {
            OutputPort p = new OutputPort();
            p.Port = port;
            p.Signal = signal;
            list.Add(p);
            if (signal.Length == 0 || producers == null) return;
            List<KeyValuePair<GnrcNode, string>> list2;
            if (!producers.TryGetValue(signal, out list2))
            {
                list2 = new List<KeyValuePair<GnrcNode, string>>();
                producers[signal] = list2;
            }
            list2.Add(new KeyValuePair<GnrcNode, string>(node, port));
        }

        static string Field(string[] row, int index)
        {
            return index < row.Length ? row[index] : "";
        }

        static string PortName(int i)
        {
            return i < 26 ? ((char)('A' + i)).ToString() : "IN" + (i + 1).ToString(CultureInfo.InvariantCulture);
        }

        static bool HasOperator(string s)
        {
            return s.IndexOfAny(new char[] { '=', '>', '<', '#' }) >= 0;
        }

        static bool IsLiteral(string s)
        {
            if (s.Length == 0) return false;
            return (s[0] >= '0' && s[0] <= '9') || s[0] == '-';
        }

        static Dictionary<string, string> Assignments(string s)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(s)) return map;
            foreach (string part in s.Split(','))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                int eq = p.IndexOf('=');
                if (eq > 0) map[p.Substring(0, eq).Trim()] = p.Substring(eq + 1).Trim();
            }
            return map;
        }

        static Dictionary<string, string> Outputs(string s)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(s)) return map;
            foreach (string part in s.Split(','))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                int eq = p.IndexOf('=');
                if (eq > 0) map[p.Substring(eq + 1).Trim()] = p.Substring(0, eq).Trim();
            }
            return map;
        }
    }

    // Полная перезапись листа GNRC через установленный Excel. Позднее связывание,
    // чтобы не тащить Interop-сборки в поставку. Форматирование ячеек сохраняется:
    // очищаются только значения A:I, затем пишется вся таблица.
    public static class ExcelWriter
    {
        public static void ApplyAll(string gnrcPath, List<string[]> rows, bool create)
        {
            object excel = null;
            object workbook = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Excel.Application");
                if (t == null) throw new Exception("Excel не установлен: запись GNRC через COM невозможна");
                excel = Activator.CreateInstance(t);
                dynamic x = excel;
                x.Visible = false;
                x.DisplayAlerts = false;
                x.AutomationSecurity = 1;
                x.EnableEvents = false;
                x.ScreenUpdating = false;

                dynamic ws;
                if (create)
                {
                    workbook = x.Workbooks.Add();
                    ws = ((dynamic)workbook).Worksheets[1];
                    ws.Name = "GNRC";
                }
                else
                {
                    workbook = x.Workbooks.Open(gnrcPath, 0, false);
                    ws = ((dynamic)workbook).Worksheets["GNRC"];
                }

                int lastRow = 0;
                try { lastRow = ws.Cells[ws.Rows.Count, 1].End(-4162).Row; } catch { }
                int clearRows = Math.Max(lastRow, rows.Count);
                if (clearRows > 0) ws.Range["A1:I" + clearRows.ToString()].ClearContents();

                for (int r = 0; r < rows.Count; r++)
                {
                    string[] row = rows[r];
                    for (int c = 0; c < 9; c++)
                        ws.Cells[r + 1, c + 1].Value2 = Field(row, c);
                }

                if (create)
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(gnrcPath));
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    ((dynamic)workbook).SaveAs(gnrcPath, 51);
                }
                else
                {
                    ((dynamic)workbook).Save();
                }
            }
            finally
            {
                try { if (workbook != null) ((dynamic)workbook).Close(false); } catch { }
                try { if (excel != null) { ((dynamic)excel).ScreenUpdating = true; ((dynamic)excel).Quit(); } } catch { }
                if (workbook != null) { try { Marshal.ReleaseComObject(workbook); } catch { } }
                if (excel != null) { try { Marshal.ReleaseComObject(excel); } catch { } }
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        static string Field(string[] row, int index)
        {
            return index < row.Length && row[index] != null ? row[index] : "";
        }
    }
}
