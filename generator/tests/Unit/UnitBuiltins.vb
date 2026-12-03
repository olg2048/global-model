Imports System

Module UnitBuiltins

    Sub Run()
        TestRunner.Eq("eq", "__private[""Q""]=(__private[""A""]==__private[""B""] ? 1:0);  // EQ",
                      TestRunner.Capture(Sub() Program.EQC("EQ", "C1", "", "A,B", "Q")))
        TestRunner.Eq("add", "__private[""Q""]=__private[""A""]+__private[""B""];  // ADD",
                      TestRunner.Capture(Sub() Program.ADDC("ADD", "C1", "", "A,B", "Q")))
        TestRunner.Eq("sub", "__private[""Q""]=__private[""A""]-__private[""B""];  // SUB",
                      TestRunner.Capture(Sub() Program.SUBC("SUB", "C1", "", "A,B", "Q")))
        TestRunner.Eq("mul", "__private[""Q""]=__private[""A""]*__private[""B""];  // MUL",
                      TestRunner.Capture(Sub() Program.MULC("MUL", "C1", "", "A,B", "Q")))
        TestRunner.Eq("div", "__private[""Q""]=__private[""A""]/__private[""B""];  // DIV",
                      TestRunner.Capture(Sub() Program.DIVC("DIV", "C1", "", "A,B", "Q")))
        TestRunner.Eq("lt", "__private[""Q""]=(__private[""A""]<__private[""B""] ? 1:0);  // LT",
                      TestRunner.Capture(Sub() Program.LTC("LT", "C1", "", "A,B", "Q")))
        TestRunner.Eq("le", "__private[""Q""]=(__private[""A""]<=__private[""B""] ? 1:0);  // LE",
                      TestRunner.Capture(Sub() Program.LEC("LE", "C1", "", "A,B", "Q")))
        TestRunner.Eq("ge", "__private[""Q""]=(__private[""A""]>=__private[""B""] ? 1:0);  // GE",
                      TestRunner.Capture(Sub() Program.GEC("GE", "C1", "", "A,B", "Q")))
        TestRunner.Eq("move", "__private[""Q""]=__private[""A""];  // MOVE",
                      TestRunner.Capture(Sub() Program.MOVEC("MOVE", "C1", "", "A", "Q")))
        TestRunner.Eq("and", "__private[""Q""]=(__private[""A""]>0 &&__private[""B""]>0  ? 1:0);  // AND",
                      TestRunner.Capture(Sub() Program.ANDC("AND", "C1", "", "A,B,", "Q")))
        TestRunner.Eq("or", "__private[""Q""]=(__private[""A""]>0 ||__private[""B""]>0  ? 1:0);  // OR",
                      TestRunner.Capture(Sub() Program.ORC("OR", "C1", "", "A,B,", "Q")))
        TestRunner.Eq("numbits", "__private[""Q""]=((__private[""A""]>0 ? 1:0)+(__private[""B""]>0 ? 1:0)+(__private[""C""]>0 ? 1:0));  // NUMBITS",
                      TestRunner.Capture(Sub() Program.NUMBITC("NUMBITS", "C1", "", "A,B,C,", "Q")))
    End Sub

End Module
