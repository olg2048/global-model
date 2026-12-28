using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace GnrcStudio
{
    // Шаблон или экземпляр из экспорта АСУСИМ (JSON верхней команды меню).
    public class AsusimTemplateInfo
    {
        public int Id;
        public string Name = "";
        public List<string> Inputs = new List<string>();
        public List<string> Outputs = new List<string>();
        public List<string> Externals = new List<string>();
    }

    public class AsusimInputExt
    {
        public bool IsConstant;
        public string Value = "";
    }

    public class AsusimInstanceInfo
    {
        public int Id;
        public string Name = "";
        public int TemplateId = -1;
        public string TemplateName = "";
        public List<string> Inputs = new List<string>();
        public List<string> Outputs = new List<string>();
        public List<string> Externals = new List<string>();
        public Dictionary<string, string> InputMap = new Dictionary<string, string>(StringComparer.Ordinal);
        public Dictionary<string, AsusimInputExt> InputMapExt = new Dictionary<string, AsusimInputExt>(StringComparer.Ordinal);
        public bool HasTemplate;

        public string Display
        {
            get { return Name.Length > 0 ? Name : "(без имени #" + Id.ToString(CultureInfo.InvariantCulture) + ")"; }
        }
    }

    // Связь: либо сигнал источника → вход приёмника, либо константа на входе.
    public class AsusimConnection
    {
        public string Source = "";
        public string SourceSignal = "";
        public string Target = "";
        public string TargetPort = "";
        public bool IsConstant;
        public string ConstantValue = "";

        public string KindText
        {
            get { return IsConstant ? "константа" : "связь"; }
        }
    }

    // Импорт экспорта АСУСИМ и построение полного отчёта по связям.
    public class AsusimExport
    {
        public string FilePath = "";
        public List<AsusimTemplateInfo> Templates = new List<AsusimTemplateInfo>();
        public List<AsusimInstanceInfo> Instances = new List<AsusimInstanceInfo>();
        public List<AsusimConnection> Connections = new List<AsusimConnection>();
        readonly Dictionary<string, string> signalOwner = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, AsusimInputExt> inputPorts = new Dictionary<string, AsusimInputExt>();
        readonly Dictionary<string, List<string>> inputPortOwners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        readonly Dictionary<string, List<string>> outputPortOwners = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public static AsusimExport Load(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new FileNotFoundException("Файл экспорта АСУСИМ не найден.", path);
            string text = File.ReadAllText(path, Encoding.UTF8);
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(text);
            if (root == null) throw new InvalidOperationException("Пустой экспорт АСУСИМ.");

            AsusimExport result = new AsusimExport();
            result.FilePath = path;
            List<AsusimTemplateInfo> templates = new List<AsusimTemplateInfo>();
            Dictionary<int, AsusimTemplateInfo> byId = new Dictionary<int, AsusimTemplateInfo>();
            foreach (Dictionary<string, object> raw in Objects(root, "ControlLogicTemplates"))
            {
                AsusimTemplateInfo t = new AsusimTemplateInfo();
                t.Id = ToInt(raw, "Id", 0);
                t.Name = ToStringValue(raw, "Name");
                Dictionary<string, object> cfg = ConfigObject(raw);
                foreach (string s in StringItems(cfg, "inputs")) AddUnique(t.Inputs, s);
                foreach (string s in DictKeys(cfg, "outputs")) AddUnique(t.Outputs, s);
                foreach (string s in DictKeys(cfg, "externals")) AddUnique(t.Externals, s);
                templates.Add(t);
                byId[t.Id] = t;
            }
            result.Templates = templates;

            foreach (Dictionary<string, object> raw in Objects(root, "ControlLogicInstances"))
            {
                AsusimInstanceInfo inst = new AsusimInstanceInfo();
                inst.Id = ToInt(raw, "Id", 0);
                inst.Name = ToStringValue(raw, "Name");
                object tid = raw.ContainsKey("IdLogicTemplate") ? raw["IdLogicTemplate"] : null;
                if (tid != null && !(tid is string && ((string)tid).Length == 0))
                {
                    try { inst.TemplateId = Convert.ToInt32(tid, CultureInfo.InvariantCulture); } catch { inst.TemplateId = -1; }
                }
                AsusimTemplateInfo tpl = null;
                if (inst.TemplateId >= 0) byId.TryGetValue(inst.TemplateId, out tpl);
                inst.HasTemplate = tpl != null;
                inst.TemplateName = tpl != null ? tpl.Name : (inst.TemplateId >= 0 ? "(шаблон #" + inst.TemplateId.ToString(CultureInfo.InvariantCulture) + " не найден)" : "");
                if (tpl != null)
                {
                    foreach (string s in tpl.Inputs) AddUnique(inst.Inputs, s);
                    foreach (string s in tpl.Outputs) AddUnique(inst.Outputs, s);
                    foreach (string s in tpl.Externals) AddUnique(inst.Externals, s);
                }
                Dictionary<string, object> cfg = ConfigObject(raw);
                foreach (KeyValuePair<string, object> kv in Dict(cfg, "input_map"))
                {
                    string value = kv.Value == null ? "" : Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
                    inst.InputMap[kv.Key] = value;
                    AddUnique(inst.Inputs, kv.Key);
                }
                foreach (KeyValuePair<string, object> kv in Dict(cfg, "input_map_ext"))
                {
                    AsusimInputExt ext = new AsusimInputExt();
                    Dictionary<string, object> d = kv.Value as Dictionary<string, object>;
                    if (d != null)
                    {
                        object flag;
                        if (d.TryGetValue("Item1", out flag) && flag != null) ext.IsConstant = Convert.ToBoolean(flag, CultureInfo.InvariantCulture);
                        object val;
                        if (d.TryGetValue("Item2", out val) && val != null) ext.Value = FormatValue(val);
                    }
                    inst.InputMapExt[kv.Key] = ext;
                }
                foreach (string s in DictKeys(cfg, "outputs")) AddUnique(inst.Outputs, s);
                foreach (string s in DictKeys(cfg, "externals")) AddUnique(inst.Externals, s);
                result.Instances.Add(inst);
            }

            result.BuildConnections();
            return result;
        }

        void BuildConnections()
        {
            signalOwner.Clear();
            inputPorts.Clear();
            inputPortOwners.Clear();
            outputPortOwners.Clear();
            Connections.Clear();

            foreach (AsusimInstanceInfo inst in Instances)
            {
                if (inst.Name.Length == 0) continue;
                foreach (string port in inst.Outputs)
                {
                    string sig = inst.Name + "_" + port;
                    if (!signalOwner.ContainsKey(sig)) signalOwner[sig] = inst.Name + "." + port;
                    AddOwner(outputPortOwners, port, inst.Name);
                }
                foreach (string port in inst.Externals)
                {
                    string sig = inst.Name + "_" + port;
                    if (!signalOwner.ContainsKey(sig)) signalOwner[sig] = inst.Name + "." + port;
                }
                foreach (string port in inst.Inputs)
                    AddOwner(inputPortOwners, port, inst.Name);
            }

            foreach (AsusimInstanceInfo inst in Instances)
            {
                List<string> keys = new List<string>(inst.InputMap.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (string port in keys)
                {
                    string value = (inst.InputMap[port] ?? "").Trim();
                    AsusimInputExt ext = null;
                    inst.InputMapExt.TryGetValue(port, out ext);
                    AsusimConnection c = new AsusimConnection();
                    c.Target = inst.Display + "." + port;
                    c.TargetPort = port;
                    if (value.Length == 0 || value == "_Не используется")
                    {
                        if (ext != null && ext.IsConstant)
                        {
                            c.IsConstant = true;
                            c.ConstantValue = ext.Value;
                            Connections.Add(c);
                        }
                    }
                    else
                    {
                        c.SourceSignal = value;
                        string owner;
                        c.Source = signalOwner.TryGetValue(value, out owner) ? owner : value;
                        Connections.Add(c);
                    }
                }
            }
            Connections.Sort(delegate(AsusimConnection a, AsusimConnection b)
            {
                int c = string.Compare(a.Target, b.Target, StringComparison.Ordinal);
                if (c != 0) return c;
                c = string.Compare(a.SourceSignal, b.SourceSignal, StringComparison.Ordinal);
                return c;
            });
        }

        public string BuildReport(GnrcDocument doc)
        {
            return BuildReport(doc, doc != null);
        }

        // onlyProject=true оставляет только связи и устройства, относящиеся
        // к внешним сигналам проекта (то, что запрашивают FB-схемы).
        public string BuildReport(GnrcDocument doc, bool onlyProject)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("АСУСИМ: экспорт " + Path.GetFileName(FilePath));
            bool filtered = onlyProject && doc != null;
            List<string> projectSignals = doc != null ? ProjectExternalSignals(doc) : new List<string>();
            HashSet<string> projSet = new HashSet<string>(projectSignals, StringComparer.Ordinal);
            List<AsusimConnection> shownConnections = new List<AsusimConnection>();
            foreach (AsusimConnection c in Connections)
            {
                if (!filtered || RelevantConnection(c, projSet)) shownConnections.Add(c);
            }
            int totalLinks = 0, totalConstants = 0;
            foreach (AsusimConnection c in Connections)
            {
                if (c.IsConstant) totalConstants++;
                else if (c.SourceSignal.Length > 0) totalLinks++;
            }
            int links = 0, constants = 0;
            foreach (AsusimConnection c in shownConnections)
            {
                if (c.IsConstant) constants++;
                else if (c.SourceSignal.Length > 0) links++;
            }
            sb.AppendLine("Шаблонов: " + Templates.Count.ToString(CultureInfo.InvariantCulture) +
                " · экземпляров: " + Instances.Count.ToString(CultureInfo.InvariantCulture) +
                " · связей: " + links.ToString(CultureInfo.InvariantCulture) +
                " · констант: " + constants.ToString(CultureInfo.InvariantCulture));
            if (filtered)
                sb.AppendLine("Показаны только связи и устройства по сигналам проекта (в экспорте всего связей: " +
                    totalLinks.ToString(CultureInfo.InvariantCulture) + ", констант: " + totalConstants.ToString(CultureInfo.InvariantCulture) + ").");
            sb.AppendLine();
            sb.AppendLine("СВЯЗИ");
            if (shownConnections.Count == 0) sb.AppendLine("  (связей нет)");
            foreach (AsusimConnection c in shownConnections)
            {
                if (c.IsConstant)
                {
                    sb.AppendLine("  " + c.Target + "  =  " + c.ConstantValue + "  (константа)");
                }
                else if (c.SourceSignal.Length == 0)
                {
                    sb.AppendLine("  " + c.Target + "  —  не используется");
                }
                else
                {
                    sb.AppendLine("  " + c.Source + "  →  " + c.Target + "   [" + c.SourceSignal + "]");
                }
            }
            sb.AppendLine();

            sb.AppendLine("УСТРОЙСТВА И СИГНАЛЫ");
            HashSet<string> relevant = new HashSet<string>(StringComparer.Ordinal);
            if (!filtered)
            {
                foreach (AsusimInstanceInfo inst in Instances)
                    if (inst.HasTemplate && inst.Name.Length > 0) relevant.Add(inst.Name);
            }
            foreach (AsusimConnection c in shownConnections)
            {
                AddInstanceFromDisplay(relevant, c.Target);
                AddInstanceFromDisplay(relevant, c.Source);
                if (c.SourceSignal.Length > 0 && signalOwner.ContainsKey(c.SourceSignal))
                    AddInstanceFromDisplay(relevant, signalOwner[c.SourceSignal]);
            }
            if (filtered)
            {
                foreach (AsusimInstanceInfo inst in Instances)
                {
                    if (inst.Name.Length == 0) continue;
                    bool hit = false;
                    foreach (string port in inst.Outputs)
                        if (projSet.Contains(inst.Name + "_" + port)) hit = true;
                    foreach (string port in inst.Externals)
                        if (projSet.Contains(inst.Name + "_" + port)) hit = true;
                    foreach (string port in inst.Inputs)
                        if (projSet.Contains(port)) hit = true;
                    if (hit) relevant.Add(inst.Name);
                }
            }
            List<AsusimInstanceInfo> sorted = new List<AsusimInstanceInfo>(Instances);
            sorted.Sort(delegate(AsusimInstanceInfo a, AsusimInstanceInfo b)
            {
                int c = string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                if (c != 0) return c;
                return a.Id.CompareTo(b.Id);
            });
            int shown = 0;
            foreach (AsusimInstanceInfo inst in sorted)
            {
                if (!relevant.Contains(inst.Name)) continue;
                if (inst.Name.Length == 0) continue;
                shown++;
                sb.AppendLine("  " + inst.Name + "  [" + (inst.TemplateName.Length > 0 ? inst.TemplateName : "без шаблона") + "]  (Id " + inst.Id.ToString(CultureInfo.InvariantCulture) + ")");
                List<string> inKeys = new List<string>(inst.InputMap.Keys);
                inKeys.Sort(StringComparer.Ordinal);
                foreach (string port in inKeys)
                {
                    string value = (inst.InputMap[port] ?? "").Trim();
                    AsusimInputExt ext = null;
                    inst.InputMapExt.TryGetValue(port, out ext);
                    if (value.Length == 0 || value == "_Не используется")
                    {
                        if (ext != null && ext.IsConstant)
                            sb.AppendLine("    вход " + port + " = константа " + ext.Value);
                        else
                            sb.AppendLine("    вход " + port + " — не используется");
                    }
                    else
                    {
                        string owner;
                        string extra = signalOwner.TryGetValue(value, out owner) ? " (" + owner + ")" : "";
                        sb.AppendLine("    вход " + port + " ← " + value + extra);
                    }
                }
                foreach (string port in inst.Outputs)
                {
                    sb.AppendLine("    выход " + port + " → " + inst.Name + "_" + port);
                }
                foreach (string port in inst.Externals)
                {
                    sb.AppendLine("    внешний " + port + " → " + inst.Name + "_" + port);
                }
            }
            int others = 0;
            foreach (AsusimInstanceInfo inst in Instances)
                if (inst.Name.Length > 0 && !relevant.Contains(inst.Name)) others++;
            if (others > 0)
                sb.AppendLine((filtered ? "  Прочих экземпляров экспорта: " : "  Прочих экземпляров без связей и шаблона: ") + others.ToString(CultureInfo.InvariantCulture));
            if (shown == 0) sb.AppendLine("  (нет подходящих экземпляров)");
            sb.AppendLine();

            if (doc != null)
            {
                sb.AppendLine("ПРОВЕРКА СИГНАЛОВ ПРОЕКТА");
                int found = 0;
                foreach (string name in projectSignals)
                {
                    List<string> lines = new List<string>();
                    string owner;
                    if (signalOwner.TryGetValue(name, out owner))
                    {
                        List<string> targets = new List<string>();
                        foreach (AsusimConnection c in Connections)
                            if (!c.IsConstant && string.Equals(c.SourceSignal, name, StringComparison.Ordinal)) targets.Add(c.Target);
                        string line = owner + " → " + name;
                        if (targets.Count > 0) line += " → " + string.Join(", ", targets.ToArray());
                        lines.Add("источник " + line);
                    }
                    List<string> outOwners;
                    if (outputPortOwners.TryGetValue(name, out outOwners))
                    {
                        foreach (string instName in outOwners)
                        {
                            string global = instName + "_" + name;
                            List<string> targets = new List<string>();
                            foreach (AsusimConnection c in Connections)
                                if (!c.IsConstant && string.Equals(c.SourceSignal, global, StringComparison.Ordinal)) targets.Add(c.Target);
                            string line = instName + "." + name + " → " + global;
                            if (targets.Count > 0) line += " → " + string.Join(", ", targets.ToArray());
                            lines.Add("выход " + line);
                        }
                    }
                    List<string> inOwners;
                    if (inputPortOwners.TryGetValue(name, out inOwners))
                    {
                        foreach (string instName in inOwners)
                        {
                            string mapping = "";
                            foreach (AsusimConnection c in Connections)
                            {
                                if (c.Target != instName + "." + name) continue;
                                if (c.IsConstant) mapping = " = константа " + c.ConstantValue;
                                else if (c.SourceSignal.Length > 0 && c.SourceSignal != name) mapping = " ← " + c.SourceSignal;
                                else if (c.SourceSignal == name) mapping = " ← " + name;
                                break;
                            }
                            lines.Add("вход " + instName + "." + name + mapping);
                        }
                    }
                    if (lines.Count == 0)
                    {
                        sb.AppendLine("  [нет в АСУСИМ] " + name);
                    }
                    else
                    {
                        found++;
                        sb.AppendLine("  [есть] " + name + " — " + string.Join("; ", lines.ToArray()));
                    }
                }
                sb.AppendLine("Итого сигналов проекта: " + projectSignals.Count.ToString(CultureInfo.InvariantCulture) +
                    " · найдено в АСУСИМ: " + found.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        static bool RelevantConnection(AsusimConnection c, HashSet<string> proj)
        {
            if (c.IsConstant) return proj.Contains(c.TargetPort);
            if (c.SourceSignal.Length == 0) return false;
            if (proj.Contains(c.SourceSignal)) return true;
            if (proj.Contains(c.TargetPort)) return true;
            int dot = c.Source.IndexOf('.');
            if (dot > 0 && proj.Contains(c.Source.Substring(dot + 1))) return true;
            return false;
        }

        static List<string> ProjectExternalSignals(GnrcDocument doc)
        {
            SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (ExternalSignal ext in doc.Externals)
                if (ext != null && !string.IsNullOrEmpty(ext.Signal)) names.Add(NormalizeSignal(ext.Signal));
            foreach (GnrcNode node in doc.Nodes)
            {
                if (node == null || !node.Enabled) continue;
                foreach (OutputPort o in node.Outputs)
                {
                    if (o == null || string.IsNullOrEmpty(o.Signal)) continue;
                    if (o.Signal.IndexOf('-') >= 0) names.Add(NormalizeSignal(o.Signal));
                }
            }
            List<string> result = new List<string>(names);
            return result;
        }

        static string NormalizeSignal(string s)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("@", StringComparison.Ordinal)) s = s.Substring(1);
            return s.Replace("-", "_");
        }

        static void AddInstanceFromDisplay(HashSet<string> set, string display)
        {
            if (string.IsNullOrEmpty(display)) return;
            int dot = display.IndexOf('.');
            if (dot > 0) set.Add(display.Substring(0, dot));
        }

        static void AddOwner(Dictionary<string, List<string>> map, string port, string owner)
        {
            List<string> list;
            if (!map.TryGetValue(port, out list)) { list = new List<string>(); map[port] = list; }
            if (!list.Contains(owner)) list.Add(owner);
        }

        static void AddUnique(List<string> list, string value)
        {
            if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value);
        }

        static IEnumerable<Dictionary<string, object>> Objects(Dictionary<string, object> root, string key)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            object value;
            if (!root.TryGetValue(key, out value) || value == null) return list;
            IEnumerable items = value as IEnumerable;
            if (items == null || value is string) return list;
            foreach (object item in items)
            {
                Dictionary<string, object> d = item as Dictionary<string, object>;
                if (d != null) list.Add(d);
            }
            return list;
        }

        static Dictionary<string, object> ConfigObject(Dictionary<string, object> raw)
        {
            object value;
            if (!raw.TryGetValue("Config", out value) || value == null) return new Dictionary<string, object>();
            Dictionary<string, object> direct = value as Dictionary<string, object>;
            if (direct != null) return direct;
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(text)) return new Dictionary<string, object>();
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                return ser.Deserialize<Dictionary<string, object>>(text) ?? new Dictionary<string, object>();
            }
            catch
            {
                return new Dictionary<string, object>();
            }
        }

        static Dictionary<string, object> Dict(Dictionary<string, object> d, string key)
        {
            object value;
            if (!d.TryGetValue(key, out value) || value == null) return new Dictionary<string, object>();
            return value as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        static IEnumerable<string> DictKeys(Dictionary<string, object> d, string key)
        {
            return Dict(d, key).Keys;
        }

        static IEnumerable<string> StringItems(Dictionary<string, object> d, string key)
        {
            List<string> result = new List<string>();
            object value;
            if (!d.TryGetValue(key, out value) || value == null) return result;
            IEnumerable items = value as IEnumerable;
            if (items == null || value is string) return result;
            foreach (object item in items)
            {
                if (item == null) continue;
                Dictionary<string, object> obj = item as Dictionary<string, object>;
                if (obj != null)
                {
                    object n;
                    if (obj.TryGetValue("Name", out n) && n != null) result.Add(Convert.ToString(n, CultureInfo.InvariantCulture));
                }
                else result.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
            }
            return result;
        }

        static int ToInt(Dictionary<string, object> d, string key, int fallback)
        {
            object value;
            if (!d.TryGetValue(key, out value) || value == null) return fallback;
            try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        static string ToStringValue(Dictionary<string, object> d, string key)
        {
            object value;
            if (!d.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        static string FormatValue(object value)
        {
            if (value == null) return "";
            if (value is double || value is float || value is decimal)
            {
                double d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (Math.Abs(d - Math.Round(d)) < 1e-12) return Math.Round(d).ToString("0", CultureInfo.InvariantCulture);
                return d.ToString("G15", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
    }
}
