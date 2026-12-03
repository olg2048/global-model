Imports System
Imports System.IO
Imports System.Text
Imports System.Collections.Generic

Module IntegrationCmain

    Sub Run()
        Dim oldTemplates As String = Program.TemplatesDir
        Program.TemplatesDir = Path.Combine(TestRunner.Root, "generator", "templates")

        ' Плюс, пропуск без плюса, комментарий, остановка на пустой A
        Dim rows As New List(Of String())
        rows.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rows.Add(New String() {"TON", "C1", "", "IN=A,PT=5", "OUT=Q", "", "", "+"})
        rows.Add(New String() {"TON", "C2", "", "IN=A,PT=5", "OUT=Q", "", "", ""})
        rows.Add(New String() {"//", "COMMENT", "", "", "", "", "", "+"})
        rows.Add(New String() {"", "", "", "", "", "", "", ""})
        rows.Add(New String() {"TON", "C3", "", "IN=A,PT=5", "OUT=Q", "", "", "+"})

        Dim s As String = TestRunner.RunCmain(rows)
        TestRunner.Contains("int.ton.in", s, "__private[""C1_IN""]")
        TestRunner.Contains("int.ton.out", s, "__private[""OUT""]=__private[""C1_Q""]")
        TestRunner.Ok("int.skip.no.plus", Not s.Contains("C2_IN"))
        TestRunner.Contains("int.comment", s, "// COMMENT")
        TestRunner.Ok("int.stop.empty.a", Not s.Contains("C3_IN"))
        TestRunner.Ok("int.no.errors", Program.Errors = 0)

        ' Пустой E -> выходом считается XYS
        Dim rowsE As New List(Of String())
        rowsE.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsE.Add(New String() {"TON", "C9", "", "IN=A,PT=5", "", "", "", "+"})
        Dim sE As String = TestRunner.RunCmain(rowsE)
        TestRunner.Contains("int.empty.e", sE, "__private[""C9_IN""]")

        ' MOVEN: PutParam1 после OUT10
        Dim rowsM As New List(Of String())
        rowsM.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsM.Add(New String() {"MOVEN", "C3", "", "IN=RUN,IN1=A,IN2=B,IN3=C,IN4=D,IN5=E,IN6=F,IN7=G,IN8=H,IN9=I,IN10=J,", "O1=OUT1,O2=OUT2,O3=OUT3,O4=OUT4,O5=OUT5,O6=OUT6,O7=OUT7,O8=OUT8,O9=OUT9,O10=OUT10,", "", "", "+"})
        Dim sM As String = TestRunner.RunCmain(rowsM)
        TestRunner.Contains("int.moven.out10", sM, "__private[""O10""]=__private[""C3_OUT10""]; //MOVEN")

        ' Неизвестный тип: ничего не пишет и не считает ошибкой
        Dim rowsU As New List(Of String())
        rowsU.Add(New String() {"A", "B", "C", "D", "E", "F", "G", "H"})
        rowsU.Add(New String() {"UNKNOWN", "C4", "", "IN=A", "Q=OUT", "", "", "+"})
        Dim sU As String = TestRunner.RunCmain(rowsU)
        TestRunner.Ok("int.unknown.ignored", Not sU.Contains("C4"))
        TestRunner.Ok("int.unknown.no.error", Program.Errors = 0)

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
            TestRunner.RunCmain(rowsMiss)
        Finally
            Console.SetError(oldErr)
        End Try
        TestRunner.Ok("int.missing.template.error", Program.Errors = 1)
        TestRunner.Ok("int.missing.template.message", errSw.ToString().Contains("ОШИБКА"))
        Directory.Delete(temp, True)

        Program.TemplatesDir = oldTemplates
    End Sub

End Module
