using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

namespace KtsRunner
{
    // Скомпилированная модель: методы вызываются через reflection.
    public class KtsCompiledModel
    {
        readonly Type modelType;
        readonly MethodInfo stepMethod;
        readonly MethodInfo setMethod;
        readonly MethodInfo getMethod;
        readonly MethodInfo dumpMethod;
        readonly MethodInfo setInMethod;
        readonly MethodInfo getInMethod;
        readonly MethodInfo getOutMethod;
        readonly MethodInfo dumpInMethod;
        readonly MethodInfo dumpOutMethod;

        public KtsCompiledModel(Assembly assembly)
        {
            modelType = assembly.GetType("KtsModel");
            if (modelType == null) throw new InvalidOperationException("В скомпилированной модели нет класса KtsModel.");
            stepMethod = modelType.GetMethod("Step");
            setMethod = modelType.GetMethod("Set");
            getMethod = modelType.GetMethod("Get");
            dumpMethod = modelType.GetMethod("Dump");
            setInMethod = modelType.GetMethod("SetIn");
            getInMethod = modelType.GetMethod("GetIn");
            getOutMethod = modelType.GetMethod("GetOut");
            dumpInMethod = modelType.GetMethod("DumpIn");
            dumpOutMethod = modelType.GetMethod("DumpOut");
            if (stepMethod == null || setMethod == null || getMethod == null || dumpMethod == null ||
                setInMethod == null || getInMethod == null || getOutMethod == null ||
                dumpInMethod == null || dumpOutMethod == null)
                throw new InvalidOperationException("Скомпилированная модель не содержит ожидаемых методов.");
        }

        public object CreateInstance()
        {
            return Activator.CreateInstance(modelType);
        }

        public void Step(object instance)
        {
            stepMethod.Invoke(instance, null);
        }

        public void Set(object instance, string variable, double value)
        {
            setMethod.Invoke(instance, new object[] { variable, value });
        }

        public double Get(object instance, string variable)
        {
            return (double)getMethod.Invoke(instance, new object[] { variable });
        }

        public Dictionary<string, double> Dump(object instance)
        {
            return (Dictionary<string, double>)dumpMethod.Invoke(instance, null);
        }

        public void SetIn(object instance, string variable, double value)
        {
            setInMethod.Invoke(instance, new object[] { variable, value });
        }

        public double GetIn(object instance, string variable)
        {
            return (double)getInMethod.Invoke(instance, new object[] { variable });
        }

        public double GetOut(object instance, string variable)
        {
            return (double)getOutMethod.Invoke(instance, new object[] { variable });
        }

        public Dictionary<string, double> DumpIn(object instance)
        {
            return (Dictionary<string, double>)dumpInMethod.Invoke(instance, null);
        }

        public Dictionary<string, double> DumpOut(object instance)
        {
            return (Dictionary<string, double>)dumpOutMethod.Invoke(instance, null);
        }
    }

    public static class KtsModelCompiler
    {
        public static KtsCompiledModel Compile(string csharpPath)
        {
            if (string.IsNullOrEmpty(csharpPath)) throw new ArgumentException("Не указан файл модели C#.");
            if (!File.Exists(csharpPath)) throw new FileNotFoundException("Файл модели C# не найден.", csharpPath);

            string generated = ReadTextAuto(csharpPath);
            if (generated.Trim().Length == 0)
                throw new InvalidOperationException("Файл модели C# пуст.");

            string csc = FindCsc();
            string tempDir = Path.Combine(Path.GetTempPath(), "kts-runner-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string sourcePath = Path.Combine(tempDir, "KtsModel.cs");
            string dllPath = Path.Combine(tempDir, "KtsModel.dll");
            try
            {
                string source = BuildWrapper(generated);
                File.WriteAllText(sourcePath, source, new UTF8Encoding(true));

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = csc;
                psi.Arguments = "-nologo -target:library -r:System.dll -r:System.Core.dll -out:\"" + dllPath + "\" \"" + sourcePath + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0 || !File.Exists(dllPath))
                    {
                        string text = (stdout + "\n" + stderr).Trim();
                        throw new InvalidOperationException("Ошибка компиляции модели C#:" + Environment.NewLine + text);
                    }
                }

                byte[] bytes = File.ReadAllBytes(dllPath);
                Assembly assembly = Assembly.Load(bytes);
                return new KtsCompiledModel(assembly);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        static string FindCsc()
        {
            string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string[] candidates = new string[]
            {
                Path.Combine(windir, @"Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
                Path.Combine(windir, @"Microsoft.NET\Framework\v4.0.30319\csc.exe")
            };
            foreach (string candidate in candidates)
                if (File.Exists(candidate)) return candidate;
            throw new FileNotFoundException("Не найден csc.exe из .NET Framework 4.x.");
        }

        static string BuildWrapper(string generated)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine();
            sb.AppendLine("public sealed class KtsVars");
            sb.AppendLine("{");
            sb.AppendLine("    readonly Dictionary<string, double> values = new Dictionary<string, double>();");
            sb.AppendLine("    public double this[string key]");
            sb.AppendLine("    {");
            sb.AppendLine("        get { double v; return values.TryGetValue(key, out v) ? v : 0.0; }");
            sb.AppendLine("        set { values[key] = value; }");
            sb.AppendLine("    }");
            sb.AppendLine("    public Dictionary<string, double> Snapshot() { return new Dictionary<string, double>(values); }");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("public sealed class KtsModel");
            sb.AppendLine("{");
            sb.AppendLine("    public readonly KtsVars __private = new KtsVars();");
            sb.AppendLine("    public readonly KtsVars __in = new KtsVars();");
            sb.AppendLine("    public readonly KtsVars __out = new KtsVars();");
            sb.AppendLine("    public readonly KtsVars __ext = new KtsVars();");
            sb.AppendLine("    public void Set(string key, double value) { __private[key] = value; }");
            sb.AppendLine("    public double Get(string key) { return __private[key]; }");
            sb.AppendLine("    public Dictionary<string, double> Dump() { return __private.Snapshot(); }");
            sb.AppendLine("    public void SetIn(string key, double value) { __in[key] = value; }");
            sb.AppendLine("    public double GetIn(string key) { return __in[key]; }");
            sb.AppendLine("    public double GetOut(string key) { return __out[key]; }");
            sb.AppendLine("    public Dictionary<string, double> DumpIn() { return __in.Snapshot(); }");
            sb.AppendLine("    public Dictionary<string, double> DumpOut() { return __out.Snapshot(); }");
            sb.AppendLine("    public void Step()");
            sb.AppendLine("    {");
            sb.AppendLine(generated);
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        static string ReadTextAuto(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch
            {
                return Encoding.GetEncoding(1251).GetString(bytes);
            }
        }
    }
}
