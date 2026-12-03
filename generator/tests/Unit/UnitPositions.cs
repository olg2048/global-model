public static class UnitPositions
{
    public static void Run()
    {
        // SelectInPosition
        TestRunner.Eq("in.int", "123", Program.SelectInPosition("123"));
        TestRunner.Eq("in.neg", "-5", Program.SelectInPosition("-5"));
        TestRunner.Eq("in.real", "1.5", Program.SelectInPosition("1.5"));
        TestRunner.Eq("in.private", "__private[\"SIGNAL\"]", Program.SelectInPosition("SIGNAL"));
        TestRunner.Eq("in.in", "__in[\"H97_MV\"]", Program.SelectInPosition("H97-MV"));
        TestRunner.Eq("in.inv.private", "(__private[\"SIGNAL\"]>0 ? 0:1)", Program.SelectInPosition("@SIGNAL"));
        TestRunner.Eq("in.inv.in", "(__in[\"H97_MV\"]>0 ? 0:1)", Program.SelectInPosition("@H97-MV"));
        TestRunner.Eq("in.underscore", "__private[\"A_B\"]", Program.SelectInPosition("A_B"));

        // SelectOutPosition
        TestRunner.Eq("out.private", "__private[\"OUT\"]", Program.SelectOutPosition("OUT"));
        TestRunner.Eq("out.out", "__out[\"H97_MV\"]", Program.SelectOutPosition("H97-MV"));
        TestRunner.Eq("out.underscore", "__private[\"OUT_1\"]", Program.SelectOutPosition("OUT_1"));
        TestRunner.Eq("out.literal", "5", Program.SelectOutPosition("5"));

        // InversPosition
        TestRunner.Eq("inv.plain", "X", Program.InversPosition("X"));
        TestRunner.Eq("inv.at", "(X>0 ? 0:1)", Program.InversPosition("@X"));
    }
}
