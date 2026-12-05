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

        TestRunner.Ok("studio set value", doc.SetValue("C02001", "A", "0", out error));
        TestRunner.Eq("studio value readback", "0", doc.GetInputValueOverride("C02001", "A"));
        TestRunner.Eq("studio value keeps link", "TEST_SIGNAL", doc.GetInputValue("C02001", "A"));
        TestRunner.Eq("studio value row I", "A=0", doc.Rows[2][8]);

        string valueOut = Path.Combine(Path.GetTempPath(), "ck201-studio-value.txt");
        if (File.Exists(valueOut)) File.Delete(valueOut);
        ExportResult valueExport = doc.Export(Path.Combine(TestRunner.Root, @"templates"), valueOut);
        TestRunner.Ok("studio value export ok: " + valueExport.ErrorText, valueExport.Ok);
        if (File.Exists(valueOut))
        {
            string valueText = File.ReadAllText(valueOut, System.Text.Encoding.GetEncoding(1251));
            TestRunner.Contains("studio value export content", valueText, "(0==1 ? 1:0)");
            try { File.Delete(valueOut); } catch { }
        }

        TestRunner.Ok("studio clear value", doc.SetValue("C02001", "A", "", out error));
        TestRunner.Eq("studio value cleared", "", doc.GetInputValueOverride("C02001", "A"));

        TestRunner.Ok("studio set param value", doc.SetParamValue("C27001", "DELTA", "77", out error));
        TestRunner.Eq("studio param value readback", "77", doc.GetParamValueOverride("C27001", "DELTA"));
        TestRunner.Eq("studio param link kept", "100", doc.GetParamValue("C27001", "DELTA"));
        TestRunner.Ok("studio clear param value", doc.SetParamValue("C27001", "DELTA", "", out error));
        TestRunner.Eq("studio param value cleared", "", doc.GetParamValueOverride("C27001", "DELTA"));

        TestRunner.Ok("studio restore input", doc.SetInput("C02001", "A", "M201_R", out error));
        TestRunner.Ok("studio clean after restore", !doc.HasChanges);

        TestRunner.Ok("studio reject comma", !doc.SetInput("C02001", "A", "A,B", out error));
        TestRunner.Ok("studio reject unknown port", !doc.SetInput("C02001", "ZZ", "X", out error));

        string outPath = Path.Combine(Path.GetTempPath(), "ck201-studio-export.txt");
        if (File.Exists(outPath)) File.Delete(outPath);
        ExportResult export = doc.Export(Path.Combine(TestRunner.Root, @"templates"), outPath);
        TestRunner.Ok("studio export ok", export.Ok);
        TestRunner.Ok("studio export file", File.Exists(outPath) && new FileInfo(outPath).Length > 1000);
        string text = File.ReadAllText(outPath, System.Text.Encoding.GetEncoding(1251));
        TestRunner.Contains("studio export content", text, "COMP_OBEST");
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
        TestRunner.Ok("studio add unknown type rejected", fresh.AddBlock("NOPE", "C09999", "", out error) == null);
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
        bool setB = fresh.SetInput("C02001", "B", "1", out error);
        TestRunner.Ok("studio new input B: " + error, setB);

        List<RowUpdate> changes = fresh.Changes();
        TestRunner.Ok("studio changes values", changes.Count > 0 && changes[0].Values != null && changes[0].Values.Length == 9);
        TestRunner.Ok("studio changes old values", changes[0].OldValues != null && changes[0].OldValues.Length == 9);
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
            "Сохранить — Ctrl+S", "Сохранить как… — Ctrl+Shift+S", "Экспорт в C#… — Ctrl+E",
            "Выход", "Отменить — Ctrl+Z", "Повторить — Ctrl+Y",
            "Добавить блок… — Ctrl+B", "Удалить блок… — Ctrl+Delete", "Найти — Ctrl+F", "Вся схема", "Приблизить",
            "Отдалить", "Состояние входов… — Ctrl+I", "Как работать — F1",
            "Клик по блоку", "Клик по выходу", "Поле имени", "Поле входа"
        };
        bool helpComplete = true;
        foreach (string command in commands)
            if (help.IndexOf(command, StringComparison.Ordinal) < 0) helpComplete = false;
        TestRunner.Ok("studio help all commands", helpComplete);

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
    }
}
