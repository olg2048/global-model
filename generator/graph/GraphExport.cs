using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

public static class GraphExport
{
    class PortInfo
    {
        public string Kind = "";
        public List<string> Inputs = new List<string>();
        public List<string> Outputs = new List<string>();
        public List<string> Params = new List<string>();
        public List<string> State = new List<string>();
        public bool VariableInputs;
        public string Passport = "";
    }

    static Dictionary<string, PortInfo> Ports = new Dictionary<string, PortInfo>();

    public static void Main(string[] args)
    {
        string gnrcPath = @"generator\data\GNRC.xlsx";
        string portsPath = @"generator\data\ports.json";
        string outJs = @"generator\viewer\graph.js";
        string outJson = @"generator\viewer\graph.json";

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--gnrc": if (++i < args.Length) gnrcPath = args[i]; break;
                case "--ports": if (++i < args.Length) portsPath = args[i]; break;
                case "--out": if (++i < args.Length) outJs = args[i]; break;
                case "--json": if (++i < args.Length) outJson = args[i]; break;
            }
        }

        if (!File.Exists(gnrcPath)) { Console.Error.WriteLine("Не найден GNRC: " + gnrcPath); Environment.Exit(2); }
        if (!File.Exists(portsPath)) { Console.Error.WriteLine("Не найден ports.json: " + portsPath); Environment.Exit(2); }

        LoadPorts(portsPath);
        List<string[]> rows = Program.LoadRows(gnrcPath);

        List<Dictionary<string, object>> nodes = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> edges = new List<Dictionary<string, object>>();
        Dictionary<string, List<Dictionary<string, object>>> producers = new Dictionary<string, List<Dictionary<string, object>>>();
        Dictionary<string, List<Dictionary<string, object>>> externals = new Dictionary<string, List<Dictionary<string, object>>>();
        HashSet<string> sheets = new HashSet<string>();
        Dictionary<string, int> idCount = new Dictionary<string, int>();

        for (int r = 1; r < rows.Count; r++)
        {
            string[] row = rows[r];
            if (row.Length == 0) break;
            string type = Get(row, 0).Trim();
            if (type.Length == 0) break;
            if (!Get(row, 7).Contains("+")) continue;
            if (type == "//") continue;

            string coord = Get(row, 1).Trim();
            string name = Get(row, 2).Trim();
            string ins = Get(row, 3).Trim();
            string outs = Get(row, 4).Trim();

            string id = coord;
            if (idCount.ContainsKey(id)) { idCount[id]++; id = coord + "#" + idCount[id]; }
            else idCount[id] = 1;

            PortInfo info = Ports.ContainsKey(type) ? Ports[type] : new PortInfo();
            Dictionary<string, string> dmap = Assignments(ins);
            Dictionary<string, string> emap = Outputs(outs);
            string sheet = coord.Length >= 3 && coord[0] == 'C' ? coord.Substring(1, 2) : "";
            if (sheet.Length > 0) sheets.Add(sheet);

            List<Dictionary<string, object>> inputList = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> outputList = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> paramList = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> stateList = new List<Dictionary<string, object>>();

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
                    AddInput(inputList, portName, val);
                    idx++;
                }
                string outPort = type == "MOVE" ? "OUT" : "Q";
                string outSignal = outs.Length > 0 ? outs : coord;
                AddOutput(outputList, producers, id, outPort, outSignal);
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
                    AddInput(inputList, p, val);
                }

                List<string> outPorts = new List<string>();
                foreach (string p in info.Outputs) outPorts.Add(p);
                foreach (string p in emap.Keys) if (!outPorts.Contains(p)) outPorts.Add(p);
                foreach (string p in outPorts)
                {
                    string signal = emap.ContainsKey(p) ? emap[p] : "";
                    // Если выход не переименован в колонке E, генератор пишет его
                    // в __private["<координата>_<порт>"]. Это же имя используют
                    // потребители, поэтому экспорт должен показывать его как сигнал.
                    if (signal.Length == 0) signal = coord + "_" + p;
                    AddOutput(outputList, producers, id, p, signal);
                }
            }

            foreach (string p in info.Params)
            {
                Dictionary<string, object> par = new Dictionary<string, object>();
                par["name"] = p;
                par["value"] = dmap.ContainsKey(p) ? dmap[p] : "";
                paramList.Add(par);
            }
            foreach (string p in info.State)
            {
                Dictionary<string, object> st = new Dictionary<string, object>();
                st["name"] = p;
                st["value"] = dmap.ContainsKey(p) ? dmap[p] : "";
                stateList.Add(st);
            }

            Dictionary<string, object> node = new Dictionary<string, object>();
            node["id"] = id;
            node["type"] = type;
            node["coord"] = coord;
            node["name"] = name;
            node["sheet"] = sheet;
            node["block"] = coord.Length > 3 ? coord.Substring(3) : "";
            node["passport"] = info.Passport.Length > 0 ? "../../docs/шаблоны/" + info.Passport : "";
            node["inputs"] = inputList;
            node["outputs"] = outputList;
            node["params"] = paramList;
            node["state"] = stateList;
            nodes.Add(node);
        }

        int multipleDrivers = 0;
        foreach (KeyValuePair<string, List<Dictionary<string, object>>> kv in producers)
            if (kv.Value.Count > 1) multipleDrivers++;

        foreach (Dictionary<string, object> node in nodes)
        {
            string id = (string)node["id"];
            List<Dictionary<string, object>> inputs = (List<Dictionary<string, object>>)node["inputs"];
            foreach (Dictionary<string, object> input in inputs)
            {
                string signal = (string)input["signal"];
                bool inverted = (bool)input["inverted"];
                if (signal.Length == 0) continue;
                if ((string)input["kind"] == "expression") continue;
                if (IsLiteral(signal)) { input["kind"] = "constant"; continue; }
                if (producers.ContainsKey(signal))
                {
                    List<Dictionary<string, object>> list = producers[signal];
                    input["kind"] = list.Count > 1 ? "multiple" : "edge";
                    foreach (Dictionary<string, object> prod in list)
                    {
                        Dictionary<string, object> edge = new Dictionary<string, object>();
                        edge["from"] = prod["node"];
                        edge["fromPort"] = prod["port"];
                        edge["to"] = id;
                        edge["toPort"] = input["port"];
                        edge["signal"] = signal;
                        edge["inverted"] = inverted;
                        edge["multiple"] = list.Count > 1;
                        edges.Add(edge);
                    }
                }
                else
                {
                    input["kind"] = "external";
                    if (!externals.ContainsKey(signal)) externals[signal] = new List<Dictionary<string, object>>();
                    Dictionary<string, object> ext = new Dictionary<string, object>();
                    ext["node"] = id;
                    ext["port"] = input["port"];
                    ext["inverted"] = inverted;
                    externals[signal].Add(ext);
                }
            }
        }

        List<Dictionary<string, object>> externalList = new List<Dictionary<string, object>>();
        foreach (KeyValuePair<string, List<Dictionary<string, object>>> kv in externals)
        {
            Dictionary<string, object> e = new Dictionary<string, object>();
            e["signal"] = kv.Key;
            e["consumers"] = kv.Value;
            externalList.Add(e);
        }

        Dictionary<string, object> graph = new Dictionary<string, object>();
        graph["gnrc"] = gnrcPath;
        graph["nodes"] = nodes;
        graph["edges"] = edges;
        graph["externals"] = externalList;
        graph["stats"] = new Dictionary<string, object> {
            { "nodes", nodes.Count },
            { "edges", edges.Count },
            { "externals", externalList.Count },
            { "multipleDrivers", multipleDrivers },
            { "sheets", sheets.Count }
        };

        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = int.MaxValue;
        string json = ser.Serialize(graph);

        string jsDir = Path.GetDirectoryName(Path.GetFullPath(outJs));
        if (!Directory.Exists(jsDir)) Directory.CreateDirectory(jsDir);
        File.WriteAllText(outJs, "window.GRAPH = " + json + ";\r\n", new UTF8Encoding(false));
        File.WriteAllText(outJson, json, new UTF8Encoding(false));

        Console.WriteLine("NODES=" + nodes.Count + " EDGES=" + edges.Count + " EXTERNALS=" + externalList.Count + " MULTIPLE=" + multipleDrivers);
    }

    static string Get(string[] row, int idx) { return idx < row.Length ? row[idx] : ""; }

    static string PortName(int i)
    {
        return i < 26 ? ((char)('A' + i)).ToString() : "IN" + (i + 1).ToString();
    }

    static bool HasOperator(string s)
    {
        return s.IndexOfAny(new char[] { '=', '>', '<', '#' }) >= 0;
    }

    static void AddInput(List<Dictionary<string, object>> list, string port, string val)
    {
        bool inverted = val.StartsWith("@");
        string signal = inverted ? val.Substring(1) : val;
        string kind = signal.Length == 0 ? "empty" : (IsLiteral(signal) ? "constant" : "unresolved");
        if (kind == "unresolved" && HasOperator(signal)) kind = "expression";
        Dictionary<string, object> input = new Dictionary<string, object>();
        input["port"] = port;
        input["signal"] = signal;
        input["inverted"] = inverted;
        input["kind"] = kind;
        list.Add(input);
    }

    static void AddOutput(List<Dictionary<string, object>> list, Dictionary<string, List<Dictionary<string, object>>> producers, string id, string port, string signal)
    {
        Dictionary<string, object> output = new Dictionary<string, object>();
        output["port"] = port;
        output["signal"] = signal;
        list.Add(output);
        if (signal.Length > 0)
        {
            if (!producers.ContainsKey(signal)) producers[signal] = new List<Dictionary<string, object>>();
            Dictionary<string, object> prod = new Dictionary<string, object>();
            prod["node"] = id;
            prod["port"] = port;
            producers[signal].Add(prod);
        }
    }

    static bool IsLiteral(string s)
    {
        if (s.Length == 0) return false;
        return (s[0] >= '0' && s[0] <= '9') || s[0] == '-';
    }

    static Dictionary<string, string> Assignments(string s)
    {
        Dictionary<string, string> map = new Dictionary<string, string>();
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
        // E: SIGNAL=PORT
        Dictionary<string, string> map = new Dictionary<string, string>();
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

    static void LoadPorts(string path)
    {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = int.MaxValue;
        Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        Dictionary<string, object> types = (Dictionary<string, object>)root["types"];
        foreach (KeyValuePair<string, object> kv in types)
        {
            Dictionary<string, object> d = (Dictionary<string, object>)kv.Value;
            PortInfo pi = new PortInfo();
            pi.Kind = d.ContainsKey("kind") ? Convert.ToString(d["kind"]) : "";
            pi.Inputs = ReadList(d, "inputs");
            pi.Outputs = ReadList(d, "outputs");
            pi.Params = ReadList(d, "params");
            pi.State = ReadList(d, "state");
            pi.VariableInputs = d.ContainsKey("variableInputs") && Convert.ToBoolean(d["variableInputs"]);
            pi.Passport = d.ContainsKey("passport") ? Convert.ToString(d["passport"]) : "";
            Ports[kv.Key] = pi;
        }
    }

    static List<string> ReadList(Dictionary<string, object> d, string key)
    {
        List<string> result = new List<string>();
        if (!d.ContainsKey(key)) return result;
        IEnumerable e = d[key] as IEnumerable;
        if (e == null) return result;
        foreach (object o in e) result.Add(Convert.ToString(o));
        return result;
    }
}
