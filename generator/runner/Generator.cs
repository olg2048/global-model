using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

public static class Program
{
    public static string TemplatesDir;
    public static TextWriter Writer;
    public static int Errors = 0;

    public static void Main(string[] args)
    {
        string gnrcPath = @"generator\data\GNRC.xlsx";
        string outPath = @"out\Программа С для АСУСИМ.txt";
        TemplatesDir = @"templates";

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--gnrc":
                    if (++i < args.Length) gnrcPath = args[i];
                    break;
                case "--templates":
                    if (++i < args.Length) TemplatesDir = args[i];
                    break;
                case "--out":
                    if (++i < args.Length) outPath = args[i];
                    break;
                default:
                    Console.Error.WriteLine("Неизвестный параметр: " + args[i]);
                    break;
            }
        }

        if (!File.Exists(gnrcPath))
        {
            Console.Error.WriteLine("Не найден GNRC: " + gnrcPath);
            Environment.Exit(2);
        }
        if (!Directory.Exists(TemplatesDir))
        {
            Console.Error.WriteLine("Не найдена папка шаблонов: " + TemplatesDir);
            Environment.Exit(2);
        }

        string outDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            Directory.CreateDirectory(outDir);

        List<string[]> rows = LoadRows(gnrcPath);
        Writer = new StreamWriter(outPath, false, Encoding.GetEncoding(1251));
        Writer.NewLine = "\r\n";
        try
        {
            Cmain(rows);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ОШИБКА: " + ex.Message);
            Errors++;
        }
        finally
        {
            Writer.Close();
        }

        Environment.Exit(Errors > 0 ? 1 : 0);
    }

    public static List<string[]> LoadRows(string path)
    {
        return LoadXlsx(path);
    }

    public static List<string[]> LoadXlsx(string path)
    {
        List<string> sharedStrings = new List<string>();
        List<string[]> rows = new List<string[]>();
        using (ZipArchive zip = ZipFile.OpenRead(path))
        {
            ZipArchiveEntry sharedEntry = zip.GetEntry("xl/sharedStrings.xml");
            if (sharedEntry != null)
            {
                XmlDocument doc = new XmlDocument();
                using (Stream s = sharedEntry.Open()) doc.Load(s);
                foreach (XmlNode si in doc.SelectNodes("//*[local-name()='si']"))
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (XmlNode t in si.SelectNodes(".//*[local-name()='t']"))
                        sb.Append(t.InnerText);
                    sharedStrings.Add(sb.ToString());
                }
            }

            XmlDocument wbDoc = new XmlDocument();
            using (Stream s = zip.GetEntry("xl/workbook.xml").Open()) wbDoc.Load(s);
            XmlNode sheetNode = null;
            foreach (XmlNode n in wbDoc.SelectNodes("//*[local-name()='sheet']"))
            {
                XmlAttribute nameAttr = n.Attributes["name"];
                if (nameAttr != null && string.Equals(nameAttr.Value, "GNRC", StringComparison.OrdinalIgnoreCase))
                {
                    sheetNode = n;
                    break;
                }
            }
            if (sheetNode == null) throw new Exception("Лист GNRC не найден");

            string rid = "";
            foreach (XmlAttribute a in sheetNode.Attributes)
                if (a.LocalName == "id") rid = a.Value;

            XmlDocument relDoc = new XmlDocument();
            using (Stream s = zip.GetEntry("xl/_rels/workbook.xml.rels").Open()) relDoc.Load(s);
            string target = "";
            foreach (XmlNode n in relDoc.SelectNodes("//*[local-name()='Relationship']"))
            {
                XmlAttribute idAttr = n.Attributes["Id"];
                if (idAttr != null && idAttr.Value == rid)
                {
                    target = n.Attributes["Target"].Value;
                    break;
                }
            }
            if (target == "") throw new Exception("Не найден файл листа GNRC");
            if (target.StartsWith("/")) target = target.Substring(1);
            else target = "xl/" + target;

            XmlDocument sheetDoc = new XmlDocument();
            using (Stream s = zip.GetEntry(target).Open()) sheetDoc.Load(s);

            int maxRow = 0;
            Dictionary<int, Dictionary<int, string>> cells = new Dictionary<int, Dictionary<int, string>>();
            foreach (XmlNode rowNode in sheetDoc.SelectNodes("//*[local-name()='row']"))
            {
                XmlAttribute rAttr = rowNode.Attributes["r"];
                int r = rAttr != null ? int.Parse(rAttr.Value) : maxRow + 1;
                if (r > maxRow) maxRow = r;
                Dictionary<int, string> dict = new Dictionary<int, string>();
                foreach (XmlNode c in rowNode.SelectNodes("*[local-name()='c']"))
                {
                    XmlAttribute refAttr = c.Attributes["r"];
                    int col = ColumnIndex(refAttr != null ? refAttr.Value : "");
                    XmlAttribute tAttr = c.Attributes["t"];
                    string t = tAttr != null ? tAttr.Value : "";
                    string val = "";
                    if (t == "s")
                    {
                        XmlNode vNode = c.SelectSingleNode("*[local-name()='v']");
                        if (vNode != null)
                        {
                            int idx = int.Parse(vNode.InnerText);
                            if (idx >= 0 && idx < sharedStrings.Count) val = sharedStrings[idx];
                        }
                    }
                    else if (t == "inlineStr")
                    {
                        XmlNode isNode = c.SelectSingleNode("*[local-name()='is']");
                        if (isNode != null)
                        {
                            StringBuilder sb = new StringBuilder();
                            foreach (XmlNode tn in isNode.SelectNodes(".//*[local-name()='t']"))
                                sb.Append(tn.InnerText);
                            val = sb.ToString();
                        }
                    }
                    else
                    {
                        XmlNode vNode = c.SelectSingleNode("*[local-name()='v']");
                        if (vNode != null) val = vNode.InnerText;
                    }
                    val = val.Replace("\r\n", "\n").Replace("\r", "\n");
                    dict[col] = val;
                }
                cells[r] = dict;
            }

            for (int r = 1; r <= maxRow; r++)
            {
                // A..K: данные A-I, координаты раскладки J/K. Генератор читает только A-I.
                string[] arr = new string[11];
                for (int c = 1; c <= 11; c++)
                {
                    arr[c - 1] = "";
                    if (cells.ContainsKey(r) && cells[r].ContainsKey(c)) arr[c - 1] = cells[r][c];
                }
                rows.Add(arr);
            }
        }
        return rows;
    }

    public static int ColumnIndex(string cellRef)
    {
        int col = 0;
        foreach (char ch in cellRef)
        {
            if (char.IsLetter(ch)) col = col * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            else break;
        }
        return col;
    }

    public static string GetField(string[] row, int idx)
    {
        return idx < row.Length ? row[idx] : "";
    }

    public static void WriteOut(string s)
    {
        Writer.WriteLine(s);
    }

    public static void ErrorOut(string kind, string msg)
    {
        Console.Error.WriteLine("ОШИБКА " + kind + ": " + msg);
        Errors++;
    }

    // Колонка I: KEY=VALUE. Значение имеет приоритет над связью из колонки D.
    // Для шаблонов ключи совпадают с именами входов; для встроенных блоков
    // используются имена портов A, B, C… или IN.
    static Dictionary<string, string> ParseValues(string text)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(text)) return map;
        foreach (string raw in text.Split(','))
        {
            string part = raw.Trim();
            if (part.Length == 0) continue;
            int eq = part.IndexOf('=');
            if (eq <= 0) continue;
            string key = part.Substring(0, eq).Trim();
            string value = part.Substring(eq + 1).Trim();
            if (key.Length > 0 && value.Length > 0) map[key] = value;
        }
        return map;
    }

    static string ApplyNamedOverrides(string ins, string values)
    {
        Dictionary<string, string> map = ParseValues(values);
        if (map.Count == 0) return ins;

        List<string> parts = new List<string>();
        if (!string.IsNullOrEmpty(ins))
            foreach (string raw in ins.Split(',')) parts.Add(raw.Trim());

        Dictionary<string, bool> used = new Dictionary<string, bool>(StringComparer.Ordinal);
        for (int i = 0; i < parts.Count; i++)
        {
            int eq = parts[i].IndexOf('=');
            if (eq <= 0) continue;
            string key = parts[i].Substring(0, eq).Trim();
            string value;
            if (!map.TryGetValue(key, out value)) continue;
            parts[i] = key + "=" + value;
            used[key] = true;
        }
        foreach (KeyValuePair<string, string> kv in map)
            if (!used.ContainsKey(kv.Key)) parts.Add(kv.Key + "=" + kv.Value);
        return string.Join(",", parts.ToArray());
    }

    static int BuiltinInputIndex(string type, string port)
    {
        if (type == "MOVE") return port == "IN" ? 0 : -1;
        if (port.Length == 1 && port[0] >= 'A' && port[0] <= 'Z')
        {
            if (type == "AND" || type == "OR" || type == "NUMBITS") return port[0] - 'A';
            if (port == "A") return 0;
            if (port == "B") return 1;
        }
        return -1;
    }

    static string ApplyBuiltinOverrides(string type, string ins, string values)
    {
        Dictionary<string, string> map = ParseValues(values);
        if (map.Count == 0) return ins;

        List<string> parts = new List<string>();
        if (!string.IsNullOrEmpty(ins))
            foreach (string raw in ins.Split(',')) parts.Add(raw.Trim());

        foreach (KeyValuePair<string, string> kv in map)
        {
            int idx = BuiltinInputIndex(type, kv.Key);
            if (idx < 0) continue;
            while (parts.Count <= idx) parts.Add("");
            parts[idx] = kv.Value;
        }
        return string.Join(",", parts.ToArray());
    }

    static readonly string[] KnownTemplateTypes = new string[]
    {
        "First_OUT", "MODELF", "LOCKCO", "FACTS", "MOVEN", "GT4", "EQ4",
        "SELECT_INT", "LIMIT", "CTU", "TP_RESET", "TOF", "TON", "RS", "SR",
        "TP", "R_TRIG", "F_TRIG", "PUMP1", "BLINK", "CH_2", "CONTROLP",
        "MODELT", "PRESS_DYN", "LOCKED", "FOLLOW", "VALVE", "PUMP", "AI"
    };

    public static bool IsTemplateType(string t)
    {
        if (string.IsNullOrEmpty(t)) return false;
        if (!string.IsNullOrEmpty(TemplatesDir) && File.Exists(Path.Combine(TemplatesDir, t + ".txt")))
            return true;
        foreach (string known in KnownTemplateTypes)
            if (string.Equals(known, t, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static void Cmain(List<string[]> rows)
    {
        for (int r = 1; r < rows.Count; r++)
        {
            string[] row = rows[r];
            if (row.Length == 0) break;
            string TypeS = GetField(row, 0).Trim();
            if (TypeS.Length == 0) break;
            string H = GetField(row, 7).Trim();
            if (!H.Contains("+")) continue;

            string XYS = GetField(row, 1).Trim();
            string NameS = GetField(row, 2).Trim();
            string Ins = GetField(row, 3).Trim();
            string Outs = GetField(row, 4).Trim();
            if (Outs.Length == 0) Outs = XYS;
            string ValueS = GetField(row, 8).Trim();
            string InsGen = IsTemplateType(TypeS)
                ? ApplyNamedOverrides(Ins, ValueS)
                : ApplyBuiltinOverrides(TypeS, Ins, ValueS);

            switch (TypeS)
            {
                case "EQ": EQC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "SUB": SUBC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "DIV": DIVC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "ADD": ADDC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "MUL": MULC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "MOVE": MOVEC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "LT": LTC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "LE": LEC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "GE": GEC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "AND": ANDC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "OR": ORC(TypeS, XYS, NameS, InsGen, Outs); break;
                case "NUMBITS": NUMBITC(TypeS, XYS, NameS, InsGen, Outs); break;
            }

            if (TypeS == "//") WriteOut("// " + XYS);

            if (IsTemplateType(TypeS))
            {
                GetParam1(TypeS, XYS, NameS, InsGen, Outs);
                string tpl = Path.Combine(TemplatesDir, TypeS + ".txt");
                if (!File.Exists(tpl))
                {
                    ErrorOut(TypeS, "нет шаблона " + tpl);
                }
                else
                {
                    foreach (string s1 in File.ReadLines(tpl, Encoding.GetEncoding(1251)))
                    {
                        string s2 = s1;
                        int i1 = 1;
                        while (i1 <= Len(s1))
                        {
                            int i2 = InStr(i1, s1, "#");
                            if (i2 > 0)
                            {
                                int i3 = InStr(i2 + 1, s1, "#");
                                if (i3 == 0) break;
                                string s3 = Mid(s1, i2, i3 - i2 + 1);
                                string s4 = Mid(s1, i2 + 1, i3 - i2 - 1);
                                string s5 = "__private[\"" + XYS + "_" + s4 + "\"]";
                                s2 = s2.Replace(s3, s5);
                                i1 = i3 + 1;
                            }
                            else break;
                        }
                        WriteOut(s2 + "  // " + TypeS);
                        if (TypeS == "MOVEN" && InStr(s2, "OUT10") > 0)
                            PutParam1(TypeS, XYS, NameS, Ins, Outs);
                    }
                    if (TypeS != "FACTS" && TypeS != "MOVEN")
                        PutParam1(TypeS, XYS, NameS, Ins, Outs);
                }
            }
        }
    }

    public static string SelectInPosition(string Field1)
    {
        string Outs = Field1;
        if (InStr("-0123456789", Mid(Outs, 1, 1)) > 0) return Field1;
        if (InStr(Outs, "-") > 0)
        {
            Outs = Outs.Replace("-", "_");
            return InversPosition("__in[\"" + Outs + "\"]");
        }
        return InversPosition("__private[\"" + Outs + "\"]");
    }

    public static string InversPosition(string Field1)
    {
        if (InStr(Field1, "@") > 0)
        {
            string s2 = Field1.Replace("@", "");
            return "(" + s2 + ">0 ? 0:1)";
        }
        return Field1;
    }

    public static string SelectOutPosition(string Field1)
    {
        string Outs = Field1;
        if (InStr("-0123456789", Mid(Outs, 1, 1)) > 0) return Field1;
        if (InStr(Outs, "-") > 0)
        {
            Outs = Outs.Replace("-", "_");
            return "__out[\"" + Outs + "\"]";
        }
        return "__private[\"" + Outs + "\"]";
    }

    public static void GetParam1(string TypeS, string XYS, string NameS, string Ins, string Outs)
    {
        if (InStr(Ins, "=") == 0) return;
        int i1 = 1;
        int i11 = 1;
        int KIns = 1;
        while (i1 < Len(Ins))
        {
            int i2 = InStr(i1, Ins, ",");
            if (i2 == 0) i2 = Len(Ins); else i2 = i2 - 1;
            int i22 = InStr(i11, Outs, ",");
            if (i22 == 0) i22 = Len(Outs); else i22 = i22 - 1;
            int i3 = InStr(i1, Ins, "=");
            if (i3 > 0)
            {
                if (TypeS == "FACTS")
                {
                    int i5 = 1;
                    int i55 = 1;
                    for (int i4 = 1; i4 <= KIns - 1; i4++)
                    {
                        if (KIns > 1)
                        {
                            i5 = InStr(i5 + 1, Ins, ",");
                            i55 = InStr(i55 + 1, Outs, ",");
                        }
                    }
                    int i6 = InStr(i55 + 1, Outs, "=");
                    int i66 = InStr(i6 + 1, Outs, ",");
                    string s8;
                    if (KIns == 1) s8 = SelectOutPosition(Mid(Outs, i55, i6 - i55));
                    else s8 = SelectOutPosition(Mid(Outs, i55 + 1, i6 - i55 - 1));
                    string s9 = "__private[\"FACT" + KIns.ToString() + "\"]";
                    string s10 = SelectInPosition(Mid(Ins, i3 + 1, i2 - i3).Trim());
                    string s12 = "__private[\"" + XYS + "_TFACT\"]";
                    string s3 = s9 + "=((" + s10 + "==" + s8 + "&&" + s9 + "==0" + ") ? " + s12 + ":" + s9 + ");";
                    WriteOut(s3 + " //" + TypeS);
                }
                else
                {
                    string s3 = "__private[\"" + XYS + "_" + Mid(Ins, i1, i3 - i1).Trim() + "\"]=" + SelectInPosition(Mid(Ins, i3 + 1, i2 - i3).Trim()) + ";";
                    WriteOut(s3 + " //" + TypeS);
                }
            }
            KIns++;
            i1 = i2 + 2;
            i11 = i22 + 2;
        }
    }

    public static void PutParam1(string TypeS, string XYS, string NameS, string Ins, string Outs)
    {
        if (InStr(Outs, "=") == 0) return;
        int i1 = 1;
        while (i1 < Len(Outs))
        {
            int i2 = InStr(i1, Outs, ",");
            if (i2 == 0) i2 = Len(Outs); else i2 = i2 - 1;
            int i3 = InStr(i1, Outs, "=");
            if (i3 > 0)
            {
                string Outs2 = Mid(Outs, i3 + 1, i2 - i3).Trim();
                if (InStr("0123456789", Mid(Outs2, 1, 1)) > 0)
                {
                    // присваивается число — оставляем как есть
                }
                else if (InStr(Outs2, "-") > 0)
                {
                    Outs2 = Outs2.Replace("-", "_");
                    Outs2 = "__out[\"" + Outs2 + "\"]";
                }
                else
                {
                    Outs2 = "__private[\"" + XYS + "_" + Outs2 + "\"]";
                }
                string s3 = SelectOutPosition(Mid(Outs, i1, i3 - i1).Trim()) + "=" + Outs2 + ";";
                WriteOut(s3 + " //" + TypeS);
            }
            i1 = i2 + 2;
        }
    }

    public static void NUMBITC(string TypeS, string XYS, string NameS, string Ins, string Outs)
    {
        string s3 = SelectOutPosition(Outs);
        if (Len(s3) == 0) { ErrorOut(TypeS, "пустой выход"); return; }
        int i1 = 1;
        string s1 = s3 + "=(";
        while (i1 < Len(Ins))
        {
            int i2 = InStr(i1, Ins, ",");
            if (i2 == 0) i2 = Len(Ins); else i2 = i2 - 1;
            string s2 = Mid(Ins, i1, i2 - i1 + 1);
            string s4 = SelectInPosition(s2);
            string s5 = "(" + s4 + ">0 ? 1:0)";
            s1 = s1 + s5 + "+";
            i1 = i2 + 2;
        }
        s1 = Mid(s1, 1, Len(s1) - 1) + ");";
        WriteOut(s1 + "  // " + TypeS);
    }

    public static void ADDC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryOp(TypeS, Ins, Outs, "+"); }
    public static void SUBC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryOp(TypeS, Ins, Outs, "-"); }
    public static void MULC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryOp(TypeS, Ins, Outs, "*"); }
    public static void DIVC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryOp(TypeS, Ins, Outs, "/"); }

    public static void BinaryOp(string TypeS, string Ins, string Outs, string op)
    {
        string s3 = SelectOutPosition(Outs);
        if (Len(s3) == 0) { ErrorOut(TypeS, "пустой выход"); return; }
        int i1 = InStr(Ins, ",");
        if (i1 == 0) { ErrorOut(TypeS, "нет разделителя полей"); return; }
        string s1 = Mid(Ins, 1, i1 - 1);
        string s2 = Mid(Ins, i1 + 1);
        if (Len(s1) == 0 || Len(s2) == 0) { ErrorOut(TypeS, "пустое поле"); return; }
        s1 = SelectInPosition(s1);
        s2 = SelectInPosition(s2);
        WriteOut(s3 + "=" + s1 + op + s2 + ";" + "  // " + TypeS);
    }

    public static void EQC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryCmp(TypeS, Ins, Outs, "=="); }
    public static void LTC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryCmp(TypeS, Ins, Outs, "<"); }
    public static void LEC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryCmp(TypeS, Ins, Outs, "<="); }
    public static void GEC(string TypeS, string XYS, string NameS, string Ins, string Outs) { BinaryCmp(TypeS, Ins, Outs, ">="); }

    public static void BinaryCmp(string TypeS, string Ins, string Outs, string op)
    {
        string s3 = SelectOutPosition(Outs);
        if (Len(s3) == 0) { ErrorOut(TypeS, "пустой выход"); return; }
        int i1 = InStr(Ins, ",");
        if (i1 == 0) { ErrorOut(TypeS, "нет разделителя полей"); return; }
        string s1 = Mid(Ins, 1, i1 - 1);
        string s2 = Mid(Ins, i1 + 1);
        if (Len(s1) == 0 || Len(s2) == 0) { ErrorOut(TypeS, "пустое поле"); return; }
        s1 = SelectInPosition(s1);
        s2 = SelectInPosition(s2);
        WriteOut(s3 + "=(" + s1 + op + s2 + " ? 1:0);" + "  // " + TypeS);
    }

    public static void MOVEC(string TypeS, string XYS, string NameS, string Ins, string Outs)
    {
        if (Len(Outs) == 0) { ErrorOut(TypeS, "пустой выход"); return; }
        if (Len(Ins) == 0) { ErrorOut(TypeS, "пустой вход"); return; }
        string s3 = SelectOutPosition(Outs);
        string s2 = SelectInPosition(Ins);
        WriteOut(s3 + "=" + s2 + ";" + "  // " + TypeS);
    }

    public static void ORC(string TypeS, string XYS, string NameS, string Ins, string Outs) { LogicOp(TypeS, Ins, Outs, "||"); }
    public static void ANDC(string TypeS, string XYS, string NameS, string Ins, string Outs) { LogicOp(TypeS, Ins, Outs, "&&"); }

    public static void LogicOp(string TypeS, string Ins, string Outs, string op)
    {
        string s3 = SelectOutPosition(Outs);
        if (Len(s3) == 0) { ErrorOut(TypeS, "пустой выход"); return; }
        int i1 = 1;
        string s1 = s3 + "=(";
        while (i1 < Len(Ins))
        {
            int i2 = InStr(i1, Ins, ",");
            if (i2 == 0) i2 = Len(Ins); else i2 = i2 - 1;
            string s2 = Mid(Ins, i1, i2 - i1 + 1);
            int k = 0;
            for (int i = 1; i <= 4; i++)
            {
                if (i == 1) k = InStr(s2, "=");
                else if (i == 2) k = InStr(s2, ">");
                else if (i == 3) k = InStr(s2, "<");
                else if (i == 4) k = InStr(s2, "#");
                if (k > 0) break;
            }
            if (k == 0)
            {
                s2 = SelectInPosition(Mid(Ins, i1, i2 - i1 + 1));
                if (InStr(s2, "@") > 0)
                {
                    s2 = s2.Replace("@", "");
                    s1 = s1 + "(" + s2 + ">0 ? 0:1)==1 " + op;
                }
                else
                {
                    s1 = s1 + s2 + ">0 " + op;
                }
            }
            else
            {
                string s4 = SelectInPosition(Mid(Ins, i1, k - 1));
                string s5 = Mid("=><#", GetLoopIndex(k, s2), 1);
                if (s5 == "=") s5 = "==";
                string s6 = SelectInPosition(Mid(s2, k + 1));
                s2 = s4 + s5 + s6;
                s1 = s1 + s2 + op;
            }
            i1 = i2 + 2;
        }
        s1 = Mid(s1, 1, Len(s1) - 2) + " ? 1:0);";
        WriteOut(s1 + "  // " + TypeS);
    }

    private static int GetLoopIndex(int k, string s2)
    {
        if (k == InStr(s2, "=")) return 1;
        if (k == InStr(s2, ">")) return 2;
        if (k == InStr(s2, "<")) return 3;
        return 4;
    }

    private static int Len(string s) { return s == null ? 0 : s.Length; }

    private static int InStr(string s, string find) { return InStr(1, s, find); }

    private static int InStr(int start, string s, string find)
    {
        if (s == null || find == null) return 0;
        if (start < 1) start = 1;
        if (start > s.Length) return 0;
        int idx = s.IndexOf(find, start - 1, StringComparison.Ordinal);
        return idx < 0 ? 0 : idx + 1;
    }

    private static string Mid(string s, int start, int length)
    {
        if (s == null || start < 1 || length <= 0 || start > s.Length) return "";
        int len = Math.Min(length, s.Length - (start - 1));
        return s.Substring(start - 1, len);
    }

    private static string Mid(string s, int start)
    {
        if (s == null || start < 1 || start > s.Length) return "";
        return s.Substring(start - 1);
    }
}
