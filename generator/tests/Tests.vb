Imports System
Imports System.IO
Imports System.Text
Imports System.Diagnostics
Imports System.Collections.Generic
Imports Microsoft.VisualBasic

Module TestRunner

    Dim Passed As Integer = 0
    Dim Failed As Integer = 0
    Dim Root As String

    Sub Main(args As String())
        Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\.."))
        Dim mode As String = If(args.Length > 0, args(0), "--all")
        If mode = "--unit" OrElse mode = "--all" Then RunUnit()
        If mode = "--integration" OrElse mode = "--all" Then RunIntegration()
        If mode = "--e2e" OrElse mode = "--all" Then RunE2E()
        Console.WriteLine("PASS=" & Passed & " FAIL=" & Failed)
        Environment.Exit(If(Failed = 0, 0, 1))
    End Sub

    Sub Ok(name As String, condition As Boolean)
        If condition Then
            Passed += 1
        Else
            Failed += 1
            Console.WriteLine("FAIL: " & name)
        End If
    End Sub

    Sub Eq(name As String, expected As String, actual As String)
        If expected = actual Then
            Passed += 1
        Else
            Failed += 1
            Console.WriteLine("FAIL: " & name & " expected=[" & expected & "] actual=[" & actual & "]")
        End If
    End Sub

    Sub Contains(name As String, text As String, part As String)
        Ok(name, text.Contains(part))
    End Sub

    Function Capture(action As Action) As String
        Dim sw As New StringWriter()
        sw.NewLine = vbCrLf
        Program.Writer = sw
        Program.Errors = 0
        action()
        Return sw.ToString().TrimEnd(ChrW(13), ChrW(10))
    End Function

    ' ---------- UNIT ----------

    Sub RunUnit()
        ' SelectInPosition
        Eq("in.int", "123", Program.SelectInPosition("123"))
        Eq("in.neg", "-5", Program.SelectInPosition("-5"))
        Eq("in.real", "1.5", Program.SelectInPosition("1.5"))
        Eq("in.private", "__private[""SIGNAL""]", Program.SelectInPosition("SIGNAL"))
        Eq("in.in", "__in[""H97_MV""]", Program.SelectInPosition("H97-MV"))
        Eq("in.inv.private", "(__private[""SIGNAL""]>0 ? 0:1)", Program.SelectInPosition("@SIGNAL"))
        Eq("in.inv.in", "(__in[""H97_MV""]>0 ? 0:1)", Program.SelectInPosition("@H97-MV"))
        Eq("in.underscore", "__private[""A_B""]", Program.SelectInPosition("A_B"))

        ' SelectOutPosition
        Eq("out.private", "__private[""OUT""]", Program.SelectOutPosition("OUT"))
        Eq("out.out", "__out[""H97_MV""]", Program.SelectOutPosition("H97-MV"))
        Eq("out.underscore", "__private[""OUT_1""]", Program.SelectOutPosition("OUT_1"))
        Eq("out.literal", "5", Program.SelectOutPosition("5"))

        ' InversPosition
        Eq("inv.plain", "X", Program.InversPosition("X"))
        Eq("inv.at", "(X>0 ? 0:1)", Program.InversPosition("@X"))

        ' GetParam1
        Dim gp As String = Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=A,PT=5", "Q=OUT")
        End Sub)
        Contains("getparam.in", gp, "__private[""C05001_IN""]=__private[""A""]; //TON")
        Contains("getparam.pt", gp, "__private[""C05001_PT""]=5; //TON")

        Dim gpinv As String = Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=@A", "Q=OUT")
        End Sub)
        Contains("getparam.inv", gpinv, "__private[""C05001_IN""]=(__private[""A""]>0 ? 0:1); //TON")

        Dim gpin As String = Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "IN=H97-MV", "Q=OUT")
        End Sub)
        Contains("getparam.in.name", gpin, "__private[""C05001_IN""]=__in[""H97_MV""]; //TON")

        Dim gpnone As String = Capture(Sub()
            Program.GetParam1("TON", "C05001", "", "NOEQ", "Q=OUT")
        End Sub)
        Eq("getparam.none", "", gpnone)

        ' PutParam1
        Dim pp As String = Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "OUT=Q,ET_OUT=ET")
        End Sub)
        Contains("putparam.q", pp, "__private[""OUT""]=__private[""C05001_Q""]; //TON")
        Contains("putparam.et", pp, "__private[""ET_OUT""]=__private[""C05001_ET""]; //TON")

        Dim ppdash As String = Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "H97-MV=Q")
        End Sub)
        Contains("putparam.dash", ppdash, "__out[""H97_MV""]=__private[""C05001_Q""]; //TON")

        Dim ppnum As String = Capture(Sub()
            Program.PutParam1("TON", "C05001", "", "IN=A", "X=5")
        End Sub)
        Contains("putparam.num", ppnum, "__private[""X""]=5; //TON")

        ' Built-in types
        Eq("eq", "__private[""Q""]=(__private[""A""]==__private[""B""] ? 1:0);  // EQ", Capture(Sub() Program.EQC("EQ", "C1", "", "A,B", "Q")))
        Eq("add", "__private[""Q""]=__private[""A""]+__private[""B""];  // ADD", Capture(Sub() Program.ADDC("ADD", "C1", "", "A,B", "Q")))
        Eq("sub", "__private[""Q""]=__private[""A""]-__private[""B""];  // SUB", Capture(Sub() Program.SUBC("SUB", "C1", "", "A,B", "Q")))
        Eq("mul", "__private[""Q""]=__private[""A""]*__private[""B""];  // MUL", Capture(Sub() Program.MULC("MUL", "C1", "", "A,B", "Q")))
        Eq("div", "__private[""Q""]=__private[""A""]/__private[""B""];  // DIV", Capture(Sub() Program.DIVC("DIV", "C1", "", "A,B", "Q")))
        Eq("lt", "__private[""Q""]=(__private[""A""]<__private[""B""] ? 1:0);  // LT", Capture(Sub() Program.LTC("LT", "C1", "", "A,B", "Q")))
        Eq("le", "__private[""Q""]=(__private[""A""]<=__private[""B""] ? 1:0);  // LE", Capture(Sub() Program.LEC("LE", "C1", "", "A,B", "Q")))
        Eq("ge", "__private[""Q""]=(__private[""A""]>=__private[""B""] ? 1:0);  // GE", Capture(Sub() Program.GEC("GE", "C1", "", "A,B", "Q")))
        Eq("move", "__private[""Q""]=__private[""A""];  // MOVE", Capture(Sub() Program.MOVEC("MOVE", "C1", "", "A", "Q")))
        Eq("and", "__private[""Q""]=(__private[""A""]>0 &&__private[""B""]>0  ? 1:0);  // AND", Capture(Sub() Program.ANDC("AND", "C1", "", "A,B,", "Q")))
        Eq("or", "__private[""Q""]=(__private[""A""]>0 ||__private[""B""]>0  ? 1:0);  // OR", Capture(Sub() Program.ORC("OR", "C1", "", "A,B,", "Q")))
        Eq("numbits", "__private[""Q""]=((__private[""A""]>0 ? 1:0)+(__private[""B""]>0 ? 1:0)+(__private[""C""]>0 ? 1:0));  // NUMBITS", Capture(Sub() Program.NUMBITC("NUMBITS", "C1", "", "A,B,C,", "Q")))
    End Sub

    ' ---------- INTEGRATION ----------

    Sub RunIntegration()
        Dim oldTemplates As String = Program.TemplatesDir
        Program.TemplatesDir = Path.Combine(Root, "generator", "templates")

        Dim rows As New List(Of String())
        rows.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rows.Add(New String() {"TON", "C1", "", "IN=A,PT=5", "OUT=Q", "", "", "+"})
        rows.Add(New String() {"TON", "C2", "", "IN=A,PT=5", "OUT=Q", "", "", ""})
        rows.Add(New String() {"//", "COMMENT", "", "", "", "", "", "+"})
        rows.Add(New String() {"", "", "", "", "", "", "", ""})
        rows.Add(New String() {"TON", "C3", "", "IN=A,PT=5", "OUT=Q", "", "", "+"})

        Dim s As String = RunCmain(rows)
        Contains("int.ton.in", s, "__private[""C1_IN""]")
        Contains("int.ton.out", s, "__private[""OUT""]=__private[""C1_Q""]")
        Ok("int.skip.no.plus", Not s.Contains("C2_IN"))
        Contains("int.comment", s, "// COMMENT")
        Ok("int.stop.empty.a", Not s.Contains("C3_IN"))
        Ok("int.no.errors", Program.Errors = 0)

        ' Пустой E -> выходом считается XYS
        Dim rowsE As New List(Of String())
        rowsE.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsE.Add(New String() {"TON", "C9", "", "IN=A,PT=5", "", "", "", "+"})
        Dim sE As String = RunCmain(rowsE)
        Contains("int.empty.e", sE, "__private[""C9_IN""]")

        ' MOVEN: PutParam1 после OUT10
        Dim rowsM As New List(Of String())
        rowsM.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsM.Add(New String() {"MOVEN", "C3", "", "IN=RUN,IN1=A,IN2=B,IN3=C,IN4=D,IN5=E,IN6=F,IN7=G,IN8=H,IN9=I,IN10=J,", "O1=OUT1,O2=OUT2,O3=OUT3,O4=OUT4,O5=OUT5,O6=OUT6,O7=OUT7,O8=OUT8,O9=OUT9,O10=OUT10,", "", "", "+"})
        Dim sM As String = RunCmain(rowsM)
        Contains("int.moven.out10", sM, "__private[""O10""]=__private[""C3_OUT10""]; //MOVEN")

        ' Неизвестный тип: ничего не пишет и не считает ошибкой
        Dim rowsU As New List(Of String())
        rowsU.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsU.Add(New String() {"UNKNOWN", "C4", "", "IN=A", "Q=OUT", "", "", "+"})
        Dim sU As String = RunCmain(rowsU)
        Ok("int.unknown.ignored", Not sU.Contains("C4"))
        Ok("int.unknown.no.error", Program.Errors = 0)

        ' Нет шаблона: ошибка
        Dim temp As String = Path.Combine(Path.GetTempPath(), "ck201-missing-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(temp)
        Program.TemplatesDir = temp
        Dim rowsMiss As New List(Of String())
        rowsMiss.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsMiss.Add(New String() {"TON", "C5", "", "IN=A,PT=5", "OUT=Q", "", "", "+"})
        Dim oldErr As TextWriter = Console.Error
        Dim errSw As New StringWriter()
        Console.SetError(errSw)
        Try
            RunCmain(rowsMiss)
        Finally
            Console.SetError(oldErr)
        End Try
        Ok("int.missing.template.error", Program.Errors = 1)
        Ok("int.missing.template.message", errSw.ToString().Contains("ОШИБКА"))
        Directory.Delete(temp, True)

        Program.TemplatesDir = oldTemplates
    End Sub

    Function RunCmain(rows As List(Of String())) As String
        Dim sw As New StringWriter()
        sw.NewLine = vbCrLf
        Program.Writer = sw
        Program.Errors = 0
        Program.Cmain(rows)
        Return sw.ToString().TrimEnd(ChrW(13), ChrW(10))
    End Function

    ' ---------- E2E ----------

    Sub RunE2E()
        Dim exe As String = Path.Combine(Root, "generator", "runner", "ck201-gen.exe")
        If Not File.Exists(exe) Then
            Ok("e2e.exe.exists", False)
            Return
        End If
        Dim gnrc As String = Path.Combine(Root, "generator", "data", "GNRC.xlsx")
        Dim tpl As String = Path.Combine(Root, "generator", "templates")
        Dim golden As String = Path.Combine(Root, "generator", "tests", "golden.txt")
        Dim temp As String = Path.Combine(Path.GetTempPath(), "ck201-e2e-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(temp)
        Try
            Dim out1 As String = Path.Combine(temp, "out1.txt")
            Dim stdout As String = "", stderr As String = ""
            Dim code As Integer
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out1 & """", Root, stdout, stderr, code)
            Eq("e2e.exit", "0", code.ToString())
            Eq("e2e.stdout.silent", "", stdout)
            Eq("e2e.stderr.silent", "", stderr)
            Ok("e2e.file.exists", File.Exists(out1))
            Ok("e2e.golden", FilesEqual(out1, golden))

            Dim out2 As String = Path.Combine(temp, "out2.txt")
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out2 & """", Root, stdout, stderr, code)
            Eq("e2e.determinism", "True", FilesEqual(out1, out2).ToString())

            Dim bytes As Byte() = File.ReadAllBytes(out1)
            Ok("e2e.no.bom", Not (bytes.Length >= 3 AndAlso bytes(0) = &HEF AndAlso bytes(1) = &HBB AndAlso bytes(2) = &HBF))
            Ok("e2e.crlf", ContainsBytes(bytes, New Byte() {13, 10}))
            Ok("e2e.cp1251", ContainsBytes(bytes, Encoding.GetEncoding(1251).GetBytes("Лист")))

            ' Нет GNRC
            RunExe(exe, "--gnrc """ & Path.Combine(temp, "none.xlsx") & """ --templates """ & tpl & """ --out """ & Path.Combine(temp, "x.txt") & """", Root, stdout, stderr, code)
            Eq("e2e.missing.gnrc.exit", "2", code.ToString())
            Ok("e2e.missing.gnrc.stderr", stderr.Contains("Не найден GNRC"))

            ' Нет папки шаблонов
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & Path.Combine(temp, "none") & """ --out """ & Path.Combine(temp, "y.txt") & """", Root, stdout, stderr, code)
            Eq("e2e.missing.templates.exit", "2", code.ToString())
            Ok("e2e.missing.templates.stderr", stderr.Contains("Не найдена папка шаблонов"))

            ' Создание папки вывода
            Dim out3 As String = Path.Combine(temp, "new", "out3.txt")
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out3 & """", Root, stdout, stderr, code)
            Eq("e2e.create.out.dir", "0", code.ToString())
            Ok("e2e.create.out.file", File.Exists(out3))
        Finally
            Try
                Directory.Delete(temp, True)
            Catch
            End Try
        End Try
    End Sub

    Sub RunExe(exe As String, args As String, workDir As String, ByRef stdout As String, ByRef stderr As String, ByRef code As Integer)
        Dim psi As New ProcessStartInfo()
        psi.FileName = exe
        psi.Arguments = args
        psi.WorkingDirectory = workDir
        psi.UseShellExecute = False
        psi.RedirectStandardOutput = True
        psi.RedirectStandardError = True
        psi.CreateNoWindow = True
        Dim p As Process = Process.Start(psi)
        stdout = p.StandardOutput.ReadToEnd()
        stderr = p.StandardError.ReadToEnd()
        p.WaitForExit()
        code = p.ExitCode
    End Sub

    Function FilesEqual(a As String, b As String) As Boolean
        Dim ba As Byte() = File.ReadAllBytes(a)
        Dim bb As Byte() = File.ReadAllBytes(b)
        If ba.Length <> bb.Length Then Return False
        For i As Integer = 0 To ba.Length - 1
            If ba(i) <> bb(i) Then Return False
        Next
        Return True
    End Function

    Function ContainsBytes(haystack As Byte(), needle As Byte()) As Boolean
        If needle.Length = 0 OrElse haystack.Length < needle.Length Then Return False
        For i As Integer = 0 To haystack.Length - needle.Length
            Dim ok As Boolean = True
            For j As Integer = 0 To needle.Length - 1
                If haystack(i + j) <> needle(j) Then
                    ok = False
                    Exit For
                End If
            Next
            If ok Then Return True
        Next
        Return False
    End Function

End Module
