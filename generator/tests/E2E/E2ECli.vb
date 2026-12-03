Imports System
Imports System.IO
Imports System.Text
Imports System.Diagnostics

Module E2ECli

    Sub Run()
        Dim exe As String = Path.Combine(TestRunner.Root, "generator", "runner", "ck201-gen.exe")
        If Not File.Exists(exe) Then
            TestRunner.Ok("e2e.exe.exists", False)
            Return
        End If

        Dim gnrc As String = Path.Combine(TestRunner.Root, "generator", "data", "GNRC.xlsx")
        Dim tpl As String = Path.Combine(TestRunner.Root, "generator", "templates")
        Dim golden As String = Path.Combine(TestRunner.Root, "generator", "tests", "golden.txt")
        Dim temp As String = Path.Combine(Path.GetTempPath(), "ck201-e2e-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(temp)
        Try
            Dim out1 As String = Path.Combine(temp, "out1.txt")
            Dim stdout As String = ""
            Dim stderr As String = ""
            Dim code As Integer

            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out1 & """", stdout, stderr, code)
            TestRunner.Eq("e2e.exit", "0", code.ToString())
            TestRunner.Eq("e2e.stdout.silent", "", stdout)
            TestRunner.Eq("e2e.stderr.silent", "", stderr)
            TestRunner.Ok("e2e.file.exists", File.Exists(out1))
            TestRunner.Ok("e2e.golden", FilesEqual(out1, golden))

            Dim out2 As String = Path.Combine(temp, "out2.txt")
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out2 & """", stdout, stderr, code)
            TestRunner.Ok("e2e.determinism", FilesEqual(out1, out2))

            Dim bytes As Byte() = File.ReadAllBytes(out1)
            TestRunner.Ok("e2e.no.bom", Not (bytes.Length >= 3 AndAlso bytes(0) = &HEF AndAlso bytes(1) = &HBB AndAlso bytes(2) = &HBF))
            TestRunner.Ok("e2e.crlf", ContainsBytes(bytes, New Byte() {13, 10}))
            TestRunner.Ok("e2e.cp1251", ContainsBytes(bytes, Encoding.GetEncoding(1251).GetBytes("Лист")))

            RunExe(exe, "--gnrc """ & Path.Combine(temp, "none.xlsx") & """ --templates """ & tpl & """ --out """ & Path.Combine(temp, "x.txt") & """", stdout, stderr, code)
            TestRunner.Eq("e2e.missing.gnrc.exit", "2", code.ToString())
            TestRunner.Ok("e2e.missing.gnrc.stderr", stderr.Contains("Не найден GNRC"))

            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & Path.Combine(temp, "none") & """ --out """ & Path.Combine(temp, "y.txt") & """", stdout, stderr, code)
            TestRunner.Eq("e2e.missing.templates.exit", "2", code.ToString())
            TestRunner.Ok("e2e.missing.templates.stderr", stderr.Contains("Не найдена папка шаблонов"))

            Dim out3 As String = Path.Combine(temp, "new", "out3.txt")
            RunExe(exe, "--gnrc """ & gnrc & """ --templates """ & tpl & """ --out """ & out3 & """", stdout, stderr, code)
            TestRunner.Eq("e2e.create.out.dir", "0", code.ToString())
            TestRunner.Ok("e2e.create.out.file", File.Exists(out3))
        Finally
            Try
                Directory.Delete(temp, True)
            Catch
            End Try
        End Try
    End Sub

    Sub RunExe(exe As String, args As String, ByRef stdout As String, ByRef stderr As String, ByRef code As Integer)
        Dim psi As New ProcessStartInfo()
        psi.FileName = exe
        psi.Arguments = args
        psi.WorkingDirectory = TestRunner.Root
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
