using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public static class IntegrationCmain
{
    public static void Run()
    {
        string oldTemplates = Program.TemplatesDir;
        Program.TemplatesDir = Path.Combine(TestRunner.Root, "generator", "templates");

        List<string[]> rows = new List<string[]>();
        rows.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rows.Add(new string[] { "TON", "C1", "", "IN=A,PT=5", "OUT=Q", "", "", "+" });
        rows.Add(new string[] { "TON", "C2", "", "IN=A,PT=5", "OUT=Q", "", "", "" });
        rows.Add(new string[] { "//", "COMMENT", "", "", "", "", "", "+" });
        rows.Add(new string[] { "", "", "", "", "", "", "", "" });
        rows.Add(new string[] { "TON", "C3", "", "IN=A,PT=5", "OUT=Q", "", "", "+" });

        string s = TestRunner.RunCmain(rows);
        TestRunner.Contains("int.ton.in", s, "__private[\"C1_IN\"]");
        TestRunner.Contains("int.ton.out", s, "__private[\"OUT\"]=__private[\"C1_Q\"]");
        TestRunner.Ok("int.skip.no.plus", !s.Contains("C2_IN"));
        TestRunner.Contains("int.comment", s, "// COMMENT");
        TestRunner.Ok("int.stop.empty.a", !s.Contains("C3_IN"));
        TestRunner.Ok("int.no.errors", Program.Errors == 0);

        List<string[]> rowsE = new List<string[]>();
        rowsE.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rowsE.Add(new string[] { "TON", "C9", "", "IN=A,PT=5", "", "", "", "+" });
        string sE = TestRunner.RunCmain(rowsE);
        TestRunner.Contains("int.empty.e", sE, "__private[\"C9_IN\"]");

        List<string[]> rowsM = new List<string[]>();
        rowsM.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rowsM.Add(new string[] { "MOVEN", "C3", "", "IN=RUN,IN1=A,IN2=B,IN3=C,IN4=D,IN5=E,IN6=F,IN7=G,IN8=H,IN9=I,IN10=J,", "O1=OUT1,O2=OUT2,O3=OUT3,O4=OUT4,O5=OUT5,O6=OUT6,O7=OUT7,O8=OUT8,O9=OUT9,O10=OUT10,", "", "", "+" });
        string sM = TestRunner.RunCmain(rowsM);
        TestRunner.Contains("int.moven.out10", sM, "__private[\"O10\"]=__private[\"C3_OUT10\"]; //MOVEN");

        List<string[]> rowsU = new List<string[]>();
        rowsU.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rowsU.Add(new string[] { "UNKNOWN", "C4", "", "IN=A", "Q=OUT", "", "", "+" });
        string sU = TestRunner.RunCmain(rowsU);
        TestRunner.Ok("int.unknown.ignored", !sU.Contains("C4"));
        TestRunner.Ok("int.unknown.no.error", Program.Errors == 0);

        string temp = Path.Combine(Path.GetTempPath(), "ck201-missing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        Program.TemplatesDir = temp;
        List<string[]> rowsMiss = new List<string[]>();
        rowsMiss.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rowsMiss.Add(new string[] { "TON", "C5", "", "IN=A,PT=5", "OUT=Q", "", "", "+" });
        TextWriter oldErr = Console.Error;
        StringWriter errSw = new StringWriter();
        Console.SetError(errSw);
        try
        {
            TestRunner.RunCmain(rowsMiss);
        }
        finally
        {
            Console.SetError(oldErr);
        }
        TestRunner.Ok("int.missing.template.error", Program.Errors == 1);
        TestRunner.Ok("int.missing.template.message", errSw.ToString().Contains("ОШИБКА"));
        Directory.Delete(temp, true);

        Program.TemplatesDir = oldTemplates;
    }
}
