using System;
using System.Collections.Generic;
using System.IO;
using GnrcStudio;

// Проверки ядра Gnrc Studio: загрузка, правка входа, экспорт без записи в Excel.
public static class UnitStudio
{
    public static void Run()
    {
        string gnrc = Path.Combine(TestRunner.Root, @"generator\data\GNRC.xlsx");
        string ports = Path.Combine(TestRunner.Root, @"generator\data\ports.json");
        GnrcDocument doc = GnrcDocument.Load(gnrc, ports);

        TestRunner.Ok("studio nodes", doc.Nodes.Count > 400);
        TestRunner.Ok("studio edges", doc.Edges.Count > 500);
        TestRunner.Ok("studio externals", doc.Externals.Count > 100);

        GnrcNode node = doc.FindCoord("C02001");
        TestRunner.Ok("studio find C02001", node != null && node.Type == "EQ");
        TestRunner.Eq("studio input A", "M201_R", doc.GetInputValue("C02001", "A"));
        TestRunner.Eq("studio input B", "1", doc.GetInputValue("C02001", "B"));

        bool dirtyBefore = doc.HasChanges;
        TestRunner.Ok("studio initially clean", !dirtyBefore);

        string error;
        TestRunner.Ok("studio set input", doc.SetInput("C02001", "A", "TEST_SIGNAL", out error));
        TestRunner.Eq("studio set readback", "TEST_SIGNAL", doc.GetInputValue("C02001", "A"));
        TestRunner.Ok("studio dirty after set", doc.HasChanges);
        TestRunner.Eq("studio row 3", "TEST_SIGNAL,1", doc.Rows[2][3]);

        TestRunner.Ok("studio restore input", doc.SetInput("C02001", "A", "M201_R", out error));
        TestRunner.Ok("studio clean after restore", !doc.HasChanges);

        TestRunner.Ok("studio reject comma", !doc.SetInput("C02001", "A", "A,B", out error));
        TestRunner.Ok("studio reject unknown port", !doc.SetInput("C02001", "ZZ", "X", out error));

        string outPath = Path.Combine(Path.GetTempPath(), "ck201-studio-export.txt");
        if (File.Exists(outPath)) File.Delete(outPath);
        ExportResult export = doc.Export(Path.Combine(TestRunner.Root, @"generator\templates"), outPath);
        TestRunner.Ok("studio export ok", export.Ok);
        TestRunner.Ok("studio export file", File.Exists(outPath) && new FileInfo(outPath).Length > 1000);
        string text = File.ReadAllText(outPath, System.Text.Encoding.GetEncoding(1251));
        TestRunner.Contains("studio export content", text, "COMP_OBEST");
        try { File.Delete(outPath); } catch { }
    }
}
