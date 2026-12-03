Imports System

Module UnitParams

    Sub Run()
        ' GetParam1
        Dim gp As String = TestRunner.Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=A,PT=5", "Q=OUT")
        End Sub)
        TestRunner.Contains("getparam.in", gp, "__private[""C05001_IN""]=__private[""A""]; //TON")
        TestRunner.Contains("getparam.pt", gp, "__private[""C05001_PT""]=5; //TON")

        Dim gpinv As String = TestRunner.Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=@A", "Q=OUT")
        End Sub)
        TestRunner.Contains("getparam.inv", gpinv, "__private[""C05001_IN""]=(__private[""A""]>0 ? 0:1); //TON")

        Dim gpin As String = TestRunner.Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=H97-MV", "Q=OUT")
        End Sub)
        TestRunner.Contains("getparam.in.name", gpin, "__private[""C05001_IN""]=__in[""H97_MV""]; //TON")

        Dim gpnone As String = TestRunner.Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "NOEQ", "Q=OUT")
        End Sub)
        TestRunner.Eq("getparam.none", "", gpnone)

        ' PutParam1
        Dim pp As String = TestRunner.Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "OUT=Q,ET_OUT=ET")
        End Sub)
        TestRunner.Contains("putparam.q", pp, "__private[""OUT""]=__private[""C05001_Q""]; //TON")
        TestRunner.Contains("putparam.et", pp, "__private[""ET_OUT""]=__private[""C05001_ET""]; //TON")

        Dim ppdash As String = TestRunner.Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "H97-MV=Q")
        End Sub)
        TestRunner.Contains("putparam.dash", ppdash, "__out[""H97_MV""]=__private[""C05001_Q""]; //TON")

        Dim ppnum As String = TestRunner.Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "X=5")
        End Sub)
        TestRunner.Contains("putparam.num", ppnum, "__private[""X""]=5; //TON")
    End Sub

End Module
