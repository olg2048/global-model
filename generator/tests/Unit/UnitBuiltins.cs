public static class UnitBuiltins
{
    public static void Run()
    {
        TestRunner.Eq("eq", "__private[\"Q\"]=(__private[\"A\"]==__private[\"B\"] ? 1:0);  // EQ",
            TestRunner.Capture(() => Program.EQC("EQ", "C1", "", "A,B", "Q")));
        TestRunner.Eq("add", "__private[\"Q\"]=__private[\"A\"]+__private[\"B\"];  // ADD",
            TestRunner.Capture(() => Program.ADDC("ADD", "C1", "", "A,B", "Q")));
        TestRunner.Eq("sub", "__private[\"Q\"]=__private[\"A\"]-__private[\"B\"];  // SUB",
            TestRunner.Capture(() => Program.SUBC("SUB", "C1", "", "A,B", "Q")));
        TestRunner.Eq("mul", "__private[\"Q\"]=__private[\"A\"]*__private[\"B\"];  // MUL",
            TestRunner.Capture(() => Program.MULC("MUL", "C1", "", "A,B", "Q")));
        TestRunner.Eq("div", "__private[\"Q\"]=__private[\"A\"]/__private[\"B\"];  // DIV",
            TestRunner.Capture(() => Program.DIVC("DIV", "C1", "", "A,B", "Q")));
        TestRunner.Eq("lt", "__private[\"Q\"]=(__private[\"A\"]<__private[\"B\"] ? 1:0);  // LT",
            TestRunner.Capture(() => Program.LTC("LT", "C1", "", "A,B", "Q")));
        TestRunner.Eq("le", "__private[\"Q\"]=(__private[\"A\"]<=__private[\"B\"] ? 1:0);  // LE",
            TestRunner.Capture(() => Program.LEC("LE", "C1", "", "A,B", "Q")));
        TestRunner.Eq("ge", "__private[\"Q\"]=(__private[\"A\"]>=__private[\"B\"] ? 1:0);  // GE",
            TestRunner.Capture(() => Program.GEC("GE", "C1", "", "A,B", "Q")));
        TestRunner.Eq("move", "__private[\"Q\"]=__private[\"A\"];  // MOVE",
            TestRunner.Capture(() => Program.MOVEC("MOVE", "C1", "", "A", "Q")));
        TestRunner.Eq("and", "__private[\"Q\"]=(__private[\"A\"]>0 &&__private[\"B\"]>0  ? 1:0);  // AND",
            TestRunner.Capture(() => Program.ANDC("AND", "C1", "", "A,B,", "Q")));
        TestRunner.Eq("or", "__private[\"Q\"]=(__private[\"A\"]>0 ||__private[\"B\"]>0  ? 1:0);  // OR",
            TestRunner.Capture(() => Program.ORC("OR", "C1", "", "A,B,", "Q")));
        TestRunner.Eq("numbits", "__private[\"Q\"]=((__private[\"A\"]>0 ? 1:0)+(__private[\"B\"]>0 ? 1:0)+(__private[\"C\"]>0 ? 1:0));  // NUMBITS",
            TestRunner.Capture(() => Program.NUMBITC("NUMBITS", "C1", "", "A,B,C,", "Q")));
    }
}
