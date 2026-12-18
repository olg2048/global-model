using System;
using System.IO;
using System.Text;

namespace KtsRunner
{
    // Проверочный headless-режим KTsRunner: --verify --model <C#-файл> --kts <KTs.tsv> --out <журнал>
    public static class KtsVerify
    {
        public static int Run(string[] args)
        {
            string modelPath = "";
            string ktsPath = "";
            string outPath = "";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--model" && i + 1 < args.Length) modelPath = args[++i];
                else if (args[i] == "--kts" && i + 1 < args.Length) ktsPath = args[++i];
                else if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];
            }
            try
            {
                if (modelPath.Length == 0 || ktsPath.Length == 0 || outPath.Length == 0)
                    throw new ArgumentException("Ожидаются --model, --kts и --out.");
                KtsDocument doc = KtsDocument.Load(ktsPath);
                KtsCompiledModel model = KtsModelCompiler.Compile(modelPath);
                KtsDeviceSet devices = KtsDeviceSet.LoadNear(ktsPath);
                KtsExternalState external = new KtsExternalState();
                KtsRunEngine engine = new KtsRunEngine(doc, model, devices, external);
                engine.modelDescription = modelPath;
                KtsRunResult result = engine.Run(
                    delegate { return false; },
                    null,
                    delegate(KtsRow row)
                    {
                        // В проверочном режиме команды персонала подаются автоматически.
                        if (row != null) external.SetAll(row.WaitCommands);
                    },
                    null);
                File.WriteAllText(outPath, result.JournalText ?? "", new UTF8Encoding(true));
                return result.Success ? 0 : 1;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(outPath, "KTsRunner verify error: " + ex.Message + Environment.NewLine, new UTF8Encoding(true)); } catch { }
                return 2;
            }
        }
    }
}
