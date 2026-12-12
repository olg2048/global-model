using System;
using System.IO;
using System.Text;
using System.Diagnostics;

public static class E2ECli
{
    public static void Run()
    {
        string exe = Path.Combine(TestRunner.Root, "generator", "runner", "model-gen.exe");
        if (!File.Exists(exe))
        {
            TestRunner.Ok("e2e.exe.exists", false);
            return;
        }

        string gnrc = Path.Combine(TestRunner.Root, "generator", "data", "GNRC.xlsx");
        string tpl = Path.Combine(TestRunner.Root, "templates");
        string golden = Path.Combine(TestRunner.Root, "generator", "tests", "golden.txt");
        string temp = Path.Combine(Path.GetTempPath(), "ck201-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string out1 = Path.Combine(temp, "out1.txt");
            string stdout = "";
            string stderr = "";
            int code;

            RunExe(exe, "--gnrc \"" + gnrc + "\" --templates \"" + tpl + "\" --out \"" + out1 + "\"", ref stdout, ref stderr, out code);
            TestRunner.Eq("e2e.exit", "0", code.ToString());
            TestRunner.Eq("e2e.stdout.silent", "", stdout);
            TestRunner.Eq("e2e.stderr.silent", "", stderr);
            TestRunner.Ok("e2e.file.exists", File.Exists(out1));
            TestRunner.Ok("e2e.golden", FilesEqual(out1, golden));

            string out2 = Path.Combine(temp, "out2.txt");
            RunExe(exe, "--gnrc \"" + gnrc + "\" --templates \"" + tpl + "\" --out \"" + out2 + "\"", ref stdout, ref stderr, out code);
            TestRunner.Ok("e2e.determinism", FilesEqual(out1, out2));

            byte[] bytes = File.ReadAllBytes(out1);
            TestRunner.Ok("e2e.no.bom", !(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF));
            TestRunner.Ok("e2e.crlf", ContainsBytes(bytes, new byte[] { 13, 10 }));
            string fullGnrc = Path.Combine(TestRunner.Root, "examples", "GNRC", "GNRC.xlsx");
            if (File.Exists(fullGnrc))
            {
                string outFull = Path.Combine(temp, "full.txt");
                RunExe(exe, "--gnrc \"" + fullGnrc + "\" --templates \"" + tpl + "\" --out \"" + outFull + "\"", ref stdout, ref stderr, out code);
                byte[] fullBytes = File.ReadAllBytes(outFull);
                TestRunner.Ok("e2e.cp1251", ContainsBytes(fullBytes, Encoding.GetEncoding(1251).GetBytes("Лист")));
            }
            else
            {
                TestRunner.Ok("e2e.cp1251", false);
            }

            RunExe(exe, "--gnrc \"" + Path.Combine(temp, "none.xlsx") + "\" --templates \"" + tpl + "\" --out \"" + Path.Combine(temp, "x.txt") + "\"", ref stdout, ref stderr, out code);
            TestRunner.Eq("e2e.missing.gnrc.exit", "2", code.ToString());
            TestRunner.Ok("e2e.missing.gnrc.stderr", stderr.Contains("Не найден GNRC"));

            RunExe(exe, "--gnrc \"" + gnrc + "\" --templates \"" + Path.Combine(temp, "none") + "\" --out \"" + Path.Combine(temp, "y.txt") + "\"", ref stdout, ref stderr, out code);
            TestRunner.Eq("e2e.missing.templates.exit", "2", code.ToString());
            TestRunner.Ok("e2e.missing.templates.stderr", stderr.Contains("Не найдена папка шаблонов"));

            string out3 = Path.Combine(temp, "new", "out3.txt");
            RunExe(exe, "--gnrc \"" + gnrc + "\" --templates \"" + tpl + "\" --out \"" + out3 + "\"", ref stdout, ref stderr, out code);
            TestRunner.Eq("e2e.create.out.dir", "0", code.ToString());
            TestRunner.Ok("e2e.create.out.file", File.Exists(out3));
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    static void RunExe(string exe, string args, ref string stdout, ref string stderr, out int code)
    {
        ProcessStartInfo psi = new ProcessStartInfo();
        psi.FileName = exe;
        psi.Arguments = args;
        psi.WorkingDirectory = TestRunner.Root;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.CreateNoWindow = true;
        Process p = Process.Start(psi);
        stdout = p.StandardOutput.ReadToEnd();
        stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        code = p.ExitCode;
    }

    static bool FilesEqual(string a, string b)
    {
        byte[] ba = File.ReadAllBytes(a);
        byte[] bb = File.ReadAllBytes(b);
        if (ba.Length != bb.Length) return false;
        for (int i = 0; i < ba.Length; i++)
            if (ba[i] != bb[i]) return false;
        return true;
    }

    static bool ContainsBytes(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length) return false;
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    ok = false;
                    break;
                }
            }
            if (ok) return true;
        }
        return false;
    }
}
