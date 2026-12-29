using System;
using System.IO;
using GnrcStudio;

// Импорт экспорта АСУСИМ: шаблоны, экземпляры, связи, проверка сигналов и автопривязки.
public static class UnitAsusim
{
    public static void Run()
    {
        string path = Path.Combine(TestRunner.Root, @"generator\tests\fixtures\asusim_export_stender.json");
        AsusimExport export = AsusimExport.Load(path);
        TestRunner.Eq("asusim templates", "4", export.Templates.Count.ToString());
        TestRunner.Eq("asusim instances", "7", export.Instances.Count.ToString());

        string report = export.BuildReport(null);
        TestRunner.Contains("asusim link n2", report, "N2_Press.PV  →  STENDER_MODEL.N2_Press_PV");
        TestRunner.Contains("asusim link pn1", report, "STENDER_MODEL.PN1_MPV  →  PN1.MPV");
        TestRunner.Contains("asusim const n2", report, "N2_Press.MPV  =  5  (константа)");
        TestRunner.Contains("asusim signal pn1", report, "выход PV → PN1_PV");

        string gnrc = Path.Combine(TestRunner.Root, @"examples\example_Stender\example_Stender.xlsx");
        string ports = Path.Combine(TestRunner.Root, @"generator\data\ports.json");
        GnrcDocument doc = GnrcDocument.Load(gnrc, ports);
        string full = export.BuildReport(doc);
        TestRunner.Contains("asusim project n2", full, "[есть] N2_Press_PV");
        TestRunner.Contains("asusim project out", full, "выход STENDER_MODEL.PN1_MPV → STENDER_MODEL_PN1_MPV → PN1.MPV");
        TestRunner.Contains("asusim project scen", full, "вход STENDER_MODEL.SCEN_RESET = константа 0");

        string unboundPath = Path.Combine(TestRunner.Root, @"generator\tests\fixtures\asusim_export_stender_unbound.json");
        AsusimExport unbound = AsusimExport.Load(unboundPath);
        AsusimAutoBindResult bind = unbound.AutoBind(doc);
        TestRunner.Eq("asusim autobind model", "STENDER_MODEL", bind.ModelInstance);
        TestRunner.Eq("asusim autobind changes", "8", bind.Changes.Count.ToString());
        TestRunner.Eq("asusim autobind already", "0", bind.AlreadyBound.ToString());
        TestRunner.Eq("asusim autobind unmatched", "1", bind.Unmatched.Count.ToString());
        TestRunner.Contains("asusim autobind json", bind.Json, "STENDER_MODEL_PN1_MPV");

        string histRoot = Path.Combine(Path.GetTempPath(), "asusim-hist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(histRoot);
        try
        {
            doc.GnrcPath = Path.Combine(histRoot, "p.xlsx");
            string saved = AsusimHistory.SaveImported(doc, unboundPath);
            TestRunner.Ok("asusim history saved", File.Exists(saved) && saved.IndexOf(".asusim", StringComparison.Ordinal) >= 0);
            TestRunner.Eq("asusim history latest", saved, AsusimHistory.LatestImport(doc));
            string bindPath = AsusimHistory.SuggestBindingsPath(doc, saved);
            TestRunner.Eq("asusim history bindings", AsusimHistory.DirFor(doc), Path.GetDirectoryName(bindPath));
        }
        finally
        {
            try { Directory.Delete(histRoot, true); } catch { }
        }
    }
}
