using System;
using System.Collections.Generic;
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

        AsusimInstanceInfo model = export.ModelInstanceFor(doc);
        TestRunner.Eq("asusim device model", model == null ? "" : model.Name, "STENDER_MODEL");
        string devicePort;
        AsusimInstanceInfo srcN2 = export.FindDeviceSource("N2_Press_PV", model, out devicePort);
        TestRunner.Eq("asusim device source n2", srcN2 == null ? "" : srcN2.Name + "." + devicePort, "N2_Press.PV");
        AsusimInstanceInfo srcCmd = export.FindDeviceSource("Pump1_CMV", model, out devicePort);
        TestRunner.Eq("asusim device source cmd", srcCmd == null ? "" : srcCmd.Name + "." + devicePort, "Pump1.CMV");
        AsusimInstanceInfo dstPn1 = export.FindDeviceTarget("PN1_MPV", model, out devicePort);
        TestRunner.Eq("asusim device target pn1", dstPn1 == null ? "" : dstPn1.Name + "." + devicePort, "PN1.MPV");
        AsusimInstanceInfo dstLp = export.FindDeviceTarget("LP_MPV", model, out devicePort);
        TestRunner.Eq("asusim device target lp", dstLp == null ? "" : dstLp.Name + "." + devicePort, "LP.MPV");
        TestRunner.Ok("asusim device project link in", srcN2 != null && export.ProjectLinks(doc, srcN2).Count > 0);
        TestRunner.Ok("asusim device project link out", dstPn1 != null && export.ProjectLinks(doc, dstPn1).Count > 0);

        string unboundPath = Path.Combine(TestRunner.Root, @"generator\tests\fixtures\asusim_export_stender_unbound.json");
        AsusimExport unbound = AsusimExport.Load(unboundPath);
        AsusimAutoBindResult bind = unbound.AutoBind(doc);
        TestRunner.Eq("asusim autobind model", "STENDER_MODEL", bind.ModelInstance);
        TestRunner.Eq("asusim autobind changes", "8", bind.Changes.Count.ToString());
        TestRunner.Eq("asusim autobind already", "0", bind.AlreadyBound.ToString());
        TestRunner.Eq("asusim autobind unmatched", "1", bind.Unmatched.Count.ToString());
        TestRunner.Contains("asusim autobind json", bind.Json, "STENDER_MODEL_PN1_MPV");

        List<ProbeMap.InputInfo> probeInputs = ProbeMap.Inputs(doc);
        TestRunner.Eq("probe inputs count", "6", probeInputs.Count.ToString());
        bool probeHasN2 = false;
        foreach (ProbeMap.InputInfo pi in probeInputs) if (pi.Name == "N2_Press_PV") probeHasN2 = true;
        TestRunner.Ok("probe inputs n2", probeHasN2);
        List<string> probeVars = ProbeMap.AllVariables(doc);
        TestRunner.Ok("probe vars external in", probeVars.Contains("__in[\"N2_Press_PV\"]"));
        TestRunner.Ok("probe vars external out", probeVars.Contains("__out[\"PN1_MPV\"]"));
        TestRunner.Ok("probe vars private", probeVars.Contains("__private[\"VALVE_OPEN\"]"));
        string probeText = ProbeGenerator.BuildPre(doc) + ProbeGenerator.BuildPost(doc);
        TestRunner.Contains("probe pre marker", probeText, "GM-PROBE-PRE-BEGIN");
        TestRunner.Contains("probe post marker", probeText, "GM-PROBE-POST-BEGIN");
        TestRunner.Contains("probe command path", probeText, "gm-probe-cmd.txt");
        TestRunner.Contains("probe state path", probeText, "gm-probe-state.txt");
        TestRunner.Contains("probe override n2", probeText, "gmPParts[0] == \"N2_Press_PV\"");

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
            File.WriteAllText(bindPath, "{}");
            File.SetLastWriteTimeUtc(bindPath, DateTime.UtcNow.AddSeconds(5));
            TestRunner.Eq("asusim history latest exchange", bindPath, AsusimHistory.LatestExchange(doc));
        }
        finally
        {
            try { Directory.Delete(histRoot, true); } catch { }
        }
    }
}
