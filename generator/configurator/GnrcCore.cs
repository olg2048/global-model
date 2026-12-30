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

    // Лист FB-диаграммы — это группа блоков с одинаковыми двумя цифрами
    // в координате C<лист><блок>. Физический лист Excel один и тот же (GNRC),
    // поэтому имена листов хранятся рядом с проектом в файле <проект>.sheets.txt.
    public class SheetInfo
    {
        public string Number = "";
        public string Name = "";
        public int Count;
        public int Enabled;
    }

    public class SheetCatalog
    {
        public List<SheetInfo> Items = new List<SheetInfo>();
        public bool IsDirty;

        public static string PathFor(string gnrcPath)
        {
            if (string.IsNullOrEmpty(gnrcPath)) return "";
            return Path.ChangeExtension(gnrcPath, ".sheets.txt");
        }

        public static SheetCatalog Load(string gnrcPath)
        {
            SheetCatalog catalog = new SheetCatalog();
            string path = PathFor(gnrcPath);
            if (path.Length == 0 || !File.Exists(path)) return catalog;
            try
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    string number = parts[0].Trim();
                    string name = parts[1].Trim();
                    if (!IsValidNumber(number) || catalog.Find(number) != null) continue;
                    SheetInfo info = new SheetInfo();
                    info.Number = number;
                    info.Name = name.Length > 0 ? name : DefaultName(number);
                    catalog.Items.Add(info);
                }
                catalog.Sort();
            }
            catch
            {
            }
            return catalog;
        }

        public void Save(string gnrcPath)
        {
            string path = PathFor(gnrcPath);
            if (path.Length == 0) return;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            StringBuilder text = new StringBuilder();
            text.AppendLine("# ЦК201: листы FB-диаграммы. Формат: номер<TAB>название.");
            foreach (SheetInfo info in Items)
                text.Append(info.Number).Append('\t').Append(info.Name).AppendLine();
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(true));
            IsDirty = false;
        }

        public SheetInfo Find(string number)
        {
            foreach (SheetInfo info in Items)
                if (string.Equals(info.Number, number, StringComparison.Ordinal)) return info;
            return null;
        }

        public string NameOf(string number)
        {
            SheetInfo info = Find(number);
            return info == null ? "" : info.Name;
        }

        public SheetInfo Ensure(string number, bool markDirty)
        {
            if (!IsValidNumber(number)) return null;
            SheetInfo info = Find(number);
            if (info == null)
            {
                info = new SheetInfo();
                info.Number = number;
                info.Name = DefaultName(number);
                Items.Add(info);
                Sort();
                if (markDirty) IsDirty = true;
            }
            return info;
        }

        public SheetInfo Add(string number, string name, out string error)
        {
            error = "";
            string n = number == null ? "" : number.Trim();
            if (!IsValidNumber(n)) { error = "Номер листа должен состоять из двух цифр: 01…99"; return null; }
            if (Find(n) != null) { error = "Лист " + n + " уже есть"; return null; }
            string value = name == null ? "" : name.Trim();
            if (!ValidName(value)) { error = "Название листа не должно быть пустым и не должно содержать табуляцию или перевод строки"; return null; }
            SheetInfo info = new SheetInfo();
            info.Number = n;
            info.Name = value;
            Items.Add(info);
            Sort();
            IsDirty = true;
            return info;
        }

        public bool Rename(string number, string name, out string error)
        {
            error = "";
            SheetInfo info = Find(number);
            if (info == null) { error = "Лист " + number + " не найден"; return false; }
            string value = name == null ? "" : name.Trim();
            if (!ValidName(value)) { error = "Название листа не должно быть пустым и не должно содержать табуляцию или перевод строки"; return false; }
            if (string.Equals(info.Name, value, StringComparison.Ordinal)) return true;
            info.Name = value;
            IsDirty = true;
            return true;
        }

        public bool Remove(string number, out string error)
        {
            error = "";
            SheetInfo info = Find(number);
            if (info == null) { error = "Лист " + number + " не найден"; return false; }
            Items.Remove(info);
            IsDirty = true;
            return true;
        }

        public string NextNumber()
        {
            for (int i = 1; i <= 99; i++)
            {
                string number = i.ToString("00", CultureInfo.InvariantCulture);
                if (Find(number) == null) return number;
            }
            return "";
        }

        public void Sync(IEnumerable<GnrcNode> nodes)
        {
            Dictionary<string, int> total = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> enabled = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (GnrcNode node in nodes)
            {
                if (!IsValidNumber(node.Sheet)) continue;
                int n;
                total.TryGetValue(node.Sheet, out n);
                total[node.Sheet] = n + 1;
                if (node.Enabled)
                {
                    enabled.TryGetValue(node.Sheet, out n);
                    enabled[node.Sheet] = n + 1;
                }
                Ensure(node.Sheet, false);
            }
            foreach (SheetInfo info in Items)
            {
                int n;
                total.TryGetValue(info.Number, out n);
                info.Count = n;
                enabled.TryGetValue(info.Number, out n);
                info.Enabled = n;
            }
        }

        public static bool IsValidNumber(string number)
        {
            if (number == null || number.Length != 2) return false;
            return number[0] >= '0' && number[0] <= '9' && number[1] >= '0' && number[1] <= '9';
        }

        static bool ValidName(string name)
        {
            return name.Length > 0 && name.IndexOf('\t') < 0 && name.IndexOf('\r') < 0 && name.IndexOf('\n') < 0;
        }

        static string DefaultName(string number)
        {
            return "Лист " + number;
        }

        void Sort()
        {
            Items.Sort(delegate(SheetInfo a, SheetInfo b) { return string.Compare(a.Number, b.Number, StringComparison.Ordinal); });
        }
    }

    // Результат проверки связей проекта.
    public class ValidationIssue
    {
        public string Severity = "";
        public string Coord = "";
        public string Port = "";
        public string Message = "";

        public string Text
        {
            get
            {
                string place = Coord;
                if (Port.Length > 0) place += "." + Port;
                return (place.Length > 0 ? place + ": " : "") + Message;
            }
        }
    }

    public class ValidationReport
    {
        public List<ValidationIssue> Issues = new List<ValidationIssue>();
        public int Errors;
        public int Warnings;
        public int Disabled;
        public int Externals;

        public void Add(string severity, string coord, string port, string message)
        {
            ValidationIssue issue = new ValidationIssue();
            issue.Severity = severity;
            issue.Coord = coord;
            issue.Port = port;
            issue.Message = message;
            Issues.Add(issue);
            if (severity == "Ошибка") Errors++;
            else if (severity == "Предупреждение") Warnings++;
        }

        public string BuildText()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("Проверка связей проекта");
            b.AppendLine();
            b.Append("Ошибок: ").Append(Errors).Append(", предупреждений: ").Append(Warnings).AppendLine();
            b.Append("Выключенных блоков: ").Append(Disabled).Append(", внешних сигналов: ").Append(Externals).AppendLine();
            if (Issues.Count == 0)
            {
                b.AppendLine();
                b.AppendLine("Ошибок и предупреждений нет.");
                return b.ToString();
            }
            b.AppendLine();
            AppendGroup(b, "Ошибка", "ОШИБКИ");
            AppendGroup(b, "Предупреждение", "ПРЕДУПРЕЖДЕНИЯ");
            return b.ToString();
        }

        void AppendGroup(StringBuilder b, string severity, string title)
        {
            bool header = false;
            foreach (ValidationIssue issue in Issues)
            {
                if (issue.Severity != severity) continue;
                if (!header) { b.AppendLine(title); header = true; }
                b.Append("  ").AppendLine(issue.Text);
            }
            if (header) b.AppendLine();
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

        // Что действует на входе: значение колонки I приоритетнее связи D.
        // Для FB-диаграммы: значение с префиксом "=", инверсия — кружком,
        // поэтому символ "@" в подпись не входит.
        public string EffectiveText
        {
            get { return HasValue ? "= " + Value : Signal; }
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

        public bool HasValue
        {
            get { return Value.Length > 0; }
        }

        // Вход задан, если есть связь или значение колонки I.
        public bool Provided
        {
            get { return Connected || HasValue; }
        }

        public string Text
        {
            get
            {
                if (!Connected) return HasValue ? Port + " = значение " + Value : Port + " = нет связи";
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
        public int PosX;               // J: положение на листе, пиксели
        public int PosY;               // K: положение на листе, пиксели
        public bool HasPosition;       // J/K заполнены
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
        public SheetCatalog Sheets = new SheetCatalog();

        // A..I — данные GNRC, J/K — координаты блока на листе для Studio.
        // Генератор читает только A..I и колонки J/K игнорирует.
        public const int ColumnCount = 11;
        public const int PosXColumn = 9;
        public const int PosYColumn = 10;

        // Раскладка по умолчанию: та же сетка, что рисует DiagramView.
        public const int LayoutNodeWidth = 300;
        public const int LayoutGapX = 48;
        public const int LayoutGapY = 24;
        public const int LayoutPerRow = 6;

        public static readonly string[] Header = new string[]
        {
            "Tип сегмента", "Kоордината", "HаимЭкземпляра", "Bходы", "Bыходы", "Прим", "Kомментарий", "//", "Значение", "X", "Y"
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
            doc.Sheets = SheetCatalog.Load(doc.GnrcPath);
            if (doc.Sheets.Items.Count == 0) doc.Sheets.Ensure("01", false);
            doc.BuildGraph();
            // Позиции, созданные для старой книги, считаются исходными:
            // сами по себе они не делают проект изменённым.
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
            doc.Sheets.Ensure("01", false);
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
                if (row.Length >= ColumnCount) continue;
                string[] wider = new string[ColumnCount];
                for (int c = 0; c < ColumnCount; c++) wider[c] = Field(row, c);
                Rows[r] = wider;
            }
        }

        void CaptureOriginal()
        {
            originalRows.Clear();
            foreach (string[] row in Rows)
            {
                string[] copy = new string[ColumnCount];
                for (int i = 0; i < ColumnCount; i++) copy[i] = Field(row, i);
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
                if (Sheets != null && Sheets.IsDirty) return true;
                if (Rows.Count != originalRows.Count) return true;
                for (int r = 0; r < Rows.Count; r++)
                    for (int c = 0; c < ColumnCount; c++)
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
            string[] row = new string[ColumnCount];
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
            return SuggestCoord("01");
        }

        public string SuggestCoord(string sheet)
        {
            string s = SheetCatalog.IsValidNumber(sheet) ? sheet : "01";
            int max = MaxBlock(s);
            return MakeCoord(s, max + 1);
        }

        public string SheetName(string number)
        {
            return Sheets == null ? "" : Sheets.NameOf(number);
        }

        public string NextSheetNumber()
        {
            return Sheets == null ? "" : Sheets.NextNumber();
        }

        public SheetInfo AddSheet(string number, string name, out string error)
        {
            error = "";
            if (Sheets == null) Sheets = new SheetCatalog();
            return Sheets.Add(number, name, out error);
        }

        public bool RenameSheet(string number, string name, out string error)
        {
            error = "";
            if (Sheets == null) { error = "Нет списка листов"; return false; }
            return Sheets.Rename(number, name, out error);
        }

        public bool DeleteSheet(string number, out string error)
        {
            error = "";
            if (Sheets == null) { error = "Нет списка листов"; return false; }
            foreach (GnrcNode n in AllNodes)
            {
                if (n.Sheet == number)
                {
                    error = "На листе " + number + " есть блоки. Сначала удалите или перенесите их.";
                    return false;
                }
            }
            return Sheets.Remove(number, out error);
        }

        // Перемещение блока по диаграмме: лист и позиция в нём. Номер блока
        // подбирается свободный, существующие координаты не переименовываются.
        public string MoveBlockToIndex(string coord, string sheet, int index, out string error)
        {
            error = "";
            if (!SheetCatalog.IsValidNumber(sheet))
            {
                error = "Неверный номер листа: " + sheet;
                return "";
            }
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return ""; }

            List<GnrcNode> target = new List<GnrcNode>();
            foreach (GnrcNode n in AllNodes)
                if (n.Sheet == sheet && !string.Equals(n.Coord, coord, StringComparison.Ordinal)) target.Add(n);
            target.Sort(CompareNodes);
            if (index < 0) index = 0;
            if (index > target.Count) index = target.Count;

            int number;
            if (target.Count == 0 || index >= target.Count)
            {
                number = MaxBlock(sheet) + 1;
            }
            else
            {
                number = FreeBlockNear(sheet, BlockNumber(target[index].Block), coord);
            }
            if (number < 1 || number > 999)
            {
                error = "На листе " + sheet + " нет свободной координаты";
                return "";
            }

            string targetCoord = MakeCoord(sheet, number);
            if (string.Equals(targetCoord, coord, StringComparison.Ordinal)) return coord;
            if (FindCoord(targetCoord) != null)
            {
                error = "Координата уже есть: " + targetCoord;
                return "";
            }

            PinOutputs(node);
            Rows[node.ExcelRow - 1][1] = targetCoord;
            if (Sheets != null) Sheets.Ensure(sheet, true);
            BuildGraph();
            return targetCoord;
        }

        public bool SetCoord(string coord, string newCoord, out string error)
        {
            error = "";
            string target = newCoord == null ? "" : newCoord.Trim().ToUpperInvariant();
            if (!ValidCoord(target)) { error = "Координата должна быть вида C02001"; return false; }
            GnrcNode node = FindCoord(coord);
            if (node == null) { error = "Блок " + coord + " не найден"; return false; }
            if (string.Equals(target, coord, StringComparison.Ordinal)) return true;
            if (FindCoord(target) != null) { error = "Координата уже есть: " + target; return false; }

            PinOutputs(node);
            Rows[node.ExcelRow - 1][1] = target;
            if (Sheets != null) Sheets.Ensure(target.Substring(1, 2), true);
            BuildGraph();
            return true;
        }

        // Перед сменой координаты закрепляем автоматические имена выходов,
        // иначе связи потребителей, записанные старым Cxxxxx, оборвутся.
        void PinOutputs(GnrcNode node)
        {
            if (node == null || node.ExcelRow < 1 || node.ExcelRow > Rows.Count) return;
            string[] row = Rows[node.ExcelRow - 1];
            string outs = Field(row, 4).Trim();
            if (node.Info.Kind == "builtin")
            {
                if (outs.Length == 0) row[4] = node.Coord;
                return;
            }
            foreach (OutputPort p in node.Outputs)
            {
                if (p.Signal.Length == 0) continue;
                if (!string.Equals(p.Signal, node.Coord + "_" + p.Port, StringComparison.Ordinal)) continue;
                outs = SetOutputText(outs, p.Port, p.Signal);
            }
            row[4] = outs;
        }

        int MaxBlock(string sheet)
        {
            int max = 0;
            foreach (GnrcNode n in AllNodes)
            {
                if (n.Sheet != sheet) continue;
                int value = BlockNumber(n.Block);
                if (value > max) max = value;
            }
            return max;
        }

        static int CompareNodes(GnrcNode a, GnrcNode b)
        {
            int left = BlockNumber(a.Block);
            int right = BlockNumber(b.Block);
            if (left != right) return left.CompareTo(right);
            return string.Compare(a.Coord, b.Coord, StringComparison.Ordinal);
        }

        static int BlockNumber(string block)
        {
            int value;
            return int.TryParse(block, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        static string MakeCoord(string sheet, int number)
        {
            return "C" + sheet + number.ToString("000", CultureInfo.InvariantCulture);
        }

        int FreeBlockNear(string sheet, int candidate, string exceptCoord)
        {
            HashSet<int> used = new HashSet<int>();
            foreach (GnrcNode n in AllNodes)
            {
                if (n.Sheet != sheet || string.Equals(n.Coord, exceptCoord, StringComparison.Ordinal)) continue;
                int value = BlockNumber(n.Block);
                if (value > 0) used.Add(value);
            }
            for (int d = 0; d < 1000; d++)
            {
                int before = candidate - d;
                if (before >= 1 && before <= 999 && !used.Contains(before)) return before;
                int after = candidate + d;
                if (after >= 1 && after <= 999 && !used.Contains(after)) return after;
            }
            return 0;
        }

        // Координата ровно C + 5 цифр: 2 цифры листа + 3 цифры номера блока.
        static bool ValidCoord(string coord)
        {
            if (coord.Length != 6 || coord[0] != 'C') return false;
            for (int i = 1; i < coord.Length; i++)
                if (coord[i] < '0' || coord[i] > '9') return false;
            return true;
        }

        void TrimTrailingEmptyRows()
        {
            while (Rows.Count > 1)
            {
                bool empty = true;
                for (int c = 0; c < ColumnCount; c++) if (Field(Rows[Rows.Count - 1], c).Trim().Length > 0) { empty = false; break; }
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
                    for (int c = 0; c < ColumnCount; c++)
                        if (!string.Equals(Field(Rows[r], c), Field(originalRows[r], c), StringComparison.Ordinal)) { changed = true; break; }
                }
                if (!changed) continue;
                RowUpdate u = new RowUpdate();
                u.Row = r + 1;
                u.Deleted = r >= Rows.Count;
                u.Coord = r < Rows.Count ? Field(Rows[r], 1) : (r < originalRows.Count ? Field(originalRows[r], 1) : "");
                u.Inputs = r < Rows.Count ? Field(Rows[r], 3) : "";
                u.Values = new string[ColumnCount];
                u.OldValues = new string[ColumnCount];
                for (int c = 0; c < ColumnCount; c++)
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
            bool sheetsDirty = Sheets != null && Sheets.IsDirty;
            if (result.Changed == 0 && !IsNew && !sheetsDirty) { result.Ok = true; return result; }

            bool needExcel = result.Changed > 0 || IsNew || !File.Exists(GnrcPath);
            if (needExcel)
            {
                string lockFile = Path.Combine(Path.GetDirectoryName(GnrcPath), "~$" + Path.GetFileName(GnrcPath));
                if (File.Exists(lockFile))
                    throw new Exception("Книга открыта в Excel. Закройте " + Path.GetFileName(GnrcPath) + " и повторите.");

                if (File.Exists(GnrcPath)) result.BackupPath = Backup(backupDir);
                ExcelWriter.ApplyAll(GnrcPath, Rows, IsNew || !File.Exists(GnrcPath));
            }
            if (Sheets != null)
            {
                Sheets.Sync(AllNodes);
                Sheets.Save(GnrcPath);
            }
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

        // C# only for one block: used by the inspector's «C#» button.
        public string GenerateBlockCode(string templatesDir, GnrcNode node)
        {
            if (node == null || node.ExcelRow < 1 || node.ExcelRow > Rows.Count || Rows.Count == 0) return "";
            List<string[]> rows = new List<string[]>();
            rows.Add(Rows[0]);
            rows.Add(Rows[node.ExcelRow - 1]);

            StringWriter writer = new StringWriter();
                    writer.NewLine = Environment.NewLine;
            TextWriter oldError = Console.Error;
            StringWriter errors = new StringWriter();
            Program.Errors = 0;
            Program.TemplatesDir = templatesDir;
            try
            {
                Console.SetError(errors);
                Program.Writer = writer;
                Program.Cmain(rows);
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

            string code = writer.ToString();
            string errorText = errors.ToString();
            if (Program.Errors > 0 && errorText.Length > 0)
            {
                code = code + "\r\n// ОШИБКИ ГЕНЕРАЦИИ:\r\n// " +
                    errorText.Replace("\r\n", "\r\n// ").TrimEnd();
            }
            return code;
        }

        public ExportResult Export(string templatesDir, string outPath)
        {
            return Export(templatesDir, outPath, false);
        }

        public ExportResult Export(string templatesDir, string outPath, bool includeProbe)
        {
            ExportResult result = new ExportResult();
            result.OutputPath = Path.GetFullPath(outPath);
            string dir = Path.GetDirectoryName(result.OutputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            TextWriter oldError = Console.Error;
            StringWriter errors = new StringWriter();
            StringWriter modelCode = new StringWriter();
            modelCode.NewLine = Environment.NewLine;
            Program.Errors = 0;
            Program.TemplatesDir = templatesDir;
            try
            {
                Console.SetError(errors);
                Program.Writer = modelCode;
                try
                {
                    Program.Cmain(Rows);
                }
                catch (Exception ex)
                {
                    errors.WriteLine(ex.Message);
                    Program.Errors++;
                }
                finally
                {
                    try { modelCode.Flush(); } catch { }
                }
            }
            finally
            {
                Console.SetError(oldError);
            }

            try
            {
                using (StreamWriter writer = new StreamWriter(result.OutputPath, false, Encoding.GetEncoding(1251)))
                {
                    writer.NewLine = Environment.NewLine;
                    if (includeProbe) writer.Write(ProbeGenerator.BuildPre(this));
                    writer.Write(modelCode.ToString());
                    if (includeProbe) writer.Write(ProbeGenerator.BuildPost(this));
                }
            }
            catch (Exception ex)
            {
                errors.WriteLine(ex.Message);
                Program.Errors++;
            }

            result.Errors = Program.Errors;
            result.ErrorText = errors.ToString().Trim();
            result.Ok = result.Errors == 0 && File.Exists(result.OutputPath);
            return result;
        }

        // Проверка входов, выходов и построенных связей. Внешние сигналы
        // считаются допустимыми входами и только подсчитываются.
        public ValidationReport Validate()
        {
            ValidationReport report = new ValidationReport();
            Dictionary<string, int> coordCount = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, List<string>> drivers = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            Dictionary<string, List<string>> disabledOutputs = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            // Сначала собираем выходы выключенных блоков: потребитель может стоять
            // в таблице раньше своего выключенного источника.
            foreach (GnrcNode n in AllNodes)
            {
                if (n.Enabled) continue;
                foreach (OutputPort p in n.Outputs)
                {
                    if (p.Signal.Length == 0) continue;
                    List<string> list;
                    if (!disabledOutputs.TryGetValue(p.Signal, out list))
                    {
                        list = new List<string>();
                        disabledOutputs[p.Signal] = list;
                    }
                    list.Add(n.Coord + "." + p.Port);
                }
            }

            foreach (GnrcNode n in AllNodes)
            {
                if (string.IsNullOrEmpty(n.Coord))
                    report.Add("Ошибка", "", "", "блок без координаты");
                else
                {
                    int count;
                    coordCount.TryGetValue(n.Coord, out count);
                    coordCount[n.Coord] = count + 1;
                }
                if (!Ports.Types.ContainsKey(n.Type))
                    report.Add("Ошибка", n.Coord, "", "неизвестный тип блока " + n.Type);
                AddDuplicateIssues(report, n);
                if (!n.Enabled)
                {
                    report.Disabled++;
                    continue;
                }

                foreach (OutputPort p in n.Outputs)
                {
                    if (p.Signal.Length == 0)
                    {
                        report.Add("Ошибка", n.Coord, p.Port, "выход без имени сигнала");
                        continue;
                    }
                    List<string> list;
                    if (!drivers.TryGetValue(p.Signal, out list))
                    {
                        list = new List<string>();
                        drivers[p.Signal] = list;
                    }
                    list.Add(n.Coord + "." + p.Port);
                }

                foreach (InputPort p in n.Inputs)
                {
                    if (p.Signal.Length == 0)
                    {
                        if (p.Inverted)
                            report.Add("Ошибка", n.Coord, p.Port, "у входа указана инверсия @ без сигнала");
                        else if (!p.HasValue)
                            report.Add("Ошибка", n.Coord, p.Port, "вход " + p.Port + " не имеет связи");
                        continue;
                    }
                    if (p.Signal.StartsWith("@", StringComparison.Ordinal))
                        report.Add("Ошибка", n.Coord, p.Port, "двойная инверсия @ у входа");
                    if (p.Kind == "expression" || p.Kind == "constant") continue;
                    if (p.Kind == "multiple")
                    {
                        report.Add("Ошибка", n.Coord, p.Port,
                            "на входе несколько источников сигнала " + p.Signal);
                    }
                    else if (p.Kind == "external")
                    {
                        List<string> disabled;
                        if (disabledOutputs.TryGetValue(p.Signal, out disabled))
                            report.Add("Ошибка", n.Coord, p.Port,
                                "источник " + string.Join(", ", disabled.ToArray()) + " выключен");
                    }
                    foreach (GnrcNode producer in p.Producers)
                    {
                        if (producer == n)
                        {
                            report.Add("Предупреждение", n.Coord, p.Port,
                                "вход связан с собственным выходом");
                            break;
                        }
                    }
                }
            }

            foreach (KeyValuePair<string, int> kv in coordCount)
            {
                if (kv.Value > 1)
                    report.Add("Ошибка", kv.Key, "", "координата встречается " + kv.Value + " раза");
            }

            foreach (KeyValuePair<string, List<string>> kv in drivers)
            {
                if (kv.Value.Count < 2) continue;
                report.Add("Ошибка", "", "",
                    "выход " + string.Join(", ", kv.Value.ToArray()) + " имеет один сигнал " + kv.Key +
                    " — выход не должен идти на выход");
            }

            foreach (GnrcEdge e in Edges)
            {
                if (e.FromNode == null || e.ToNode == null)
                {
                    report.Add("Ошибка", e.To, e.ToPort, "связь ссылается на отсутствующий блок");
                    continue;
                }
                OutputPort output = e.FromNode.FindOutput(e.FromPort);
                InputPort input = e.ToNode.FindInput(e.ToPort);
                if (output == null)
                    report.Add("Ошибка", e.From, e.FromPort, "у блока нет такого выхода");
                if (input == null)
                    report.Add("Ошибка", e.To, e.ToPort, "у блока нет такого входа");
                if (output != null && input != null &&
                    (!string.Equals(output.Signal, e.Signal, StringComparison.Ordinal) ||
                     !string.Equals(input.Signal, e.Signal, StringComparison.Ordinal)))
                    report.Add("Ошибка", e.To, e.ToPort, "сигнал связи не совпадает с входом или выходом");
                if (e.From == e.To)
                    report.Add("Предупреждение", e.To, e.ToPort, "связь блока с самим собой");
            }

            report.Externals = Externals.Count;
            CheckBrokenLinks(report, disabledOutputs);
            CheckCycles(report);
            return report;
        }

        // Ссылка на сигнал вида C02001 или C02001_PORT, у которого нет
        // включённого источника, — почти всегда оборванная связь.
        void CheckBrokenLinks(ValidationReport report, Dictionary<string, List<string>> disabledOutputs)
        {
            foreach (ExternalSignal ext in Externals)
            {
                if (!LooksLikeBlockSignal(ext.Signal)) continue;
                if (disabledOutputs.ContainsKey(ext.Signal)) continue;
                int count = Math.Min(ext.Consumers.Count, ext.ConsumerNodes.Count);
                for (int i = 0; i < count; i++)
                {
                    if (!ext.ConsumerNodes[i].Enabled) continue;
                    report.Add("Ошибка", ext.ConsumerNodes[i].Coord, ext.Consumers[i].Port,
                        "нет источника сигнала " + ext.Signal);
                }
            }
        }

        static bool LooksLikeBlockSignal(string signal)
        {
            if (signal == null || signal.Length < 6 || signal[0] != 'C') return false;
            for (int i = 1; i <= 5; i++)
                if (signal[i] < '0' || signal[i] > '9') return false;
            return signal.Length == 6 || signal[6] == '_';
        }

        // Длинные циклы. Это предупреждение, а не ошибка: обратные связи
        // в FB-диаграммах бывают штатными.
        void CheckCycles(ValidationReport report)
        {
            if (Edges.Count == 0) return;
            Dictionary<string, List<GnrcEdge>> outgoing =
                new Dictionary<string, List<GnrcEdge>>(StringComparer.Ordinal);
            foreach (GnrcEdge edge in Edges)
            {
                if (edge.FromNode == null || edge.ToNode == null) continue;
                if (!edge.FromNode.Enabled || !edge.ToNode.Enabled) continue;
                if (string.Equals(edge.From, edge.To, StringComparison.Ordinal)) continue;
                List<GnrcEdge> list;
                if (!outgoing.TryGetValue(edge.From, out list))
                {
                    list = new List<GnrcEdge>();
                    outgoing[edge.From] = list;
                }
                list.Add(edge);
            }

            Dictionary<string, int> state = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
            List<string> stack = new List<string>();
            Action<string> visit = null;
            visit = delegate(string id)
            {
                state[id] = 1;
                stack.Add(id);
                List<GnrcEdge> list;
                if (outgoing.TryGetValue(id, out list))
                {
                    foreach (GnrcEdge edge in list)
                    {
                        int next;
                        if (!state.TryGetValue(edge.To, out next))
                            visit(edge.To);
                        else if (next == 1)
                        {
                            int start = stack.IndexOf(edge.To);
                            if (start < 0) continue;
                            List<string> cycle = stack.GetRange(start, stack.Count - start);
                            cycle.Add(edge.To);
                            List<string> key = new List<string>(cycle);
                            key.Sort(StringComparer.Ordinal);
                            string keyText = string.Join("|", key.ToArray());
                            if (!reported.Add(keyText)) continue;
                            List<string> coords = new List<string>();
                            foreach (string item in cycle)
                            {
                                GnrcNode node;
                                if (byId.TryGetValue(item, out node)) coords.Add(node.Coord);
                                else coords.Add(item);
                            }
                            report.Add("Предупреждение", edge.ToNode.Coord, edge.ToPort,
                                "цикл связей: " + string.Join(" → ", coords.ToArray()));
                        }
                    }
                }
                stack.RemoveAt(stack.Count - 1);
                state[id] = 2;
            };

            foreach (GnrcNode node in Nodes)
            {
                int stateValue;
                if (!state.TryGetValue(node.Id, out stateValue))
                    visit(node.Id);
            }
        }

        // Повторы имён портов в одной строке: словарь при разборе молча
        // оставляет последнее значение, поэтому проверяем исходный текст.
        void AddDuplicateIssues(ValidationReport report, GnrcNode node)
        {
            if (node == null || node.ExcelRow < 1 || node.ExcelRow > Rows.Count) return;
            string[] row = Rows[node.ExcelRow - 1];
            bool named = node.Info == null || node.Info.Kind != "builtin";
            if (named)
                DuplicateKeys(report, node.Coord, Field(row, 3),
                    "вход {0} задан несколько раз");
            DuplicateKeys(report, node.Coord, Field(row, 8),
                "значение входа {0} задано несколько раз");
            if (named)
                DuplicateOutputs(report, node.Coord, Field(row, 4));
        }

        static void DuplicateKeys(ValidationReport report, string coord, string text, string message)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return;
            foreach (string raw in text.Split(','))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq).Trim();
                if (key.Length == 0) continue;
                if (!seen.Add(key) && reported.Add(key))
                    report.Add("Ошибка", coord, key, string.Format(message, key));
            }
        }

        static void DuplicateOutputs(ValidationReport report, string coord, string text)
        {
            // Повторно использовать один выход шаблона для разных сигналов
            // (например, LEVEL=L,LP-MPV=L) допустимо: это fan-out. Ошибка —
            // только когда один и тот же выходной сигнал задан дважды.
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return;
            foreach (string raw in text.Split(','))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string signal = part.Substring(0, eq).Trim();
                if (signal.Length == 0) continue;
                if (!seen.Add(signal) && reported.Add(signal))
                    report.Add("Ошибка", coord, signal, "выход " + signal + " задан несколько раз");
            }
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
                // C + 2 цифры листа + 3 цифры номера блока: C02001 → лист 02, блок 001.
                node.Sheet = coord.Length >= 6 && coord[0] == 'C' ? coord.Substring(1, 2) : "";
                node.Block = coord.Length >= 6 ? coord.Substring(coord.Length - 3) : "";

                int px, py;
                if (int.TryParse(Field(row, PosXColumn).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out px) &&
                    int.TryParse(Field(row, PosYColumn).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out py))
                {
                    node.PosX = Math.Max(0, px);
                    node.PosY = Math.Max(0, py);
                    node.HasPosition = true;
                }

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
            AssignMissingPositions();
            if (Sheets != null) Sheets.Sync(AllNodes);
        }

        // Блок без J/K получает место в сетке своего листа; позиция сразу
        // пишется в строку, чтобы сохраниться при первом же сохранении.
        void AssignMissingPositions()
        {
            SortedDictionary<string, List<GnrcNode>> groups = new SortedDictionary<string, List<GnrcNode>>(StringComparer.Ordinal);
            foreach (GnrcNode n in AllNodes)
            {
                List<GnrcNode> list;
                if (!groups.TryGetValue(n.Sheet, out list)) { list = new List<GnrcNode>(); groups[n.Sheet] = list; }
                list.Add(n);
            }

            foreach (List<GnrcNode> nodes in groups.Values)
            {
                nodes.Sort(CompareForLayout);
                int startY = 0;
                foreach (GnrcNode n in nodes)
                    if (n.HasPosition)
                    {
                        int bottom = n.PosY + EstimateHeight(n) + LayoutGapY;
                        if (bottom > startY) startY = bottom;
                    }

                double x = 0;
                double y = startY;
                double rowHeight = 0;
                int col = 0;
                foreach (GnrcNode n in nodes)
                {
                    if (n.HasPosition) continue;
                    n.PosX = (int)Math.Round(x);
                    n.PosY = (int)Math.Round(y);
                    n.HasPosition = true;
                    WritePosition(n);
                    rowHeight = Math.Max(rowHeight, EstimateHeight(n));
                    col++;
                    if (col >= LayoutPerRow)
                    {
                        col = 0;
                        x = 0;
                        y += rowHeight + LayoutGapY;
                        rowHeight = 0;
                    }
                    else
                    {
                        x += LayoutNodeWidth + LayoutGapX;
                    }
                }
            }
        }

        void WritePosition(GnrcNode n)
        {
            if (n.ExcelRow < 1 || n.ExcelRow > Rows.Count) return;
            string[] row = Rows[n.ExcelRow - 1];
            if (row.Length < ColumnCount) { Array.Resize(ref row, ColumnCount); Rows[n.ExcelRow - 1] = row; }
            row[PosXColumn] = n.PosX.ToString(CultureInfo.InvariantCulture);
            row[PosYColumn] = n.PosY.ToString(CultureInfo.InvariantCulture);
        }

        static int EstimateHeight(GnrcNode n)
        {
            int meta = n.Enabled ? 0 : 1;
            meta += n.Params.Count;
            meta += n.State.Count > 4 ? 1 : n.State.Count;
            int pins = Math.Max(Math.Max(n.Inputs.Count, n.Outputs.Count), 1);
            return 34 + meta * 14 + pins * 18 + 14;
        }

        static int CompareForLayout(GnrcNode a, GnrcNode b)
        {
            int ba, bb;
            int.TryParse(a.Block, NumberStyles.Integer, CultureInfo.InvariantCulture, out ba);
            int.TryParse(b.Block, NumberStyles.Integer, CultureInfo.InvariantCulture, out bb);
            if (ba != bb) return ba.CompareTo(bb);
            int c = string.Compare(a.Coord, b.Coord, StringComparison.Ordinal);
            if (c != 0) return c;
            return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
        }

        public bool SetPosition(string coord, int x, int y, out string error)
        {
            error = "";
            GnrcNode n = FindCoord(coord);
            if (n == null) { error = "Блок " + coord + " не найден"; return false; }
            if (n.ExcelRow < 1 || n.ExcelRow > Rows.Count) { error = "Строка блока " + coord + " вне таблицы"; return false; }
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            string[] row = Rows[n.ExcelRow - 1];
            if (row.Length < ColumnCount) { Array.Resize(ref row, ColumnCount); Rows[n.ExcelRow - 1] = row; }
            row[PosXColumn] = x.ToString(CultureInfo.InvariantCulture);
            row[PosYColumn] = y.ToString(CultureInfo.InvariantCulture);
            BuildGraph();
            return true;
        }

        public int GetPosX(string coord)
        {
            GnrcNode n = FindCoord(coord);
            return n == null ? 0 : n.PosX;
        }

        public int GetPosY(string coord)
        {
            GnrcNode n = FindCoord(coord);
            return n == null ? 0 : n.PosY;
        }

        // Автоматическая раскладка по связям: последовательная цепочка —
        // слева направо, параллельные ветви — друг под другом, по слоям.
        public int ArrangeByConnections()
        {
            int changed = 0;
            SortedDictionary<string, List<GnrcNode>> groups = new SortedDictionary<string, List<GnrcNode>>(StringComparer.Ordinal);
            foreach (GnrcNode n in AllNodes)
            {
                List<GnrcNode> list;
                if (!groups.TryGetValue(n.Sheet, out list)) { list = new List<GnrcNode>(); groups[n.Sheet] = list; }
                list.Add(n);
            }

            foreach (List<GnrcNode> nodes in groups.Values)
            {
                int count = nodes.Count;
                if (count == 0) continue;
                nodes.Sort(CompareForLayout);
                Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < count; i++) index[nodes[i].Id] = i;

                List<int>[] next = new List<int>[count];
                int[] indegree = new int[count];
                int[] layer = new int[count];
                for (int i = 0; i < count; i++) next[i] = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    foreach (GnrcEdge e in nodes[i].OutEdges)
                    {
                        int j;
                        if (!index.TryGetValue(e.To, out j)) continue;   // связь на другой лист
                        next[i].Add(j);
                        indegree[j]++;
                    }
                }

                Queue<int> queue = new Queue<int>();
                for (int i = 0; i < count; i++) if (indegree[i] == 0) queue.Enqueue(i);
                bool[] done = new bool[count];
                int maxLayer = 0;
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    done[i] = true;
                    if (layer[i] > maxLayer) maxLayer = layer[i];
                    foreach (int j in next[i])
                    {
                        if (!done[j] && layer[j] < layer[i] + 1) layer[j] = layer[i] + 1;
                        indegree[j]--;
                        if (indegree[j] == 0) queue.Enqueue(j);
                    }
                }
                // Циклы: всё, что осталось, ставим следующим слоем.
                for (int i = 0; i < count; i++)
                    if (!done[i]) layer[i] = maxLayer + 1;

                int[] columnY = new int[count];
                for (int i = 0; i < count; i++)
                {
                    int l = layer[i];
                    if (l < 0) l = 0;
                    if (l >= count) l = count - 1;
                    int x = l * (LayoutNodeWidth + LayoutGapX);
                    int y = columnY[l];
                    if (nodes[i].PosX != x || nodes[i].PosY != y || !nodes[i].HasPosition) changed++;
                    nodes[i].PosX = x;
                    nodes[i].PosY = y;
                    nodes[i].HasPosition = true;
                    WritePosition(nodes[i]);
                    columnY[l] += EstimateHeight(nodes[i]) + LayoutGapY;
                }
            }

            BuildGraph();
            return changed;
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
            return index < row.Length && row[index] != null ? row[index] : "";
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
                if (clearRows > 0) ws.Range["A1:K" + clearRows.ToString()].ClearContents();

                if (rows.Count > 0)
                {
                    if (Field(rows[0], GnrcDocument.PosXColumn).Trim().Length == 0) rows[0][GnrcDocument.PosXColumn] = "X";
                    if (Field(rows[0], GnrcDocument.PosYColumn).Trim().Length == 0) rows[0][GnrcDocument.PosYColumn] = "Y";
                }
                for (int r = 0; r < rows.Count; r++)
                {
                    string[] row = rows[r];
                    for (int c = 0; c < GnrcDocument.ColumnCount; c++)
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
