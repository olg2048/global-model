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

    public class AsusimAutoBindChange
    {
        public string Instance = "";
        public string Port = "";
        public string Value = "";
        public string OldValue = "";
        public string Kind = "";
    }

    public class AsusimAutoBindResult
    {
        public string ModelInstance = "";
        public List<AsusimAutoBindChange> Changes = new List<AsusimAutoBindChange>();
        public List<string> Unmatched = new List<string>();
        public int AlreadyBound;
        public string Json = "";

        public string Summary()
        {
            return "модель: " + (ModelInstance.Length > 0 ? ModelInstance : "не найдена") +
                " · создано привязок: " + Changes.Count.ToString(CultureInfo.InvariantCulture) +
                " · уже было: " + AlreadyBound.ToString(CultureInfo.InvariantCulture) +
                " · без пары: " + Unmatched.Count.ToString(CultureInfo.InvariantCulture);
        }
    }

    // История обмена с АСУСИМ рядом с проектом: <проект>.asusim\.
    // import-*.json — копии импортированных экспортов, bindings-*.json — результаты автопривязок.
    public static class AsusimHistory
    {
        public const string FolderSuffix = ".asusim";

        public static string DirFor(GnrcDocument doc)
        {
            if (doc == null || string.IsNullOrEmpty(doc.GnrcPath)) return "";
            string dir = Path.GetDirectoryName(doc.GnrcPath);
            string name = Path.GetFileNameWithoutExtension(doc.GnrcPath);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name)) return "";
            return Path.Combine(dir, name + FolderSuffix);
        }

        public static string SaveImported(GnrcDocument doc, string sourcePath)
        {
            string dir = DirFor(doc);
            if (dir.Length == 0) return sourcePath;
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string baseName = SafeName(Path.GetFileNameWithoutExtension(sourcePath));
            string target = Path.Combine(dir, "import-" + stamp + "-" + baseName + ".json");
            int n = 1;
            while (File.Exists(target))
                target = Path.Combine(dir, "import-" + stamp + "-" + baseName + "-" + (n++).ToString(CultureInfo.InvariantCulture) + ".json");
            File.Copy(sourcePath, target, true);
            AppendLog(dir, "import\t" + sourcePath + "\t" + target);
            return target;
        }

        public static string SuggestBindingsPath(GnrcDocument doc, string exportPath)
        {
            string dir = DirFor(doc);
            if (dir.Length == 0 && !string.IsNullOrEmpty(exportPath)) dir = Path.GetDirectoryName(exportPath);
            if (string.IsNullOrEmpty(dir)) dir = Directory.GetCurrentDirectory();
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string target = Path.Combine(dir, "bindings-" + stamp + ".json");
            int n = 1;
            while (File.Exists(target))
                target = Path.Combine(dir, "bindings-" + stamp + "-" + (n++).ToString(CultureInfo.InvariantCulture) + ".json");
            return target;
        }

        public static void LogBindings(GnrcDocument doc, string path)
        {
            string dir = DirFor(doc);
            if (dir.Length == 0) return;
            Directory.CreateDirectory(dir);
            AppendLog(dir, "bindings\t" + path + "\t" + path);
        }

        public static string LatestImport(GnrcDocument doc)
        {
            string dir = DirFor(doc);
            if (dir.Length == 0 || !Directory.Exists(dir)) return "";
            string[] files = Directory.GetFiles(dir, "import-*.json");
            if (files.Length == 0) return "";
            Array.Sort(files, StringComparer.Ordinal);
            return files[files.Length - 1];
        }

        public static string LatestExchange(GnrcDocument doc)
        {
            string dir = DirFor(doc);
            if (dir.Length == 0 || !Directory.Exists(dir)) return "";
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(dir, "import-*.json"));
            files.AddRange(Directory.GetFiles(dir, "bindings-*.json"));
            if (files.Count == 0) return "";
            string best = "";
            DateTime bestTime = DateTime.MinValue;
            foreach (string file in files)
            {
                DateTime time = File.GetLastWriteTimeUtc(file);
                if (best.Length == 0 || time > bestTime ||
                    (time == bestTime && string.CompareOrdinal(file, best) > 0))
                {
                    best = file;
                    bestTime = time;
                }
            }
            return best;
        }

        static void AppendLog(string dir, string line)
        {
            try
            {
                string log = Path.Combine(dir, "history.tsv");
                if (!File.Exists(log))
                    File.WriteAllText(log, "date\taction\tsource\ttarget" + Environment.NewLine, new UTF8Encoding(true));
                File.AppendAllText(log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "export";
            char[] bad = Path.GetInvalidFileNameChars();
            string result = name;
            foreach (char c in bad) result = result.Replace(c, '_');
            return result.Length == 0 ? "export" : result;
        }
    }

    // Импорт экспорта АСУСИМ и построение полного отчёта по связям.
    public class AsusimExport
    {
        public string FilePath = "";
        public List<AsusimTemplateInfo> Templates = new List<AsusimTemplateInfo>();
        public List<AsusimInstanceInfo> Instances = new List<AsusimInstanceInfo>();
        public List<AsusimConnection> Connections = new List<AsusimConnection>();
        Dictionary<string, object> rawRoot;
        readonly Dictionary<int, Dictionary<string, object>> rawInstances = new Dictionary<int, Dictionary<string, object>>();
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
            result.rawRoot = root;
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
                result.rawInstances[inst.Id] = raw;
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

        public static string NormalizeSignalName(string signal)
        {
            signal = (signal ?? "").Trim();
            if (signal.StartsWith("@", StringComparison.Ordinal)) signal = signal.Substring(1);
            return signal.Replace("-", "_");
        }

        public AsusimInstanceInfo ModelInstanceFor(GnrcDocument doc)
        {
            if (doc == null) return null;
            return FindModelInstance(ProjectExternalInputs(doc), ProjectExternalOutputs(doc));
        }

        public AsusimInstanceInfo FindDeviceSource(string normalizedSignal, AsusimInstanceInfo exclude, out string port)
        {
            port = "";
            if (string.IsNullOrEmpty(normalizedSignal)) return null;
            foreach (AsusimInstanceInfo inst in Instances)
            {
                if (inst == null || string.IsNullOrEmpty(inst.Name)) continue;
                if (exclude != null && inst.Id == exclude.Id) continue;
                foreach (string p in inst.Outputs)
                    if (string.Equals(inst.Name + "_" + p, normalizedSignal, StringComparison.Ordinal)) { port = p; return inst; }
                foreach (string p in inst.Externals)
                    if (string.Equals(inst.Name + "_" + p, normalizedSignal, StringComparison.Ordinal)) { port = p; return inst; }
            }
            return null;
        }

        public AsusimInstanceInfo FindDeviceTarget(string normalizedSignal, AsusimInstanceInfo exclude, out string port)
        {
            port = "";
            if (string.IsNullOrEmpty(normalizedSignal)) return null;
            foreach (AsusimInstanceInfo inst in Instances)
            {
                if (inst == null || string.IsNullOrEmpty(inst.Name)) continue;
                if (exclude != null && inst.Id == exclude.Id) continue;
                foreach (string p in inst.Inputs)
                    if (string.Equals(inst.Name + "_" + p, normalizedSignal, StringComparison.Ordinal)) { port = p; return inst; }
            }
            return null;
        }

        public List<string> ProjectLinks(GnrcDocument doc, AsusimInstanceInfo instance)
        {
            List<string> lines = new List<string>();
            if (doc == null || instance == null) return lines;
            AsusimInstanceInfo model = ModelInstanceFor(doc);
            foreach (GnrcNode node in doc.Nodes)
            {
                if (node == null) continue;
                foreach (InputPort p in node.Inputs)
                {
                    if (p.HasValue || string.IsNullOrEmpty(p.Signal) || p.Signal.IndexOf('-') < 0) continue;
                    string normalized = NormalizeSignalName(p.Signal);
                    string port;
                    AsusimInstanceInfo source = FindDeviceSource(normalized, model, out port);
                    if (source != null && source.Id == instance.Id)
                        lines.Add(node.Coord + "." + p.Port + " ← " + p.Signal + " (" + source.Name + "." + port + ")");
                }
                foreach (OutputPort o in node.Outputs)
                {
                    if (o == null || string.IsNullOrEmpty(o.Signal) || o.Signal.IndexOf('-') < 0) continue;
                    string normalized = NormalizeSignalName(o.Signal);
                    string port;
                    AsusimInstanceInfo target = FindDeviceTarget(normalized, model, out port);
                    if (target != null && target.Id == instance.Id)
                        lines.Add(node.Coord + "." + o.Port + " → " + o.Signal + " (" + target.Name + "." + port + ")");
                }
            }
            return lines;
        }

        // Автоматически создаёт input_map для экземпляра модели и устройств по
        // внешним сигналам проекта. Возвращает JSON экспорта АСУСИМ с изменениями.
        public AsusimAutoBindResult AutoBind(GnrcDocument doc)
        {
            if (doc == null) throw new InvalidOperationException("Нет открытого проекта.");
            if (rawRoot == null) throw new InvalidOperationException("Экспорт АСУСИМ не загружен.");
            AsusimAutoBindResult result = new AsusimAutoBindResult();
            List<string> inputs = ProjectExternalInputs(doc);
            List<string> outputs = ProjectExternalOutputs(doc);
            AsusimInstanceInfo model = FindModelInstance(inputs, outputs);
            if (model == null)
            {
                result.Unmatched.Add("не найден экземпляр модели, совпадающий с входами/выходами проекта");
                return result;
            }
            result.ModelInstance = model.Display;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(ser.Serialize(rawRoot));
            Dictionary<int, Dictionary<string, object>> rawById = new Dictionary<int, Dictionary<string, object>>();
            foreach (Dictionary<string, object> raw in Objects(root, "ControlLogicInstances"))
                rawById[ToInt(raw, "Id", 0)] = raw;

            foreach (string signal in inputs)
            {
                if (!model.Inputs.Contains(signal))
                {
                    result.Unmatched.Add("вход " + signal + " — нет входа модели " + model.Display);
                    continue;
                }
                string owner;
                if (signalOwner.TryGetValue(signal, out owner) && !owner.StartsWith(model.Name + ".", StringComparison.Ordinal))
                {
                    SetBinding(rawById, ser, model, signal, signal, "вход модели " + model.Display + " ← " + owner, result);
                }
                else
                {
                    result.Unmatched.Add("вход " + signal + " — нет источника в АСУСИМ");
                }
            }

            foreach (string signal in outputs)
            {
                if (!model.Outputs.Contains(signal))
                {
                    result.Unmatched.Add("выход " + signal + " — нет выхода модели " + model.Display);
                    continue;
                }
                AsusimInstanceInfo target = null;
                string targetPort = "";
                foreach (AsusimInstanceInfo inst in Instances)
                {
                    if (inst.Id == model.Id || inst.Name.Length == 0) continue;
                    foreach (string port in inst.Inputs)
                    {
                        if (string.Equals(inst.Name + "_" + port, signal, StringComparison.Ordinal))
                        {
                            target = inst;
                            targetPort = port;
                            break;
                        }
                    }
                    if (target != null) break;
                }
                if (target == null)
                {
                    result.Unmatched.Add("выход " + signal + " — не найден вход устройства " + signal);
                    continue;
                }
                string global = model.Name + "_" + signal;
                SetBinding(rawById, ser, target, targetPort, global,
                    "выход модели " + model.Display + "." + signal + " → " + target.Display + "." + targetPort, result);
            }
            result.Json = ser.Serialize(root);
            return result;
        }

        AsusimInstanceInfo FindModelInstance(List<string> inputs, List<string> outputs)
        {
            AsusimInstanceInfo best = null;
            int bestScore = -1;
            foreach (AsusimInstanceInfo inst in Instances)
            {
                if (inst.Name.Length == 0) continue;
                int outMatches = 0;
                foreach (string s in outputs)
                    if (inst.Outputs.Contains(s)) outMatches++;
                int inMatches = 0;
                foreach (string s in inputs)
                    if (inst.Inputs.Contains(s)) inMatches++;
                if (outputs.Count > 0 && outMatches == 0) continue;
                if (outputs.Count == 0 && inputs.Count > 0 && inMatches == 0) continue;
                int score = outMatches * 1000 + inMatches * 10 + (inst.HasTemplate ? 1 : 0);
                if (score > bestScore)
                {
                    best = inst;
                    bestScore = score;
                }
            }
            return best;
        }

        static void SetBinding(Dictionary<int, Dictionary<string, object>> rawById, JavaScriptSerializer ser,
            AsusimInstanceInfo inst, string port, string value, string kind, AsusimAutoBindResult result)
        {
            Dictionary<string, object> raw;
            if (!rawById.TryGetValue(inst.Id, out raw))
            {
                result.Unmatched.Add(inst.Display + "." + port + " — экземпляр не найден в JSON");
                return;
            }
            Dictionary<string, object> cfg;
            try
            {
                string text = raw.ContainsKey("Config") && raw["Config"] != null ? Convert.ToString(raw["Config"], CultureInfo.InvariantCulture) : "";
                cfg = string.IsNullOrEmpty(text) ? new Dictionary<string, object>() : (ser.Deserialize<Dictionary<string, object>>(text) ?? new Dictionary<string, object>());
            }
            catch
            {
                result.Unmatched.Add(inst.Display + "." + port + " — не удалось разобрать Config");
                return;
            }
            Dictionary<string, object> inMap = EnsureDict(cfg, "input_map");
            Dictionary<string, object> extMap = EnsureDict(cfg, "input_map_ext");
            string old = inMap.ContainsKey(port) && inMap[port] != null ? Convert.ToString(inMap[port], CultureInfo.InvariantCulture) : "";
            bool oldConstant = false;
            object extObj;
            if (extMap.TryGetValue(port, out extObj))
            {
                Dictionary<string, object> ext = extObj as Dictionary<string, object>;
                object flag;
                if (ext != null && ext.TryGetValue("Item1", out flag) && flag != null)
                {
                    try { oldConstant = Convert.ToBoolean(flag, CultureInfo.InvariantCulture); } catch { }
                }
            }
            if (!oldConstant && string.Equals(old, value, StringComparison.Ordinal))
            {
                result.AlreadyBound++;
                return;
            }
            inMap[port] = value;
            Dictionary<string, object> newExt = new Dictionary<string, object>();
            newExt["Item1"] = false;
            newExt["Item2"] = 0;
            extMap[port] = newExt;
            cfg["input_map"] = inMap;
            cfg["input_map_ext"] = extMap;
            raw["Config"] = ser.Serialize(cfg);
            AsusimAutoBindChange change = new AsusimAutoBindChange();
            change.Instance = inst.Display;
            change.Port = port;
            change.Value = value;
            change.OldValue = old;
            change.Kind = kind;
            result.Changes.Add(change);
        }

        static Dictionary<string, object> EnsureDict(Dictionary<string, object> d, string key)
        {
            object value;
            if (d.TryGetValue(key, out value))
            {
                Dictionary<string, object> existing = value as Dictionary<string, object>;
                if (existing != null) return existing;
            }
            Dictionary<string, object> created = new Dictionary<string, object>();
            d[key] = created;
            return created;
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

        static List<string> ProjectExternalInputs(GnrcDocument doc)
        {
            SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (ExternalSignal ext in doc.Externals)
                if (ext != null && !string.IsNullOrEmpty(ext.Signal)) names.Add(NormalizeSignal(ext.Signal));
            return new List<string>(names);
        }

        static List<string> ProjectExternalOutputs(GnrcDocument doc)
        {
            SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (GnrcNode node in doc.Nodes)
            {
                if (node == null || !node.Enabled) continue;
                foreach (OutputPort o in node.Outputs)
                {
                    if (o == null || string.IsNullOrEmpty(o.Signal)) continue;
                    if (o.Signal.IndexOf('-') >= 0) names.Add(NormalizeSignal(o.Signal));
                }
            }
            return new List<string>(names);
        }

        static List<string> ProjectExternalSignals(GnrcDocument doc)
        {
            SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string s in ProjectExternalInputs(doc)) names.Add(s);
            foreach (string s in ProjectExternalOutputs(doc)) names.Add(s);
            return new List<string>(names);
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
