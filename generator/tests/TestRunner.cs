using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public static class TestRunner
{
    public static int Passed = 0;
    public static int Failed = 0;
    public static string Root;

    public static void Main(string[] args)
    {
        Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\.."));
        string mode = args.Length > 0 ? args[0] : "--all";
        if (mode == "--unit" || mode == "--all")
        {
            UnitPositions.Run();
            UnitParams.Run();
            UnitBuiltins.Run();
            UnitNewTemplates.Run();
            UnitInputs.Run();
            UnitStudio.Run();
            UnitAsusim.Run();
        }
        if (mode == "--integration" || mode == "--all") IntegrationCmain.Run();
        if (mode == "--e2e" || mode == "--all") E2ECli.Run();
        Console.WriteLine("PASS=" + Passed + " FAIL=" + Failed);
        Environment.Exit(Failed == 0 ? 0 : 1);
    }

    public static void Ok(string name, bool condition)
    {
        if (condition) Passed++;
        else
        {
            Failed++;
            Console.WriteLine("FAIL: " + name);
        }
    }

    public static void Eq(string name, string expected, string actual)
    {
        if (expected == actual) Passed++;
        else
        {
            Failed++;
            Console.WriteLine("FAIL: " + name + " expected=[" + expected + "] actual=[" + actual + "]");
        }
    }

    public static void Contains(string name, string text, string part)
    {
        Ok(name, text.Contains(part));
    }

    public static string Capture(Action action)
    {
        StringWriter sw = new StringWriter();
        sw.NewLine = "\r\n";
        Program.Writer = sw;
        Program.Errors = 0;
        action();
        return sw.ToString().TrimEnd('\r', '\n');
    }

    public static string RunCmain(List<string[]> rows)
    {
        StringWriter sw = new StringWriter();
        sw.NewLine = "\r\n";
        Program.Writer = sw;
        Program.Errors = 0;
        Program.Cmain(rows);
        return sw.ToString();
    }
}
