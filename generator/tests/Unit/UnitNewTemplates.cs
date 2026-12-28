using System;
using System.Collections.Generic;
using System.IO;

// Новые базовые шаблоны: генерация и ключевые выражения.
public static class UnitNewTemplates
{
    private static string Gen(string type, string d, string e)
    {
        List<string[]> rows = new List<string[]>();
        rows.Add(new string[] { "A", "B", "C", "D", "E", "F", "G", "H" });
        rows.Add(new string[] { type, "C1", "Test", d, e, "", "", "+" });
        return TestRunner.RunCmain(rows);
    }

    public static void Run()
    {
        string oldTemplates = Program.TemplatesDir;
        Program.TemplatesDir = Path.Combine(TestRunner.Root, "templates");
        try
        {
            string s = Gen("CTD", "CD=A,LOAD=B,PV=5", "Q=OUT,CV=CNT");
            TestRunner.Contains("tpl.ctd.load", s, "__private[\"C1_CV\"]=__private[\"C1_PV\"];");
            TestRunner.Contains("tpl.ctd.edge", s, "__private[\"C1_CDOLD\"]==0");
            TestRunner.Contains("tpl.ctd.q", s, "__private[\"C1_CV\"]<=0 ? 1:0");

            s = Gen("CTUD", "CU=A,CD=B,RESET=R,LOAD=L,PV=10", "CV=CNT,QU=FULL,QD=EMPTY");
            TestRunner.Contains("tpl.ctud.reset", s, "__private[\"C1_CV\"]=0;");
            TestRunner.Contains("tpl.ctud.qu", s, "__private[\"C1_CV\"]>=__private[\"C1_PV\"] ? 1:0");
            TestRunner.Contains("tpl.ctud.qd", s, "__private[\"C1_CV\"]<=0 ? 1:0");

            s = Gen("SEMA", "CLAIM=A,RELEASE=B", "BUSY=LOCK");
            TestRunner.Contains("tpl.sema.claim", s, "if (__private[\"C1_CLAIM\"]>0) {__private[\"C1_BUSY\"]=1;}");
            TestRunner.Contains("tpl.sema.release", s, "else if (__private[\"C1_RELEASE\"]>0) {__private[\"C1_BUSY\"]=0;}");

            s = Gen("ABS", "IN=A", "OUT=Y");
            TestRunner.Contains("tpl.abs", s, "__private[\"C1_IN\"]<0 ? -__private[\"C1_IN\"]:__private[\"C1_IN\"]");

            s = Gen("SQRT", "IN=A", "OUT=Y");
            TestRunner.Contains("tpl.sqrt", s, "Math.Sqrt(__private[\"C1_IN\"])");

            s = Gen("EXP", "IN=A", "OUT=Y");
            TestRunner.Contains("tpl.exp", s, "Math.Exp(__private[\"C1_IN\"])");

            s = Gen("LN", "IN=A", "OUT=Y");
            TestRunner.Contains("tpl.ln", s, "Math.Log(__private[\"C1_IN\"])");

            s = Gen("LOG", "IN=A", "OUT=Y");
            TestRunner.Contains("tpl.log", s, "Math.Log10(__private[\"C1_IN\"])");

            s = Gen("MOD", "IN1=A,IN2=B", "OUT=Y");
            TestRunner.Contains("tpl.mod", s, "__private[\"C1_IN1\"]%__private[\"C1_IN2\"]");

            s = Gen("EXPT", "IN1=A,IN2=B", "OUT=Y");
            TestRunner.Contains("tpl.expt", s, "Math.Pow(__private[\"C1_IN1\"],__private[\"C1_IN2\"])");

            s = Gen("GT", "A=A,B=B", "Q=Y");
            TestRunner.Contains("tpl.gt", s, "__private[\"C1_A\"]>__private[\"C1_B\"] ? 1:0");

            s = Gen("HYSTERESIS", "X=A,H=50,EPS=2", "Q=Y");
            TestRunner.Contains("tpl.hyst.hi", s, "__private[\"C1_X\"]>__private[\"C1_H\"]+__private[\"C1_EPS\"]");
            TestRunner.Contains("tpl.hyst.lo", s, "__private[\"C1_X\"]<__private[\"C1_H\"]-__private[\"C1_EPS\"]");
            TestRunner.Contains("tpl.hyst.state", s, "__private[\"C1_QOLD\"]=__private[\"C1_Q\"];");

            s = Gen("TIME_TO_SECS_REAL", "IN=A", "C2=OUT");
            TestRunner.Contains("tpl.t2s.copy", s, "__private[\"C1_OUT\"]=__private[\"C1_IN\"];");
            TestRunner.Contains("tpl.t2s.out", s, "__private[\"C2\"]=__private[\"C1_OUT\"];");

            s = Gen("MODELT", "MV=HEAT,PVA=TA,PVB=TB,PVV=TV,TDELTA=0.1,TMIN=0", "MPVA=TA_NEW,MPVB=TB_NEW,MPVV=TV_NEW");
            TestRunner.Contains("tpl.modelt.hi.b", s, "__private[\"C1_MPVB\"]=__private[\"C1_PVB\"]+__private[\"C1_TDELTA\"];");
            TestRunner.Contains("tpl.modelt.lo.b", s, "__private[\"C1_MPVB\"]=((__private[\"C1_PVB\"]<__private[\"C1_TMIN\"]) ?");
            TestRunner.Contains("tpl.modelt.lo.v", s, "__private[\"C1_MPVV\"]=((__private[\"C1_PVV\"]<__private[\"C1_TMIN\"]) ?");
        }
        finally
        {
            Program.TemplatesDir = oldTemplates;
        }
    }
}
