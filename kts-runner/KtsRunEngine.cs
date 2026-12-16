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

    public class KtsRunEngine
    {
        readonly KtsDocument document;
        readonly KtsCompiledModel model;

        public KtsRunEngine(KtsDocument document, KtsCompiledModel model)
        {
            this.document = document;
            this.model = model;
        }

        public KtsRunResult Run(Func<bool> stopRequested, Action<string> progress)
        {
            KtsRunResult result = new KtsRunResult();
            result.ChecksDisabled = document.ChecksDisabled;
            result.TotalKts = document.ActiveRows.Count;
            DateTime started = DateTime.Now;
            object instance = model.CreateInstance();
            int globalCycle = 0;

            try
            {
                if (document.ChecksDisabled)
                {
                    Report(progress, "Проверки отключены — модель выполняется без проверок.");
                    while (!stopRequested())
                    {
                        model.Step(instance);
                        globalCycle++;
                        result.Trace.Add(new KtsTraceEntry
                        {
                            GlobalCycle = globalCycle,
                            Number = 0,
                            LocalCycle = globalCycle,
                            Values = model.Dump(instance)
                        });
                        if (globalCycle % 200 == 0)
                            Report(progress, "Проверки отключены · цикл " + globalCycle);
                        // Свободный прогон: небольшой шаг, чтобы не переполнять память трассы.
                        Thread.Sleep(5);
                    }
                    result.Stopped = true;
                    result.Verdict = "ОСТАНОВЛЕНО";
                    result.TotalCycles = globalCycle;
                    result.JournalText = BuildJournal(started, result, null);
                    return result;
                }

                foreach (KtsRow row in document.ActiveRows)
                {
                    if (stopRequested())
                    {
                        result.Stopped = true;
                        break;
                    }

                    Report(progress, "КТ " + row.Number + " · длительность " + row.DurationSeconds + " с");
                    KtsProblem failure = RunRow(instance, row, ref globalCycle, stopRequested, result);
                    if (result.Stopped) break;
                    if (failure == null)
                    {
                        result.PassedKts++;
                    }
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
                result.JournalText = BuildJournal(started, result, null);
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
                result.JournalText = BuildJournal(started, result, p.Message);
            }
            return result;
        }

        KtsProblem RunRow(object instance, KtsRow row, ref int globalCycle, Func<bool> stopRequested, KtsRunResult result)
        {
            // Значения начала записываются один раз на первом цикле КТ.
            foreach (KtsStartValue sv in row.Start)
                model.Set(instance, sv.Variable, sv.Value);

            int localCycle = 0;
            while (localCycle < row.DurationSeconds)
            {
                if (stopRequested())
                {
                    result.Stopped = true;
                    return null;
                }

                model.Step(instance);
                localCycle++;
                globalCycle++;
                Dictionary<string, double> values = model.Dump(instance);
                result.Trace.Add(new KtsTraceEntry
                {
                    GlobalCycle = globalCycle,
                    Number = row.Number,
                    LocalCycle = localCycle,
                    Values = values
                });

                List<string> failed = new List<string>();
                foreach (KtsCondition condition in row.Conditions)
                {
                    double actual;
                    if (!values.TryGetValue(condition.Variable, out actual)) actual = 0.0;
                    if (!condition.Check(actual))
                    {
                        failed.Add(condition.ExpectedText() + " (факт " + Format(actual) + ")");
                    }
                }

                if (failed.Count == 0)
                    return null;

                if (localCycle >= row.DurationSeconds)
                {
                    KtsProblem problem = new KtsProblem();
                    problem.Number = row.Number;
                    problem.DurationSeconds = row.DurationSeconds;
                    problem.LocalCycle = localCycle;
                    problem.GlobalCycle = globalCycle;
                    problem.Message = "Условия не выполнены за " + row.DurationSeconds + " с";
                    problem.Details.AddRange(failed);
                    return problem;
                }
            }
            return null;
        }

        string BuildJournal(DateTime started, KtsRunResult result, string fatal)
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

        public string modelDescription = "";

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
