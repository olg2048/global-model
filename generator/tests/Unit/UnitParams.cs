public static class UnitParams
{
    public static void Run()
    {
        // GetParam1
        string gp = TestRunner.Capture(() => Program.GetParam1("TON", "C05001", "", "IN=A,PT=5", "Q=OUT"));
        TestRunner.Contains("getparam.in", gp, "__private[\"C05001_IN\"]=__private[\"A\"]; //TON");
        TestRunner.Contains("getparam.pt", gp, "__private[\"C05001_PT\"]=5; //TON");

        string gpinv = TestRunner.Capture(() => Program.GetParam1("TON", "C05001", "", "IN=@A", "Q=OUT"));
        TestRunner.Contains("getparam.inv", gpinv, "__private[\"C05001_IN\"]=(__private[\"A\"]>0 ? 0:1); //TON");

        string gpin = TestRunner.Capture(() => Program.GetParam1("TON", "C05001", "", "IN=H97-MV", "Q=OUT"));
        TestRunner.Contains("getparam.in.name", gpin, "__private[\"C05001_IN\"]=__in[\"H97_MV\"]; //TON");

        string gpnone = TestRunner.Capture(() => Program.GetParam1("TON", "C05001", "", "NOEQ", "Q=OUT"));
        TestRunner.Eq("getparam.none", "", gpnone);

        // PutParam1
        string pp = TestRunner.Capture(() => Program.PutParam1("TON", "C05001", "", "IN=A", "OUT=Q,ET_OUT=ET"));
        TestRunner.Contains("putparam.q", pp, "__private[\"OUT\"]=__private[\"C05001_Q\"]; //TON");
        TestRunner.Contains("putparam.et", pp, "__private[\"ET_OUT\"]=__private[\"C05001_ET\"]; //TON");

        string ppdash = TestRunner.Capture(() => Program.PutParam1("TON", "C05001", "", "IN=A", "H97-MV=Q"));
        TestRunner.Contains("putparam.dash", ppdash, "__out[\"H97_MV\"]=__private[\"C05001_Q\"]; //TON");

        string ppnum = TestRunner.Capture(() => Program.PutParam1("TON", "C05001", "", "IN=A", "X=5"));
        TestRunner.Contains("putparam.num", ppnum, "__private[\"X\"]=5; //TON");
    }
}
