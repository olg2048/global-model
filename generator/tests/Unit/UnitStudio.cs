using System;
using System.Collections.Generic;
using System.IO;
using GnrcStudio;

// Проверки ядра Gnrc Studio: загрузка, правка входа, экспорт без записи в Excel.
public static class UnitStudio
{
    public static void Run()
    {
        string gnrc = Path.Combine(TestRunner.Root, @"examples\example_Stender\example_Stender.xlsx");
        string ports = Path.Combine(TestRunner.Root, @"generator\data\ports.json");
        GnrcDocument doc = GnrcDocument.Load(gnrc, ports);

        TestRunner.Ok("studio nodes", doc.Nodes.Count == 6);
        TestRunner.Ok("studio edges", doc.Edges.Count == 3);
        TestRunner.Ok("studio externals", doc.Externals.Count == 6);
        ValidationReport exampleReport = doc.Validate();
        TestRunner.Eq("studio example validation errors", "0", exampleReport.Errors.ToString());

        GnrcNode node = doc.FindCoord("C70001");
        TestRunner.Ok("studio find C70001", node != null && node.Type == "MOVE");
        TestRunner.Eq("studio node sheet", "70", node.Sheet);
        TestRunner.Eq("studio node block", "001", node.Block);
        TestRunner.Eq("studio input IN", "N2_Press-PV", doc.GetInputValue("C70001", "IN"));
        TestRunner.Eq("studio param P0", "5", doc.GetParamValue("C70003", "P0"));

        bool dirtyBefore = doc.HasChanges;
        TestRunner.Ok("studio initially clean", !dirtyBefore);

        string error;
        TestRunner.Ok("studio set input", doc.SetInput("C70003", "RUN", "TEST_SIGNAL", out error));
        TestRunner.Eq("studio set readback", "TEST_SIGNAL", doc.GetInputValue("C70003", "RUN"));
        TestRunner.Ok("studio dirty after set", doc.HasChanges);
        TestRunner.Contains("studio row input", doc.Rows[doc.FindCoord("C70003").ExcelRow - 1][3], "RUN=TEST_SIGNAL");

        TestRunner.Ok("studio set value", doc.SetValue("C70003", "RUN", "0", out error));
        TestRunner.Eq("studio value readback", "0", doc.GetInputValueOverride("C70003", "RUN"));
        TestRunner.Eq("studio value keeps link", "TEST_SIGNAL", doc.GetInputValue("C70003", "RUN"));
        TestRunner.Contains("studio value row I", doc.Rows[doc.FindCoord("C70003").ExcelRow - 1][8], "RUN=0");

        string valueOut = Path.Combine(Path.GetTempPath(), "ck201-studio-value.txt");
        if (File.Exists(valueOut)) File.Delete(valueOut);
        ExportResult valueExport = doc.Export(Path.Combine(TestRunner.Root, @"templates"), valueOut);
        TestRunner.Ok("studio value export ok: " + valueExport.ErrorText, valueExport.Ok);
        if (File.Exists(valueOut))
        {
            string valueText = File.ReadAllText(valueOut, System.Text.Encoding.GetEncoding(1251));
            TestRunner.Contains("studio value export content", valueText, "__private[\"C70003_RUN\"]=0;");
            try { File.Delete(valueOut); } catch { }
        }

        TestRunner.Ok("studio clear value", doc.SetValue("C70003", "RUN", "", out error));
        TestRunner.Eq("studio value cleared", "", doc.GetInputValueOverride("C70003", "RUN"));

        TestRunner.Ok("studio set param value", doc.SetParamValue("C70003", "P0", "77", out error));
        TestRunner.Eq("studio param value readback", "77", doc.GetParamValueOverride("C70003", "P0"));
        TestRunner.Eq("studio param link kept", "5", doc.GetParamValue("C70003", "P0"));
        TestRunner.Ok("studio clear param value", doc.SetParamValue("C70003", "P0", "", out error));
        TestRunner.Eq("studio param value cleared", "", doc.GetParamValueOverride("C70003", "P0"));

        TestRunner.Ok("studio restore input", doc.SetInput("C70003", "RUN", "Pump1-CMV", out error));
        TestRunner.Ok("studio clean after restore", !doc.HasChanges);

        TestRunner.Ok("studio reject comma", !doc.SetInput("C70003", "RUN", "A,B", out error));
        TestRunner.Ok("studio reject unknown port", !doc.SetInput("C70003", "ZZ", "X", out error));

        string outPath = Path.Combine(Path.GetTempPath(), "ck201-studio-export.txt");
        if (File.Exists(outPath)) File.Delete(outPath);
        ExportResult export = doc.Export(Path.Combine(TestRunner.Root, @"templates"), outPath);
        TestRunner.Ok("studio export ok", export.Ok);
        TestRunner.Ok("studio export file", File.Exists(outPath) && new FileInfo(outPath).Length > 1000);
        string text = File.ReadAllText(outPath, System.Text.Encoding.GetEncoding(1251));
        TestRunner.Contains("studio export content", text, "Pump1_PV");
        try { File.Delete(outPath); } catch { }

        // Новый проект: блоки, имя, выходы, параметры, признак +, удаление.
        GnrcDocument fresh = GnrcDocument.Create(ports);
        TestRunner.Ok("studio new is new", fresh.IsNew && fresh.Nodes.Count == 0);
        TestRunner.Eq("studio new coord", "C01001", fresh.SuggestCoord());

        GnrcNode eq = fresh.AddBlock("EQ", "C02001", "TEST_EQ", out error);
        TestRunner.Ok("studio add EQ", eq != null && eq.Type == "EQ");
        TestRunner.Eq("studio add count", "1", fresh.Nodes.Count.ToString());
        TestRunner.Ok("studio add duplicate rejected", fresh.AddBlock("EQ", "C02001", "", out error) == null);
        TestRunner.Ok("studio add bad coord rejected", fresh.AddBlock("EQ", "X1", "", out error) == null);
        TestRunner.Ok("studio add short coord rejected", fresh.AddBlock("EQ", "C0201", "", out error) == null);
        TestRunner.Ok("studio add unknown type rejected", fresh.AddBlock("NOPE", "C09999", "", out error) == null);
        TestRunner.Ok("studio position created", fresh.FindCoord("C02001").HasPosition);
        TestRunner.Ok("studio set position", fresh.SetPosition("C02001", 120, 80, out error));
        TestRunner.Eq("studio position X", "120", fresh.GetPosX("C02001").ToString());
        TestRunner.Eq("studio position Y", "80", fresh.GetPosY("C02001").ToString());
        TestRunner.Eq("studio position row J", "120", fresh.Rows[1][9]);
        TestRunner.Eq("studio next coord", "C01001", fresh.SuggestCoord());

        List<InputState> inputStates = fresh.InputStates(fresh.FindCoord("C02001"));
        TestRunner.Eq("studio input states count", "2", inputStates.Count.ToString());
        TestRunner.Eq("studio input state no link", "A = нет связи", inputStates[0].Text);
        TestRunner.Ok("studio input state disconnected", !inputStates[0].Connected);

        TestRunner.Ok("studio set name", fresh.SetName("C02001", "NEW_NAME", out error));
        TestRunner.Eq("studio name readback", "NEW_NAME", fresh.FindCoord("C02001").Name);

        string outPort = fresh.FindCoord("C02001").Outputs[0].Port;
        TestRunner.Ok("studio set output", fresh.SetOutput("C02001", outPort, "TEST_OUT", out error));
        TestRunner.Eq("studio output readback", "TEST_OUT", fresh.GetOutputValue("C02001", outPort));

        GnrcNode ch = fresh.AddBlock("CH_2", "C02002", "TEST_CH", out error);
        TestRunner.Ok("studio add CH_2", ch != null && ch.Params.Count > 0);
        if (ch != null && ch.Params.Count > 0)
        {
            string param = ch.Params[0].Name;
            TestRunner.Ok("studio set param", fresh.SetParam("C02002", param, "77", out error));
            TestRunner.Eq("studio param readback", "77", fresh.GetParamValue("C02002", param));
            TestRunner.Ok("studio remove param", fresh.SetParam("C02002", param, "", out error));
        }

        TestRunner.Ok("studio disable plus", fresh.SetPlus("C02001", false, out error));
        TestRunner.Ok("studio disabled hidden", !fresh.FindCoord("C02001").Enabled && fresh.AllNodes.Count == 2);
        TestRunner.Ok("studio enable plus", fresh.SetPlus("C02001", true, out error));
        TestRunner.Ok("studio enabled visible", fresh.FindCoord("C02001").Enabled);
        bool setA = fresh.SetInput("C02001", "A", "TEST_A", out error);
        TestRunner.Ok("studio new input A: " + error, setA);
        inputStates = fresh.InputStates(fresh.FindCoord("C02001"));
        TestRunner.Eq("studio input state link", "A = TEST_A", inputStates[0].Text);
        TestRunner.Ok("studio input state connected", inputStates[0].Connected);

        // Значение колонки I видно на диаграмме и в отчёте даже без связи.
        InputPort valuePort = new InputPort();
        valuePort.Port = "A";
        valuePort.Value = "5";
        TestRunner.Eq("studio input effective value", "= 5", valuePort.EffectiveText);
        InputPort linkPort = new InputPort();
        linkPort.Port = "A";
        linkPort.Signal = "SIG";
        TestRunner.Eq("studio input effective link", "SIG", linkPort.EffectiveText);
        linkPort.Inverted = true;
        TestRunner.Eq("studio input inverted without @", "SIG", linkPort.EffectiveText);
        InputState valueState = new InputState();
        valueState.Port = "A";
        valueState.Value = "5";
        TestRunner.Eq("studio input state value", "A = значение 5", valueState.Text);
        TestRunner.Ok("studio input state value provided", valueState.Provided && !valueState.Connected);
        bool setB = fresh.SetInput("C02001", "B", "1", out error);
        TestRunner.Ok("studio new input B: " + error, setB);

        // Раскладка по связям: цепочка слева направо, параллельные ветви в одном столбце.
        GnrcDocument layout = GnrcDocument.Create(ports);
        TestRunner.Ok("studio arrange add A", layout.AddBlock("EQ", "C02001", "", out error) != null);
        TestRunner.Ok("studio arrange add B", layout.AddBlock("EQ", "C02002", "", out error) != null);
        TestRunner.Ok("studio arrange add C", layout.AddBlock("EQ", "C02003", "", out error) != null);
        TestRunner.Ok("studio arrange add parallel", layout.AddBlock("EQ", "C02004", "", out error) != null);
        TestRunner.Ok("studio arrange link B", layout.SetInput("C02002", "A", "C02001", out error));
        TestRunner.Ok("studio arrange link C", layout.SetInput("C02003", "A", "C02002", out error));
        TestRunner.Ok("studio arrange link parallel", layout.SetInput("C02004", "A", "C02001", out error));
        layout.ArrangeByConnections();
        TestRunner.Ok("studio arrange series order",
            layout.GetPosX("C02001") < layout.GetPosX("C02002") &&
            layout.GetPosX("C02002") < layout.GetPosX("C02003"));
        TestRunner.Eq("studio arrange parallel column", layout.GetPosX("C02002").ToString(), layout.GetPosX("C02004").ToString());
        TestRunner.Ok("studio arrange parallel stacked", layout.GetPosY("C02002") != layout.GetPosY("C02004"));

        List<RowUpdate> changes = fresh.Changes();
        TestRunner.Ok("studio changes values", changes.Count > 0 && changes[0].Values != null && changes[0].Values.Length == GnrcDocument.ColumnCount);
        TestRunner.Ok("studio changes old values", changes[0].OldValues != null && changes[0].OldValues.Length == GnrcDocument.ColumnCount);
        TestRunner.Eq("studio context path", @"C:\temp\p.context.md", ProjectContext.PathFor(@"C:\temp\p.xlsx"));
        fresh.GnrcPath = @"C:\temp\p.xlsx";
        string context = ProjectContext.Build(fresh, changes);
        TestRunner.Contains("studio context project", context, "- Проект: p");
        TestRunner.Contains("studio context file", context, @"- Файл: C:\temp\p.xlsx");
        TestRunner.Contains("studio context blocks", context, "## Блоки");
        TestRunner.Contains("studio context input", context, "вход A = TEST_A");
        TestRunner.Contains("studio context constant", context, "вход B = 1");
        TestRunner.Contains("studio context output", context, "выход Q = TEST_OUT");
        TestRunner.Contains("studio context changes", context, "→");
        string journal = ProjectContext.JournalEntry(changes);
        TestRunner.Contains("studio journal coord", journal, "C02001");
        TestRunner.Contains("studio journal field", journal, "D (входы)");
        string withJournal = ProjectContext.Build(fresh, changes, new List<string> { journal });
        TestRunner.Contains("studio context journal", withJournal, "## Журнал работ");

        string help = CommandHelp.BuildText();
        TestRunner.Contains("studio help title", help, "Команды интерфейса и состав выполняемых функций");
        string[] commands = new string[]
        {
            "Новый проект — Ctrl+N", "Открыть… — Ctrl+O", "Проекты… — Ctrl+Shift+O", "Переименовать проект… — F2",
            "Удалить проект… — кнопка «Удалить…» в списке проектов",
            "Сохранить — Ctrl+S", "Сохранить как… — Ctrl+Shift+S", "Экспорт C#… — Ctrl+E",
            "Выход", "Отменить — Ctrl+Z", "Повторить — Ctrl+Y",
            "Добавить блок… — Ctrl+B", "Удалить блок… — Ctrl+Delete", "Найти — Ctrl+F", "Вписать в окно", "Разложить блоки по связям", "Приблизить",
            "Новый лист… — Ctrl+Alt+N", "Переименовать лист…", "Удалить лист…", "Проверить связи… — Ctrl+Shift+V",
            "Отдалить", "Состояние входов… — Ctrl+I", "Как работать — F1, кнопка «?»", "Проверить обновления…",
            "Клик по блоку", "Клик по выходу", "Перетаскивание блока мышью", "Поле координаты", "Поле имени", "Поле входа"
        };
        bool helpComplete = true;
        foreach (string command in commands)
            if (help.IndexOf(command, StringComparison.Ordinal) < 0) helpComplete = false;
        TestRunner.Ok("studio help all commands", helpComplete);

        GnrcNode moveNode = new GnrcNode();
        moveNode.Coord = "C70001";
        moveNode.Type = "MOVE";
        moveNode.Name = "PN1";
        moveNode.Inputs.Add(new InputPort { Port = "IN", Signal = "N2_Press-PV" });
        moveNode.Outputs.Add(new OutputPort { Port = "OUT", Signal = "PN1-MPV" });
        string moveHelp = CommandHelp.BuildBlockText(moveNode);
        TestRunner.Contains("studio block help ports", moveHelp, "IN = N2_Press-PV");
        TestRunner.Contains("studio block help external in", moveHelp, "N2_Press.PV (выход устройства)");
        TestRunner.Contains("studio block help external out", moveHelp, "PN1.MPV (вход устройства)");
        TestRunner.Contains("studio block help move", moveHelp, "ЧТО ДЕЛАЕТ MOVE");
        TestRunner.Contains("studio block help move no en", moveHelp, "без EN/ENO");
        string moveHint = CommandHelp.BlockHint(moveNode);
        TestRunner.Contains("studio block hint move", moveHint, "MOVE пересылает сигнал без изменения");
        TestRunner.Contains("studio block hint ports", moveHint, "N2_Press.PV (выход устройства)");

        string updateJson = "{\"version\":65,\"date\":\"2026-12-29\",\"file\":\"GlobalModelConfigurator-FOR-USER-v65-2026-12-29.zip\",\"url\":\"https://example.invalid/v65.zip\",\"sha256\":\"ABCDEF\",\"notes\":\"test update\"}";
        UpdateInfo updateInfo = UpdateService.ParseLatest(updateJson);
        TestRunner.Eq("studio update version", updateInfo.Version.ToString(), "65");
        TestRunner.Eq("studio update file", updateInfo.File, "GlobalModelConfigurator-FOR-USER-v65-2026-12-29.zip");
        TestRunner.Eq("studio update sha", updateInfo.Sha256, "ABCDEF");
        TestRunner.Eq("studio update notes", updateInfo.Notes, "test update");
        TestRunner.Eq("studio update safe file", UpdateService.SafeFileName("../../evil.zip"), "evil.zip");
        bool badUpdateRejected = false;
        try { UpdateService.ParseLatest("{}"); } catch { badUpdateRejected = true; }
        TestRunner.Ok("studio update bad json rejected", badUpdateRejected);

        string updateRoot = Path.Combine(Path.GetTempPath(), "ck201-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(updateRoot);
        try
        {
            string updateSrc = Path.Combine(updateRoot, "src");
            Directory.CreateDirectory(Path.Combine(updateSrc, "progects"));
            File.WriteAllText(Path.Combine(updateSrc, "GlobalModelConfigurator.exe"), "exe");
            File.WriteAllText(Path.Combine(updateSrc, "version.txt"), "65");
            string updateZip = Path.Combine(updateRoot, "kit.zip");
            System.IO.Compression.ZipFile.CreateFromDirectory(updateSrc, updateZip);
            string updateCurrent = Path.Combine(updateRoot, "current");
            Directory.CreateDirectory(Path.Combine(updateCurrent, "progects"));
            Directory.CreateDirectory(Path.Combine(updateCurrent, "out"));
            File.WriteAllText(Path.Combine(updateCurrent, "progects", "user.xlsx"), "project");
            File.WriteAllText(Path.Combine(updateCurrent, "out", "result.txt"), "result");
            string updateTargets = Path.Combine(updateRoot, "targets");
            string updateTarget = UpdateService.ChooseTargetDir(updateTargets, "kit");
            UpdateService.Install(updateZip, updateTarget, updateCurrent);
            TestRunner.Ok("studio update install exe", File.Exists(Path.Combine(updateTarget, "GlobalModelConfigurator.exe")));
            TestRunner.Ok("studio update install version", File.ReadAllText(Path.Combine(updateTarget, "version.txt")) == "65");
            TestRunner.Ok("studio update install projects", File.Exists(Path.Combine(updateTarget, "progects", "user.xlsx")));
            TestRunner.Ok("studio update install out", File.Exists(Path.Combine(updateTarget, "out", "result.txt")));
            TestRunner.Ok("studio update target unique", UpdateService.ChooseTargetDir(updateTargets, "kit") != updateTarget);
        }
        finally
        {
            try { Directory.Delete(updateRoot, true); } catch { }
        }

        string probeOut = Path.Combine(Path.GetTempPath(), "ck201-probe-export-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            ExportResult probeResult = doc.Export(Path.Combine(TestRunner.Root, @"templates"), probeOut, true);
            TestRunner.Ok("studio probe export ok", probeResult.Ok);
            string probeText = File.ReadAllText(probeOut, System.Text.Encoding.GetEncoding(1251));
            TestRunner.Contains("studio probe export pre", probeText, "GM-PROBE-PRE-BEGIN");
            TestRunner.Contains("studio probe export post", probeText, "GM-PROBE-POST-BEGIN");
            TestRunner.Contains("studio probe export model", probeText, "Pump1_PV");
        }
        finally
        {
            try { File.Delete(probeOut); } catch { }
        }

        string deviceLayoutXlsx = Path.Combine(Path.GetTempPath(), "ck201-device-layout-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            string layoutPath = AsusimDeviceLayout.PathFor(deviceLayoutXlsx);
            TestRunner.Contains("studio device layout path", layoutPath, "asusim.layout.txt");
            AsusimDeviceLayout deviceLayout = AsusimDeviceLayout.Load(deviceLayoutXlsx);
            deviceLayout.Set("70", "N2_Press", 140, 20);
            deviceLayout.Set("70", "PN1", 900, 40);
            deviceLayout.Save();
            AsusimDeviceLayout reloaded = AsusimDeviceLayout.Load(deviceLayoutXlsx);
            double lx, ly;
            TestRunner.Ok("studio device layout roundtrip", reloaded.TryGet("70", "N2_Press", out lx, out ly) && lx == 140 && ly == 20);
            TestRunner.Ok("studio device layout second", reloaded.TryGet("70", "PN1", out lx, out ly) && lx == 900 && ly == 40);
            TestRunner.Ok("studio device layout missing", !reloaded.TryGet("70", "Pump1", out lx, out ly));
        }
        finally
        {
            try { File.Delete(deviceLayoutXlsx); } catch { }
            try { File.Delete(AsusimDeviceLayout.PathFor(deviceLayoutXlsx)); } catch { }
        }

        string widthXlsx = Path.Combine(Path.GetTempPath(), "ck201-widths-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            string widthsPath = TestsLayout.WidthsPathFor(widthXlsx);
            TestRunner.Contains("studio widths path", widthsPath, "tests.widths.txt");
            TestRunner.Eq("studio widths defaults", TestsLayout.Defaults().Length.ToString(), "8");
            TestsLayout.Save(widthXlsx, new double[] { 50, 150, 240, 300, 210, 80, 190, 32 });
            double[] loadedWidths = TestsLayout.Load(widthXlsx);
            TestRunner.Ok("studio widths roundtrip", loadedWidths[0] == 50 && loadedWidths[3] == 300 && loadedWidths[7] == 32);
            double[] badWidths = TestsLayout.Parse("1	2	3");
            TestRunner.Ok("studio widths bad defaults", badWidths[0] == TestsLayout.DefaultWidths[0]);
            double[] clampedWidths = TestsLayout.Parse(TestsLayout.Format(new double[] { 10, 5000, 230, 280, 200, 70, 180, 32 }));
            TestRunner.Ok("studio widths clamp", clampedWidths[0] == TestsLayout.MinWidth && clampedWidths[1] == TestsLayout.MaxWidth);
        }
        finally
        {
            try { File.Delete(widthXlsx); } catch { }
            try { File.Delete(TestsLayout.WidthsPathFor(widthXlsx)); } catch { }
        }

        string freshOut = Path.Combine(Path.GetTempPath(), "ck201-studio-new.txt");
        if (File.Exists(freshOut)) File.Delete(freshOut);
        ExportResult freshExport = fresh.Export(Path.Combine(TestRunner.Root, @"templates"), freshOut);
        TestRunner.Ok("studio new export ok: " + freshExport.ErrorText, freshExport.Ok);
        TestRunner.Ok("studio new export file", File.Exists(freshOut));
        if (File.Exists(freshOut))
        {
            string freshText = File.ReadAllText(freshOut, System.Text.Encoding.GetEncoding(1251));
            TestRunner.Contains("studio new export output", freshText, "TEST_OUT");
            try { File.Delete(freshOut); } catch { }
        }

        TestRunner.Ok("studio delete", fresh.DeleteBlock("C02002", out error));
        TestRunner.Eq("studio delete count", "1", fresh.Nodes.Count.ToString());

        // Листы FB-диаграммы: это группы блоков по координате, а не листы Excel.
        TestRunner.Ok("studio sheet auto", fresh.Sheets.Find("02") != null);
        TestRunner.Eq("studio sheet default name", "Лист 02", fresh.Sheets.NameOf("02"));
        TestRunner.Eq("studio sheet next", "03", fresh.NextSheetNumber());
        TestRunner.Ok("studio sheet add", fresh.AddSheet("03", "Испытания", out error) != null);
        TestRunner.Ok("studio sheet duplicate rejected", fresh.AddSheet("03", "Ещё", out error) == null);
        TestRunner.Ok("studio sheet bad number rejected", fresh.AddSheet("3", "Плохо", out error) == null);
        TestRunner.Ok("studio sheet rename", fresh.RenameSheet("03", "Новое имя", out error));
        TestRunner.Eq("studio sheet renamed", "Новое имя", fresh.Sheets.NameOf("03"));
        TestRunner.Ok("studio sheet delete busy rejected", !fresh.DeleteSheet("02", out error));
        TestRunner.Ok("studio sheet delete", fresh.DeleteSheet("03", out error));
        TestRunner.Ok("studio sheet deleted", fresh.Sheets.Find("03") == null);

        // Перемещение блока мышью: меняется координата, лист и порядок.
        string moved = fresh.MoveBlockToIndex("C02001", "01", 0, out error);
        TestRunner.Eq("studio move coord", "C01001", moved);
        TestRunner.Ok("studio move removed old", fresh.FindCoord("C02001") == null);
        TestRunner.Ok("studio move added new", fresh.FindCoord("C01001") != null && fresh.FindCoord("C01001").Sheet == "01");
        TestRunner.Eq("studio move keeps output", "TEST_OUT", fresh.FindCoord("C01001").Outputs[0].Signal);
        TestRunner.Ok("studio set coord", fresh.SetCoord("C01001", "C01002", out error));
        TestRunner.Ok("studio coord renamed", fresh.FindCoord("C01002") != null && fresh.FindCoord("C01001") == null);
        TestRunner.Ok("studio coord duplicate rejected", !fresh.SetCoord("C01002", "C01002." , out error));

        // Проверка связей: вход без связи, выход на выход, нормальный проект.
        ValidationReport clean = fresh.Validate();
        TestRunner.Eq("studio validate clean", "0", clean.Errors.ToString());
        GnrcNode broken = fresh.AddBlock("EQ", "C05001", "BROKEN", out error);
        TestRunner.Ok("studio validate add broken", broken != null);
        ValidationReport invalid = fresh.Validate();
        TestRunner.Ok("studio validate unconnected", invalid.Errors >= 2);
        TestRunner.Contains("studio validate unconnected text", invalid.BuildText(), "не имеет связи");
        TestRunner.Ok("studio validate remove broken", fresh.DeleteBlock("C05001", out error));

        GnrcNode first = fresh.AddBlock("EQ", "C06001", "ONE", out error);
        GnrcNode second = fresh.AddBlock("EQ", "C06002", "TWO", out error);
        TestRunner.Ok("studio validate two blocks", first != null && second != null);
        string firstOut = first.Outputs[0].Port;
        string secondOut = second.Outputs[0].Port;
        TestRunner.Ok("studio validate set first output", fresh.SetOutput("C06001", firstOut, "DUP", out error));
        TestRunner.Ok("studio validate set second output", fresh.SetOutput("C06002", secondOut, "DUP", out error));
        ValidationReport duplicate = fresh.Validate();
        TestRunner.Contains("studio validate output to output", duplicate.BuildText(), "выход не должен идти на выход");
        TestRunner.Ok("studio validate remove first", fresh.DeleteBlock("C06001", out error));
        TestRunner.Ok("studio validate remove second", fresh.DeleteBlock("C06002", out error));

        GnrcNode dup = fresh.AddBlock("CH_2", "C07001", "DUP_PORTS", out error);
        TestRunner.Ok("studio validate add duplicate ports", dup != null);
        if (dup != null)
        {
            string[] dupRow = fresh.Rows[dup.ExcelRow - 1];
            dupRow[3] = "STAT_1=A,STAT_1=B";
            dupRow[4] = "LEVEL=L,LP-MPV=L";
            dupRow[8] = "STAT_1=1,STAT_1=2";
            ValidationReport portsReport = fresh.Validate();
            string portsText = portsReport.BuildText();
            TestRunner.Contains("studio validate duplicate input", portsText, "вход STAT_1 задан несколько раз");
            TestRunner.Ok("studio validate output fanout allowed", portsText.IndexOf("выход ", StringComparison.Ordinal) < 0);
            dupRow[4] = "MIN_HOUR=OUT1,MIN_HOUR=OUT2";
            portsReport = fresh.Validate();
            portsText = portsReport.BuildText();
            TestRunner.Contains("studio validate duplicate output", portsText, "выход MIN_HOUR задан несколько раз");
            TestRunner.Contains("studio validate duplicate value", portsText, "значение входа STAT_1 задано несколько раз");
            TestRunner.Ok("studio validate remove duplicate ports", fresh.DeleteBlock("C07001", out error));
        }

        // Оборванная ссылка: сигнал выглядит как выход блока, но источника нет.
        GnrcNode brokenLink = fresh.AddBlock("EQ", "C08001", "BROKEN_LINK", out error);
        TestRunner.Ok("studio validate add broken link", brokenLink != null);
        if (brokenLink != null)
        {
            TestRunner.Ok("studio validate broken link output",
                fresh.SetOutput("C08001", brokenLink.Outputs[0].Port, "BROKEN_SRC", out error));
            TestRunner.Ok("studio validate broken link input",
                fresh.SetInput("C08001", "A", "C09999", out error));
            TestRunner.Ok("studio validate broken link second input",
                fresh.SetInput("C08001", "B", "1", out error));
            ValidationReport linkReport = fresh.Validate();
            TestRunner.Contains("studio validate broken link text",
                linkReport.BuildText(), "нет источника сигнала C09999");
            TestRunner.Ok("studio validate remove broken link", fresh.DeleteBlock("C08001", out error));
        }

        // Цикл связей — предупреждение; он не мешает экспорту.
        GnrcNode cycleA = fresh.AddBlock("EQ", "C08002", "CYCLE_A", out error);
        GnrcNode cycleB = fresh.AddBlock("EQ", "C08003", "CYCLE_B", out error);
        TestRunner.Ok("studio validate add cycle", cycleA != null && cycleB != null);
        if (cycleA != null && cycleB != null)
        {
            TestRunner.Ok("studio validate cycle out A",
                fresh.SetOutput("C08002", cycleA.Outputs[0].Port, "CYCLE_A", out error));
            TestRunner.Ok("studio validate cycle out B",
                fresh.SetOutput("C08003", cycleB.Outputs[0].Port, "CYCLE_B", out error));
            TestRunner.Ok("studio validate cycle in A",
                fresh.SetInput("C08002", "A", "CYCLE_B", out error));
            TestRunner.Ok("studio validate cycle in B",
                fresh.SetInput("C08003", "A", "CYCLE_A", out error));
            TestRunner.Ok("studio validate cycle const A",
                fresh.SetInput("C08002", "B", "1", out error));
            TestRunner.Ok("studio validate cycle const B",
                fresh.SetInput("C08003", "B", "1", out error));
            ValidationReport cycleReport = fresh.Validate();
            TestRunner.Contains("studio validate cycle text", cycleReport.BuildText(), "цикл связей");
            TestRunner.Ok("studio validate remove cycle A", fresh.DeleteBlock("C08002", out error));
            TestRunner.Ok("studio validate remove cycle B", fresh.DeleteBlock("C08003", out error));
        }

        // @ без сигнала и двойная инверсия.
        GnrcNode badInvert = fresh.AddBlock("EQ", "C08004", "BAD_INVERT", out error);
        TestRunner.Ok("studio validate add bad invert", badInvert != null);
        if (badInvert != null)
        {
            badInvert.Inputs[0].Signal = "";
            badInvert.Inputs[0].Inverted = true;
            ValidationReport invertReport = fresh.Validate();
            TestRunner.Contains("studio validate invert without signal",
                invertReport.BuildText(), "инверсия @ без сигнала");
            badInvert.Inputs[0].Signal = "@X";
            ValidationReport doubleInvertReport = fresh.Validate();
            TestRunner.Contains("studio validate double invert",
                doubleInvertReport.BuildText(), "двойная инверсия @");
            TestRunner.Ok("studio validate remove bad invert", fresh.DeleteBlock("C08004", out error));
        }

        // Общий контекст conf_GM собирает контексты всех проектов.
        string globalRoot = Path.Combine(Path.GetTempPath(), "ck201-global-" + Guid.NewGuid().ToString("N"));
        string globalProjects = Path.Combine(globalRoot, "conf_GM", "progects");
        Directory.CreateDirectory(globalProjects);
        Directory.CreateDirectory(Path.Combine(globalRoot, "conf_GM", "generator", "configurator"));
        try
        {
            File.WriteAllText(Path.Combine(globalProjects, "alpha.context.md"),
                "# ЦК201 — контекст проекта\n\n- Блоков: 3 (включено 2, выключено 1)\n- Связей: 4\n- Входов: 5, без связи: 1\n- Сохранено: 2026-12-06 10:00:00\n\n## Журнал работ (от старых к новым)\n\n- 2026-12-06 10:00:00 · изменений нет\n",
                new System.Text.UTF8Encoding(true));
            File.WriteAllText(Path.Combine(globalProjects, "beta.context.md"),
                "# ЦК201 — контекст проекта\n\n- Блоков: 7 (включено 7, выключено 0)\n- Связей: 8\n- Входов: 9, без связи: 2\n- Сохранено: 2026-12-06 11:00:00\n\n## Журнал работ (от старых к новым)\n\n- 2026-12-06 11:00:00 · изменений нет\n",
                new System.Text.UTF8Encoding(true));

            string globalPath = GlobalContext.Write(globalProjects);
            TestRunner.Ok("studio global context file", File.Exists(globalPath) && globalPath.EndsWith("conf_GM.context.md", StringComparison.Ordinal));
            string globalText = File.ReadAllText(globalPath);
            TestRunner.Contains("studio global context table", globalText, "| alpha | 3 | 4 | 1 | 2026-12-06 10:00:00 |");
            TestRunner.Contains("studio global context beta", globalText, "| beta | 7 | 8 | 2 | 2026-12-06 11:00:00 |");
            TestRunner.Contains("studio global context full", globalText, "## Полные контексты проектов");
            TestRunner.Contains("studio global context layout", globalText, "## Состав conf_GM");
            TestRunner.Contains("studio global context source", globalText, "`generator\\configurator` — исходники приложения");
            TestRunner.Contains("studio global context alpha text", globalText, "- Блоков: 3");
            TestRunner.Contains("studio global context beta text", globalText, "- Блоков: 7");
            TestRunner.Ok("studio global context only conf_GM",
                GlobalContext.PathFor(Path.Combine(Path.GetTempPath(), "progects")).Length == 0);
        }
        finally
        {
            try { Directory.Delete(globalRoot, true); } catch { }
        }

        // Удаление проекта: файлы переносятся в _Удалённые.
        string deleteRoot = Path.Combine(Path.GetTempPath(), "ck201-delete-" + Guid.NewGuid().ToString("N"));
        string deleteProjects = Path.Combine(deleteRoot, "conf_GM", "progects");
        Directory.CreateDirectory(deleteProjects);
        try
        {
            string project = Path.Combine(deleteProjects, "del.xlsx");
            File.WriteAllText(project, "x");
            File.WriteAllText(Path.Combine(deleteProjects, "del.context.md"), "context");
            File.WriteAllText(Path.Combine(deleteProjects, "del.sheets.txt"), "sheets");
            File.WriteAllText(Path.Combine(deleteProjects, "del.tests.tsv"), "tests");
            File.WriteAllText(Path.Combine(deleteProjects, "del.tests.widths.txt"), "widths");
            File.WriteAllText(Path.Combine(deleteProjects, "del.asusim.layout.txt"), "layout");
            string deleteError;
            string deleted = ProjectFiles.Delete(deleteProjects, project, "", out deleteError);
            TestRunner.Ok("studio project delete", deleteError.Length == 0 && deleted.Length > 0);
            TestRunner.Ok("studio project delete moved", !File.Exists(project) && File.Exists(Path.Combine(deleted, "del.xlsx")));
            TestRunner.Ok("studio project delete sidecars",
                File.Exists(Path.Combine(deleted, "del.context.md")) && File.Exists(Path.Combine(deleted, "del.sheets.txt")) &&
                File.Exists(Path.Combine(deleted, "del.tests.tsv")) && File.Exists(Path.Combine(deleted, "del.tests.widths.txt")) &&
                File.Exists(Path.Combine(deleted, "del.asusim.layout.txt")));

            string open = Path.Combine(deleteProjects, "open.xlsx");
            File.WriteAllText(open, "x");
            ProjectFiles.Delete(deleteProjects, open, open, out deleteError);
            TestRunner.Contains("studio project delete open", deleteError, "открытый проект");

            string locked = Path.Combine(deleteProjects, "locked.xlsx");
            File.WriteAllText(locked, "x");
            File.WriteAllText(Path.Combine(deleteProjects, "~$locked.xlsx"), "lock");
            ProjectFiles.Delete(deleteProjects, locked, "", out deleteError);
            TestRunner.Contains("studio project delete locked", deleteError, "Excel");
        }
        finally
        {
            try { Directory.Delete(deleteRoot, true); } catch { }
        }
    }
}
