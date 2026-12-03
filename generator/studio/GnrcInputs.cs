using System;
using System.Collections.Generic;

// Правка колонки D (входы) строки GNRC без Excel.
// Логика повторяет правила генератора:
//   встроенные блоки — позиционные значения через запятую;
//   шаблоны — список KEY=VALUE.
public static class GnrcInputs
{
    // value: готовое значение ("СИГНАЛ", "@СИГНАЛ", "1"). Пустая строка — отключить.
    public static string Set(string kind, string inputs, string port, int portIndex, bool variableInputs, string value)
    {
        if (kind == "builtin") return SetBuiltin(inputs, port, portIndex, variableInputs, value);
        return SetNamed(inputs, port, value);
    }

    static string SetBuiltin(string inputs, string port, int portIndex, bool variableInputs, string value)
    {
        List<string> parts = Split(inputs);
        int idx = portIndex;
        if (idx < 0 && variableInputs && port.Length == 1 && port[0] >= 'A' && port[0] <= 'Z')
            idx = port[0] - 'A';
        if (idx < 0) throw new ArgumentException("Неизвестный вход " + port);

        while (parts.Count <= idx) parts.Add("0");
        // Пустой вход встроенного блока недопустим: генератор считает это ошибкой.
        parts[idx] = value.Length == 0 ? "0" : value;
        return string.Join(",", parts.ToArray());
    }

    static string SetNamed(string inputs, string port, string value)
    {
        List<string> parts = Split(inputs);
        for (int i = 0; i < parts.Count; i++)
        {
            int eq = parts[i].IndexOf('=');
            string key = eq > 0 ? parts[i].Substring(0, eq).Trim() : parts[i].Trim();
            if (key != port) continue;

            if (value.Length == 0) parts.RemoveAt(i);
            else parts[i] = port + "=" + value;
            return string.Join(",", parts.ToArray());
        }
        if (value.Length > 0) parts.Add(port + "=" + value);
        return string.Join(",", parts.ToArray());
    }

    static List<string> Split(string s)
    {
        List<string> list = new List<string>();
        if (s == null) return list;
        string[] raw = s.Split(new char[] { ',' }, StringSplitOptions.None);
        foreach (string p in raw) list.Add(p.Trim());
        // Убираем хвостовые пустые элементы, чтобы не плодить ",,"
        while (list.Count > 0 && list[list.Count - 1].Length == 0) list.RemoveAt(list.Count - 1);
        return list;
    }
}
