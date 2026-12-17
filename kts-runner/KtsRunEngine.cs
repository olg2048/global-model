using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace KtsRunner
{
    public class KtsProblem
    {
        public int Number;
        public int DurationSeconds;
        public int LocalCycle;
        public int GlobalCycle;
        public string Message = "";
        public List<string> Details = new List<string>();
    }

    public class KtsTraceEntry
    {
        public int GlobalCycle;
        public int Number;
        public int LocalCycle;
        public Dictionary<string, double> Values;
    }

    public class KtsRunResult
    {
        public bool Success;
        public bool Stopped;
        public bool ChecksDisabled;
        public string Verdict = "";
        public int TotalCycles;
        public int PassedKts;
        public int FailedKts;
        public int TotalKts;
        public List<KtsProblem> Problems = new List<KtsProblem>();
        public List<KtsTraceEntry> Trace = new List<KtsTraceEntry>();
        public string JournalText = "";
    }

    // Внешние значения модели (__in): команды персонала, состояния устройств,
    // внешние воздействия. UI может подавать команды персонала во время ожидания.
    public class KtsExternalState
    {
        readonly object gate = new object();
        readonly Dictionary<string, double> values = new Dictionary<string, double>();

        public double Get(string key)
        {
            lock (gate)
            {
                double v;
                return values.TryGetValue(key, out v) ? v : 0.0;
            }
        }

        public void Set(string key, double value)
        {
            lock (gate) values[key] = value;
        }

        public void SetAll(IEnumerable<KtsStartValue> list)
        {
            lock (gate)
            {
                foreach (KtsStartValue v in list) values[v.Variable] = v.Value;
            }
        }

        public Dictionary<string, double> Snapshot()
        {
            lock (gate) return new Dictionary<string, double>(values);
        }

        public bool Matches(IList<KtsStartValue> expected)
        {
            if (expected == null || expected.Count == 0) return true;
            lock (gate)
            {
                foreach (KtsStartValue v in expected)
                {
                    double actual;
                    if (!values.TryGetValue(v.Variable, out actual)) actual = 0.0;
                    if (Math.Abs(actual - v.Value) > 1e-9) return false;
                }
                return true;
            }
        }
    }

    public class KtsRunEngine
    {
        public const int ReminderSeconds = 60;

        readonly KtsDocument document;
        readonly KtsCompiledModel model;
        readonly KtsDeviceSet devices;
        readonly KtsExternalState external;
        int globalCycle;

        public string modelDescription = "";

        public KtsRunEngine(KtsDocument document, KtsCompiledModel model, KtsDeviceSet devices, KtsExternalState external)
        {
            this.document = document;
            this.model = model;
            this.devices = devices ?? new KtsDeviceSet();
            this.external = external ?? new KtsExternalState();
        }

        public KtsRunResult Run(Func<bool> stopRequested, Action<string> progress,
            Action<KtsRow> waitCommandsChanged, Action<string> reminder)
        {
            KtsRunResult result = new KtsRunResult();
            result.ChecksDisabled = document.ChecksDisabled;
            result.TotalKts = document.ActiveRows.Count;
            DateTime started = DateTime.Now;
            object instance = model.CreateInstance();
            globalCycle = 0;

            try
            {
                if (document.ChecksDisabled)
                {
                    Report(progress, "Проверки отключены — модель выполняется без проверок.");
                    while (!stopRequested())
                    {
                        ExecuteCycle(instance, 0, 0, result);
                        if (globalCycle % 200 == 0)
                            Report(progress, "Проверки отключены · цикл " + globalCycle);
                        Thread.Sleep(5);
                    }
                    result.Stopped = true;
                    result.Verdict = "ОСТАНОВЛЕНО";
                    result.TotalCycles = globalCycle;
                    result.JournalText = BuildJournal(started, result);
                    return result;
                }

                foreach (KtsRow row in document.ActiveRows)
                {
                    if (stopRequested())
                    {
                        result.Stopped = true;
                        break;
                    }

                    int ktCycle = 0;
                    Report(progress, "КТ " + row.Number + " · ожидание команд персонала");
                    if (!WaitForCommands(row, stopRequested, progress, waitCommandsChanged, reminder))
                    {
                        result.Stopped = true;
                        break;
                    }

                    Report(progress, "КТ " + row.Number + " · ожидание состояния устройств");
                    if (!WaitForStates(row, instance, result, ref ktCycle, stopRequested, progress, reminder))
                    {
                        result.Stopped = true;
                        break;
                    }

                    Report(progress, "КТ " + row.Number + " · проверка модели");
                    KtsProblem failure = RunCheck(row, instance, result, ref ktCycle, stopRequested, progress);
                    if (result.Stopped) break;
                    if (failure == null)
                        result.PassedKts++;
                    else
                    {
                        result.FailedKts++;
                        result.Problems.Add(failure);
                    }
                }

                result.TotalCycles = globalCycle;
                if (result.Stopped)
                {
                    result.Success = false;
                    result.Verdict = "ОСТАНОВЛЕНО";
                }
                else if (result.FailedKts == 0)
                {
                    result.Success = true;
                    result.Verdict = "УСПЕШНО";
                }
                else
                {
                    result.Success = false;
                    result.Verdict = "ОШИБКА";
                }
                result.JournalText = BuildJournal(started, result);
            }
            catch (Exception ex)
            {
                Exception inner = ex is System.Reflection.TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                result.Success = false;
                result.Stopped = false;
                result.Verdict = "ОШИБКА";
                KtsProblem p = new KtsProblem();
                p.Message = "Ошибка выполнения модели: " + inner.Message;
                p.GlobalCycle = globalCycle;
                result.Problems.Add(p);
                result.TotalCycles = globalCycle;
                result.JournalText = BuildJournal(started, result);
            }
            finally
            {
                if (waitCommandsChanged != null) waitCommandsChanged(null);
            }
            return result;
        }

        bool WaitForCommands(KtsRow row, Func<bool> stopRequested, Action<string> progress,
            Action<KtsRow> waitCommandsChanged, Action<string> reminder)
        {
            if (row.WaitCommands.Count == 0) return true;
            if (external.Matches(row.WaitCommands)) return true;

            if (waitCommandsChanged != null) waitCommandsChanged(row);
            string text = "Ожидание команд персонала: " + row.CommandsText;
            Report(progress, text);
            DateTime lastReminder = DateTime.UtcNow;
            while (!external.Matches(row.WaitCommands))
            {
                if (stopRequested()) return false;
                if ((DateTime.UtcNow - lastReminder).TotalSeconds >= ReminderSeconds)
                {
                    lastReminder = DateTime.UtcNow;
                    if (reminder != null) reminder("Напоминание: " + text);
                }
                Thread.Sleep(50);
            }
            if (waitCommandsChanged != null) waitCommandsChanged(null);
            return true;
        }

        bool WaitForStates(KtsRow row, object instance, KtsRunResult result, ref int ktCycle,
            Func<bool> stopRequested, Action<string> progress, Action<string> reminder)
        {
            if (row.WaitStates.Count == 0) return true;
            string text = "Ожидание фактического состояния: " + row.StatesText;
            DateTime lastReminder = DateTime.UtcNow;
            while (!external.Matches(row.WaitStates))
            {
                if (stopRequested()) return false;
                ktCycle++;
                ExecuteCycle(instance, row.Number, ktCycle, result);
                if ((DateTime.UtcNow - lastReminder).TotalSeconds >= ReminderSeconds)
                {
                    lastReminder = DateTime.UtcNow;
                    if (reminder != null) reminder("Напоминание: " + text);
                }
                Thread.Sleep(2);
            }
            return true;
        }

        KtsProblem RunCheck(KtsRow row, object instance, KtsRunResult result, ref int ktCycle, Func<bool> stopRequested, Action<string> progress)
        {
            int checkCycle = 0;
            while (checkCycle < row.DurationSeconds)
            {
                if (stopRequested())
                {
                    result.Stopped = true;
                    return null;
                }

                ktCycle++;
                checkCycle++;
                Dictionary<string, double> values = ExecuteCycle(instance, row.Number, ktCycle, result);

                List<string> failed = new List<string>();
                foreach (KtsCondition condition in row.Conditions)
                {
                    double actual;
                    if (!values.TryGetValue(condition.Variable, out actual)) actual = 0.0;
                    if (!condition.Check(actual))
                        failed.Add(condition.ExpectedText() + " (факт " + Format(actual) + ")");
                }

                if (failed.Count == 0)
                    return null;

                if (checkCycle >= row.DurationSeconds)
                {
                    KtsProblem problem = new KtsProblem();
                    problem.Number = row.Number;
                    problem.DurationSeconds = row.DurationSeconds;
                    problem.LocalCycle = checkCycle;
                    problem.GlobalCycle = globalCycle;
                    problem.Message = "Условия не выполнены за " + row.DurationSeconds + " с проверки";
                    problem.Details.AddRange(failed);
                    return problem;
                }
            }
            return null;
        }

        Dictionary<string, double> ExecuteCycle(object instance, int ktNumber, int localCycle, KtsRunResult result)
        {
            // 1. Передать внешние значения (__in) в модель.
            Dictionary<string, double> ext = external.Snapshot();
            foreach (KeyValuePair<string, double> kv in ext)
                model.SetIn(instance, kv.Key, kv.Value);

            // 2. Шаг модели.
            model.Step(instance);

            // 3. Шаг эмуляции устройств ASUSIM (если заданы).
            foreach (KtsDevice d in devices.Devices)
            {
                d.Scan(
                    delegate(string key) { return external.Get(key); },
                    delegate(string key) { return model.GetOut(instance, key); },
                    delegate(string key, double value) { external.Set(key, value); });
            }

            globalCycle++;
            Dictionary<string, double> values = new Dictionary<string, double>();
            foreach (KeyValuePair<string, double> kv in external.Snapshot()) values[kv.Key] = kv.Value;
            foreach (KeyValuePair<string, double> kv in model.DumpOut(instance)) values[kv.Key] = kv.Value;
            Dictionary<string, double> priv = model.Dump(instance);
            foreach (KeyValuePair<string, double> kv in priv) values[kv.Key] = kv.Value;

            if (result != null)
            {
                result.Trace.Add(new KtsTraceEntry
                {
                    GlobalCycle = globalCycle,
                    Number = ktNumber,
                    LocalCycle = localCycle,
                    Values = values
                });
            }
            return values;
        }

        string BuildJournal(DateTime started, KtsRunResult result)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("KTsRunner — журнал прогона");
            sb.AppendLine("Начало: " + started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Модель: " + modelDescription);
            sb.AppendLine("KTs: " + document.Path);
            sb.AppendLine("Активных КТ: " + result.TotalKts);
            sb.AppendLine("Циклов выполнено: " + result.TotalCycles);
            if (result.ChecksDisabled)
                sb.AppendLine("Режим: проверки отключены (N=0 или нет строк KTs)");
            if (result.Problems.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("ПРОБЛЕМЫ:");
                foreach (KtsProblem p in result.Problems)
                {
                    if (p.Number > 0)
                        sb.AppendLine("КТ " + p.Number + ": " + p.Message + " (цикл КТ " + p.LocalCycle + ", общий цикл " + p.GlobalCycle + ")");
                    else
                        sb.AppendLine(p.Message);
                    foreach (string d in p.Details)
                        sb.AppendLine("  " + d);
                }
            }
            sb.AppendLine();
            sb.AppendLine("Итог: " + result.Verdict +
                (result.TotalKts > 0 ? " (пройдено " + result.PassedKts + " из " + result.TotalKts + " КТ)" : ""));
            return sb.ToString();
        }

        static void Report(Action<string> progress, string text)
        {
            if (progress != null) progress(text);
        }

        static string Format(double value)
        {
            return value.ToString("0.############", CultureInfo.InvariantCulture);
        }

        public static void SaveTrace(string path, IList<KtsTraceEntry> trace)
        {
            SortedDictionary<string, bool> names = new SortedDictionary<string, bool>(StringComparer.Ordinal);
            foreach (KtsTraceEntry e in trace)
                foreach (string key in e.Values.Keys)
                    names[key] = true;
            string[] columns = new string[names.Count];
            names.Keys.CopyTo(columns, 0);

            List<string> lines = new List<string>();
            StringBuilder header = new StringBuilder();
            header.Append("Cycle\tKT\tCycleInKT");
            foreach (string col in columns) header.Append('\t').Append(col);
            lines.Add(header.ToString());

            foreach (KtsTraceEntry e in trace)
            {
                StringBuilder line = new StringBuilder();
                line.Append(e.GlobalCycle.ToString(CultureInfo.InvariantCulture)).Append('\t');
                line.Append(e.Number.ToString(CultureInfo.InvariantCulture)).Append('\t');
                line.Append(e.LocalCycle.ToString(CultureInfo.InvariantCulture));
                foreach (string col in columns)
                {
                    line.Append('\t');
                    double v;
                    if (e.Values.TryGetValue(col, out v))
                        line.Append(v.ToString("R", CultureInfo.InvariantCulture));
                }
                lines.Add(line.ToString());
            }
            File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(true));
        }
    }
}
