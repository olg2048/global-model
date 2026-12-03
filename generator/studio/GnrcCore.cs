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
        public string Signal = "";
        public bool Inverted;
        public string Kind = "";       // empty, constant, expression, edge, multiple, external
        public List<GnrcNode> Producers = new List<GnrcNode>();

        public string DisplayValue
        {
            get { return (Inverted ? "@" : "") + Signal; }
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
    }

    public class SaveResult
    {
        public bool Ok;
        public int Changed;
        public string BackupPath = "";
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
        public List<string[]> Rows = new List<string[]>();
        public List<GnrcNode> Nodes = new List<GnrcNode>();
        public List<GnrcEdge> Edges = new List<GnrcEdge>();
        public List<ExternalSignal> Externals = new List<ExternalSignal>();
        public int MultipleDrivers;
        public PortRegistry Ports = new PortRegistry();

        Dictionary<string, string> originalInputs = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, GnrcNode> byId = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);
        Dictionary<string, GnrcNode> byCoord = new Dictionary<string, GnrcNode>(StringComparer.Ordinal);

        public static GnrcDocument Load(string gnrcPath, string portsPath)
        {
            GnrcDocument doc = new GnrcDocument();
            doc.GnrcPath = Path.GetFullPath(gnrcPath);
            doc.PortsPath = Path.GetFullPath(portsPath);
            doc.Ports = PortRegistry.Load(doc.PortsPath);
            doc.Rows = Program.LoadRows(doc.GnrcPath);
            doc.BuildGraph();
            doc.CaptureOriginal();
            return doc;
        }

        void CaptureOriginal()
        {
            originalInputs.Clear();
            foreach (GnrcNode n in Nodes) originalInputs[n.Coord] = n.InputsText;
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
                foreach (GnrcNode n in Nodes)
                {
                    string oldValue;
                    if (!originalInputs.TryGetValue(n.Coord, out oldValue)) continue;
                    if (!string.Equals(oldValue, n.InputsText, StringComparison.Ordinal)) return true;
                }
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

        public List<RowUpdate> Changes()
        {
            List<RowUpdate> list = new List<RowUpdate>();
            foreach (GnrcNode n in Nodes)
            {
                string oldValue;
                if (!originalInputs.TryGetValue(n.Coord, out oldValue)) continue;
                if (string.Equals(oldValue, n.InputsText, StringComparison.Ordinal)) continue;
                RowUpdate u = new RowUpdate();
                u.Row = n.ExcelRow;
                u.Coord = n.Coord;
                u.Inputs = n.InputsText;
                list.Add(u);
            }
            return list;
        }

        public SaveResult SaveToExcel(string backupDir)
        {
            SaveResult result = new SaveResult();
            List<RowUpdate> updates = Changes();
            result.Changed = updates.Count;
            if (updates.Count == 0) { result.Ok = true; return result; }

            string lockFile = Path.Combine(Path.GetDirectoryName(GnrcPath), "~$" + Path.GetFileName(GnrcPath));
            if (File.Exists(lockFile))
                throw new Exception("Книга открыта в Excel. Закройте " + Path.GetFileName(GnrcPath) + " и повторите.");

            result.BackupPath = Backup(backupDir);
            ExcelWriter.Apply(GnrcPath, updates);
            foreach (RowUpdate u in updates) originalInputs[u.Coord] = u.Inputs;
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
                if (!Field(row, 7).Contains("+")) continue;
                if (type == "//") continue;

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
                node.InputsText = ins;
                node.Info = info;
                node.Sheet = coord.Length >= 3 && coord[0] == 'C' ? coord.Substring(1, 2) : "";
                node.Block = coord.Length > 3 ? coord.Substring(3) : "";

                Dictionary<string, string> dmap = Assignments(ins);
                Dictionary<string, string> emap = Outputs(outs);

                if (info.Kind == "builtin")
                {
                    string[] parts = ins.Length == 0 ? new string[0] : ins.Split(',');
                    int idx = 0;
                    foreach (string part in parts)
                    {
                        string val = part.Trim();
                        if (val.Length == 0) continue;
                        string portName;
                        if (type == "MOVE") portName = "IN";
                        else if (type == "AND" || type == "OR" || type == "NUMBITS") portName = PortName(idx);
                        else portName = idx == 0 ? "A" : "B";
                        AddInput(node.Inputs, portName, val);
                        idx++;
                    }
                    string outPort = type == "MOVE" ? "OUT" : "Q";
                    string outSignal = outs.Length > 0 ? outs : coord;
                    AddOutput(node.Outputs, producers, node, outPort, outSignal);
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
                    foreach (string p in inPorts)
                    {
                        string val = dmap.ContainsKey(p) ? dmap[p] : "";
                        AddInput(node.Inputs, p, val);
                    }

                    List<string> outPorts = new List<string>();
                    foreach (string p in info.Outputs) outPorts.Add(p);
                    foreach (string p in emap.Keys) if (!outPorts.Contains(p)) outPorts.Add(p);
                    foreach (string p in outPorts)
                    {
                        string signal = emap.ContainsKey(p) ? emap[p] : "";
                        if (signal.Length == 0) signal = coord + "_" + p;
                        AddOutput(node.Outputs, producers, node, p, signal);
                    }
                }

                foreach (string p in info.Params)
                    node.Params.Add(new NameValue(p, dmap.ContainsKey(p) ? dmap[p] : ""));
                foreach (string p in info.State)
                    node.State.Add(new NameValue(p, dmap.ContainsKey(p) ? dmap[p] : ""));

                Nodes.Add(node);
                byId[id] = node;
                if (!byCoord.ContainsKey(coord)) byCoord[coord] = node;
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

        static void AddInput(List<InputPort> list, string port, string val)
        {
            bool inverted = val.StartsWith("@", StringComparison.Ordinal);
            string signal = inverted ? val.Substring(1) : val;
            InputPort p = new InputPort();
            p.Port = port;
            p.Signal = signal;
            p.Inverted = inverted;
            if (signal.Length == 0) p.Kind = "empty";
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
            if (signal.Length == 0) return;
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

    // Запись только колонки D через установленный Excel. Позднее связывание,
    // чтобы не тащить Interop-сборки в поставку.
    public static class ExcelWriter
    {
        public static void Apply(string gnrcPath, List<RowUpdate> updates)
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

                workbook = x.Workbooks.Open(gnrcPath, 0, false);
                dynamic ws = ((dynamic)workbook).Worksheets["GNRC"];
                foreach (RowUpdate u in updates)
                    ws.Cells[u.Row, 4].Value2 = u.Inputs;
                ((dynamic)workbook).Save();
            }
            finally
            {
                try { if (workbook != null) ((dynamic)workbook).Close(false); } catch { }
                try { if (excel != null) ((dynamic)excel).Quit(); } catch { }
                if (workbook != null) { try { Marshal.ReleaseComObject(workbook); } catch { } }
                if (excel != null) { try { Marshal.ReleaseComObject(excel); } catch { } }
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }
}
