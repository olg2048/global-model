using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KtsRunner
{
    // Упрощённая эмуляция устройств ASUSIM для автономного прогона KTsRunner.
    // В ASUSIM устройства живут отдельно; этот файл нужен только для локального прогона.
    public class KtsDevice
    {
        public string Name = "";
        public string Type = "";
        public string InputSignal = "";
        public string OutputSignal = "";
        public Dictionary<string, double> Params = new Dictionary<string, double>();
        public double State;

        double Param(string name, double defaultValue)
        {
            double v;
            return Params.TryGetValue(name, out v) ? v : defaultValue;
        }

        public void Scan(Func<string, double> getIn, Func<string, double> getOut, Action<string, double> setIn)
        {
            string type = Type.Trim().ToLowerInvariant();
            if (type == "ai" || type == "датчик")
            {
                double mpv = getOut(InputSignal);
                double sl = Param("SL", 0.0);
                double sh = Param("SH", 100.0);
                double pv = mpv < sl ? sl : (mpv > sh ? sh : mpv);
                setIn(OutputSignal, pv);
            }
            else if (type == "pump" || type == "valve" || type == "насос" || type == "клапан")
            {
                double cmd = getIn(InputSignal);
                cmd = cmd < 0 ? 0.0 : (cmd > 0 ? 1.0 : 0.0);
                double vl = Param("VL", 0.1);
                double pv = State;
                if (cmd > pv) pv = Math.Min(cmd, pv + vl);
                else if (cmd < pv) pv = Math.Max(cmd, pv - vl);
                if (pv < 0) pv = 0;
                if (pv > 1) pv = 1;
                State = pv;
                setIn(OutputSignal, pv);
            }
        }
    }

    public class KtsDeviceSet
    {
        public string FilePath = "";
        public List<KtsDevice> Devices = new List<KtsDevice>();

        public static KtsDeviceSet LoadNear(string ktsPath)
        {
            KtsDeviceSet set = new KtsDeviceSet();
            if (string.IsNullOrEmpty(ktsPath)) return set;
            string dir = Path.GetDirectoryName(ktsPath) ?? "";
            string fileName = Path.GetFileName(ktsPath);
            string baseName = fileName.EndsWith(".KTs.tsv", StringComparison.OrdinalIgnoreCase)
                ? fileName.Substring(0, fileName.Length - ".KTs.tsv".Length)
                : Path.GetFileNameWithoutExtension(fileName);
            string[] candidates = new string[]
            {
                Path.Combine(dir, baseName + ".devices.tsv"),
                Path.Combine(dir, baseName + ".devices.txt"),
                Path.Combine(dir, "devices.tsv")
            };
            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate)) { set.Load(candidate); return set; }
            }
            return set;
        }

        public void Load(string path)
        {
            FilePath = path;
            Devices.Clear();
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            bool header = false;
            foreach (string raw in lines)
            {
                string line = raw;
                if (line.Length > 0 && line[0] == '﻿') line = line.Substring(1);
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
                string[] cells = line.Split('\t');
                if (!header)
                {
                    header = true;
                    string first = cells[0].Trim();
                    if (string.Equals(first, "Name", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(first, "Имя", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(first, "Устройство", StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                if (cells.Length < 4)
                    throw new FormatException("Устройство: ожидаются колонки Name, Type, Input, Output, Params.");
                KtsDevice d = new KtsDevice();
                d.Name = cells[0].Trim();
                d.Type = cells[1].Trim();
                d.InputSignal = cells[2].Trim();
                d.OutputSignal = cells[3].Trim();
                if (cells.Length > 4 && cells[4].Trim().Length > 0)
                {
                    foreach (string pair in cells[4].Split(';'))
                    {
                        string p = pair.Trim();
                        if (p.Length == 0) continue;
                        int eq = p.IndexOf('=');
                        if (eq <= 0) throw new FormatException("Устройство " + d.Name + ": параметр должен иметь вид ИМЯ=число: «" + p + "».");
                        double value;
                        if (!double.TryParse(p.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                            throw new FormatException("Устройство " + d.Name + ": параметр не является числом: «" + p + "».");
                        d.Params[p.Substring(0, eq).Trim()] = value;
                    }
                }
                Devices.Add(d);
            }
        }
    }
}
