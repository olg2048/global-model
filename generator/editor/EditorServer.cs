using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Локальный редактор связей GNRC.
// Отдаёт generator/viewer по HTTP и принимает изменения колонки D.
// Книгу правит через установленный Excel (COM), с резервной копией.
public static class EditorServer
{
    class PortDef
    {
        public string Kind = "";
        public List<string> Inputs = new List<string>();
        public bool VariableInputs;
    }

    class Update
    {
        public int Row;
        public string Coord = "";
        public string Inputs = "";
    }

    static string Root;
    static string GnrcPath;
    static string PortsPath;
    static string ViewerDir;
    static string GraphExe;
    static int Port = 8765;
    static Dictionary<string, PortDef> Ports = new Dictionary<string, PortDef>();
    static readonly object ApplyLock = new object();
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public static void Main(string[] args)
    {
        Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\.."));
        GnrcPath = Path.Combine(Root, @"generator\data\GNRC.xlsx");
        PortsPath = Path.Combine(Root, @"generator\data\ports.json");
        ViewerDir = Path.Combine(Root, @"generator\viewer");
        GraphExe = Path.Combine(Root, @"generator\graph\gnrc-graph.exe");

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--port": if (++i < args.Length) int.TryParse(args[i], out Port); break;
                case "--gnrc": if (++i < args.Length) GnrcPath = args[i]; break;
                case "--viewer": if (++i < args.Length) ViewerDir = args[i]; break;
                case "--graph": if (++i < args.Length) GraphExe = args[i]; break;
            }
        }

        if (!File.Exists(GnrcPath)) { Console.Error.WriteLine("Не найден GNRC: " + GnrcPath); Environment.Exit(2); }
        if (!File.Exists(PortsPath)) { Console.Error.WriteLine("Не найден ports.json: " + PortsPath); Environment.Exit(2); }
        if (!Directory.Exists(ViewerDir)) { Console.Error.WriteLine("Не найден viewer: " + ViewerDir); Environment.Exit(2); }

        LoadPorts();

        HttpListener listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
        try { listener.Start(); }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Не удалось занять порт " + Port + ": " + ex.Message);
            Environment.Exit(3);
        }

        Console.WriteLine("GNRC editor: http://127.0.0.1:" + Port + "/");
        Console.WriteLine("GNRC: " + GnrcPath);
        Console.WriteLine("Ctrl+C — остановить.");

        while (true)
        {
            HttpListenerContext ctx = listener.GetContext();
            ThreadPool.QueueUserWorkItem(delegate { Handle(ctx); });
        }
    }

    static void Handle(HttpListenerContext ctx)
    {
        try
        {
            string path = ctx.Request.Url.AbsolutePath;
            if (path == "/api/status" && ctx.Request.HttpMethod == "GET") { Status(ctx); return; }
            if (path == "/api/apply" && ctx.Request.HttpMethod == "POST") { Apply(ctx); return; }
            if (path == "/api/reload" && ctx.Request.HttpMethod == "POST") { Reload(ctx); return; }
            if (path.StartsWith("/api/")) { Error(ctx, 404, "Неизвестный метод API"); return; }
            if (ctx.Request.HttpMethod != "GET") { Error(ctx, 405, "Метод не поддерживается"); return; }
            Static(ctx, path);
        }
        catch (Exception ex)
        {
            try { Error(ctx, 500, ex.Message); } catch { }
        }
    }

    static void Status(HttpListenerContext ctx)
    {
        Dictionary<string, object> res = new Dictionary<string, object>();
        res["ok"] = true;
        res["gnrc"] = GnrcPath;
        res["viewer"] = ViewerDir;
        res["port"] = Port;
        JsonResponse(ctx, 200, res);
    }

    static void Reload(HttpListenerContext ctx)
    {
        lock (ApplyLock)
        {
            string output;
            bool ok = RebuildGraph(out output);
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = ok;
            res["graph"] = output;
            JsonResponse(ctx, ok ? 200 : 500, res);
        }
    }

    static void Apply(HttpListenerContext ctx)
    {
        if (!SameOrigin(ctx)) { Error(ctx, 403, "Запрос с чужого origin"); return; }

        string body;
        using (StreamReader r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd();

        Dictionary<string, object> root;
        try { root = Json.Deserialize<Dictionary<string, object>>(body); }
        catch (Exception ex) { Error(ctx, 400, "Некорректный JSON: " + ex.Message); return; }
        if (root == null || !root.ContainsKey("changes")) { Error(ctx, 400, "Нет поля changes"); return; }

        List<Dictionary<string, object>> changes = AsList(root["changes"]);
        if (changes.Count == 0) { Error(ctx, 400, "Нет изменений"); return; }

        lock (ApplyLock)
        {
            try
            {
                string backup;
                List<Update> updates = BuildUpdates(changes, out backup);
                ApplyToExcel(updates);

                string graphOutput;
                bool graphOk = RebuildGraph(out graphOutput);

                Dictionary<string, object> res = new Dictionary<string, object>();
                res["ok"] = true;
                res["changed"] = updates.Count;
                res["backup"] = backup;
                res["graphOk"] = graphOk;
                res["graph"] = graphOutput;
                JsonResponse(ctx, 200, res);
            }
            catch (Exception ex)
            {
                Error(ctx, 500, ex.Message);
            }
        }
    }

    static List<Update> BuildUpdates(List<Dictionary<string, object>> changes, out string backup)
    {
        backup = "";
        List<string[]> rows = Program.LoadRows(GnrcPath);
        Dictionary<string, int> byCoord = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int r = 1; r < rows.Count; r++)
        {
            string type = Field(rows[r], 0).Trim();
            if (type.Length == 0 || type == "//") continue;
            string coord = Field(rows[r], 1).Trim();
            if (coord.Length == 0) continue;
            if (byCoord.ContainsKey(coord)) throw new Exception("Дубль координаты " + coord + " — правка неоднозначна");
            byCoord[coord] = r;
        }

        Dictionary<string, Update> map = new Dictionary<string, Update>(StringComparer.Ordinal);
        foreach (Dictionary<string, object> ch in changes)
        {
            string coord = GetString(ch, "coord").Trim();
            string port = GetString(ch, "port").Trim();
            string signal = GetString(ch, "signal").Trim();
            bool inverted = GetBool(ch, "inverted");

            if (coord.Length == 0 || port.Length == 0) throw new Exception("Не заданы coord/port");
            int r;
            if (!byCoord.TryGetValue(coord, out r)) throw new Exception("Блок " + coord + " не найден в GNRC");
            string[] row = rows[r];
            if (!Field(row, 7).Contains("+")) throw new Exception("Блок " + coord + " неактивен (нет +)");

            string type = Field(row, 0).Trim();
            PortDef def;
            if (!Ports.TryGetValue(type, out def)) throw new Exception("Тип " + type + " не описан в ports.json");

            int idx = def.Inputs.IndexOf(port);
            if (idx < 0 && !(def.VariableInputs && port.Length == 1 && port[0] >= 'A' && port[0] <= 'Z'))
                throw new Exception("У блока " + coord + " (" + type + ") нет входа " + port);

            if (signal.Length > 0 && (signal.IndexOf(',') >= 0 || signal.IndexOf('=') >= 0 || signal.IndexOf('@') >= 0))
                throw new Exception("Недопустимое имя сигнала: " + signal);

            string value = signal.Length == 0 ? "" : (inverted ? "@" : "") + signal;

            Update u;
            if (!map.TryGetValue(coord, out u))
            {
                u = new Update();
                u.Row = r + 1;   // rows[] 0-based, Excel — 1-based
                u.Coord = coord;
                u.Inputs = Field(row, 3).Trim();
                map[coord] = u;
            }
            u.Inputs = GnrcInputs.Set(def.Kind, u.Inputs, port, idx, def.VariableInputs, value);
        }

        backup = Backup();
        return new List<Update>(map.Values);
    }

    static void ApplyToExcel(List<Update> updates)
    {
        string lockFile = Path.Combine(Path.GetDirectoryName(GnrcPath), "~$" + Path.GetFileName(GnrcPath));
        if (File.Exists(lockFile))
            throw new Exception("Книга открыта в Excel. Закройте " + Path.GetFileName(GnrcPath) + " и повторите.");

        object excel = null;
        object wb = null;
        try
        {
            Type t = Type.GetTypeFromProgID("Excel.Application");
            if (t == null) throw new Exception("Excel не установлен: правка GNRC через COM невозможна");
            excel = Activator.CreateInstance(t);
            dynamic x = excel;
            x.Visible = false;
            x.DisplayAlerts = false;
            x.AutomationSecurity = 1;
            x.EnableEvents = false;

            wb = x.Workbooks.Open(GnrcPath, 0, false);
            dynamic ws = ((dynamic)wb).Worksheets["GNRC"];
            foreach (Update u in updates)
                ws.Cells[u.Row, 4].Value2 = u.Inputs;
            ((dynamic)wb).Save();
        }
        finally
        {
            try { if (wb != null) ((dynamic)wb).Close(false); } catch { }
            try { if (excel != null) ((dynamic)excel).Quit(); } catch { }
            if (wb != null) { try { Marshal.ReleaseComObject(wb); } catch { } }
            if (excel != null) { try { Marshal.ReleaseComObject(excel); } catch { } }
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    static string Backup()
    {
        string dir = Path.Combine(Root, @"generator\data\backups");
        Directory.CreateDirectory(dir);
        string name = "GNRC-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xlsx";
        string path = Path.Combine(dir, name);
        File.Copy(GnrcPath, path, true);
        try
        {
            string[] files = Directory.GetFiles(dir, "GNRC-*.xlsx");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length - 100; i++) File.Delete(files[i]);
        }
        catch { }
        return path;
    }

    static bool RebuildGraph(out string output)
    {
        output = "";
        if (!File.Exists(GraphExe)) { output = "Не найден " + GraphExe; return false; }
        ProcessStartInfo psi = new ProcessStartInfo(GraphExe);
        psi.WorkingDirectory = Root;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.CreateNoWindow = true;
        psi.Arguments = "--gnrc \"" + GnrcPath + "\" --ports \"" + PortsPath +
                        "\" --out \"" + Path.Combine(ViewerDir, "graph.js") +
                        "\" --json \"" + Path.Combine(ViewerDir, "graph.json") + "\"";
        using (Process p = Process.Start(psi))
        {
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            output = (stdout + "\n" + stderr).Trim();
            return p.ExitCode == 0;
        }
    }

    static void Static(HttpListenerContext ctx, string urlPath)
    {
        if (urlPath == "/") urlPath = "/index.html";
        string rel = Uri.UnescapeDataString(urlPath).TrimStart('/').Replace('/', '\\');
        string full = Path.GetFullPath(Path.Combine(ViewerDir, rel));
        string rootFull = Path.GetFullPath(ViewerDir).TrimEnd('\\') + "\\";
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
        {
            Error(ctx, 404, "Файл не найден");
            return;
        }

        byte[] data = File.ReadAllBytes(full);
        ctx.Response.StatusCode = 200;
        ctx.Response.ContentType = ContentType(full);
        ctx.Response.Headers["Cache-Control"] = "no-cache";
        ctx.Response.ContentLength64 = data.Length;
        ctx.Response.OutputStream.Write(data, 0, data.Length);
        ctx.Response.Close();
    }

    static string ContentType(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        switch (ext)
        {
            case ".html": case ".htm": return "text/html; charset=utf-8";
            case ".js": return "application/javascript; charset=utf-8";
            case ".css": return "text/css; charset=utf-8";
            case ".json": return "application/json; charset=utf-8";
            case ".svg": return "image/svg+xml";
            case ".png": return "image/png";
            case ".jpg": case ".jpeg": return "image/jpeg";
            case ".md": return "text/plain; charset=utf-8";
            default: return "application/octet-stream";
        }
    }

    static void JsonResponse(HttpListenerContext ctx, int status, object obj)
    {
        byte[] data = Encoding.UTF8.GetBytes(Json.Serialize(obj));
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.Headers["Cache-Control"] = "no-store";
        ctx.Response.ContentLength64 = data.Length;
        ctx.Response.OutputStream.Write(data, 0, data.Length);
        ctx.Response.Close();
    }

    static void Error(HttpListenerContext ctx, int status, string message)
    {
        Dictionary<string, object> res = new Dictionary<string, object>();
        res["ok"] = false;
        res["error"] = message;
        JsonResponse(ctx, status, res);
    }

    static bool SameOrigin(HttpListenerContext ctx)
    {
        string origin = ctx.Request.Headers["Origin"];
        if (string.IsNullOrEmpty(origin)) return true;
        string host = ctx.Request.Headers["Host"];
        return origin == "http://" + host;
    }

    static void LoadPorts()
    {
        Dictionary<string, object> root = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(PortsPath, Encoding.UTF8));
        Dictionary<string, object> types = (Dictionary<string, object>)root["types"];
        foreach (KeyValuePair<string, object> kv in types)
        {
            Dictionary<string, object> d = (Dictionary<string, object>)kv.Value;
            PortDef p = new PortDef();
            p.Kind = d.ContainsKey("kind") ? Convert.ToString(d["kind"]) : "";
            p.VariableInputs = d.ContainsKey("variableInputs") && Convert.ToBoolean(d["variableInputs"]);
            if (d.ContainsKey("inputs"))
                foreach (object o in ToObjects(d["inputs"])) p.Inputs.Add(Convert.ToString(o));
            Ports[kv.Key] = p;
        }
    }

    static string Field(string[] row, int idx) { return idx < row.Length ? row[idx] : ""; }
    static string GetString(Dictionary<string, object> d, string key) { return d.ContainsKey(key) && d[key] != null ? Convert.ToString(d[key]) : ""; }
    static bool GetBool(Dictionary<string, object> d, string key) { return d.ContainsKey(key) && d[key] != null && Convert.ToBoolean(d[key]); }

    static List<Dictionary<string, object>> AsList(object value)
    {
        List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
        foreach (object o in ToObjects(value))
        {
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null) list.Add(d);
        }
        return list;
    }

    static List<object> ToObjects(object value)
    {
        List<object> list = new List<object>();
        if (value == null || value is string) return list;
        System.Collections.IEnumerable e = value as System.Collections.IEnumerable;
        if (e == null) return list;
        foreach (object o in e) list.Add(o);
        return list;
    }
}
