Imports System
Imports System.IO
Imports System.Text
Imports System.Collections.Generic
Imports Microsoft.VisualBasic

Module TestRunner

    Public Passed As Integer = 0
    Public Failed As Integer = 0
    Public Root As String

    Sub Main(args As String())
        Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\.."))
        Dim mode As String = If(args.Length > 0, args(0), "--all")
        If mode = "--unit" OrElse mode = "--all" Then
            UnitPositions.Run()
            UnitParams.Run()
            UnitBuiltins.Run()
        End If
        If mode = "--integration" OrElse mode = "--all" Then
            IntegrationCmain.Run()
        End If
        If mode = "--e2e" OrElse mode = "--all" Then
            E2ECli.Run()
        End If
        Console.WriteLine("PASS=" & Passed & " FAIL=" & Failed)
        Environment.Exit(If(Failed = 0, 0, 1))
    End Sub

    Public Sub Ok(name As String, condition As Boolean)
        If condition Then
            Passed += 1
        Else
            Failed += 1
            Console.WriteLine("FAIL: " & name)
        End If
    End Sub

    Public Sub Eq(name As String, expected As String, actual As String)
        If expected = actual Then
            Passed += 1
        Else
            Failed += 1
            Console.WriteLine("FAIL: " & name & " expected=[" & expected & "] actual=[" & actual & "]")
        End If
    End Sub

    Public Sub Contains(name As String, text As String, part As String)
        Ok(name, text.Contains(part))
    End Sub

    Public Function Capture(action As Action) As String
        Dim sw As New StringWriter()
        sw.NewLine = vbCrLf
        Program.Writer = sw
        Program.Errors = 0
        action()
        Return sw.ToString().TrimEnd(ChrW(13), ChrW(10))
    End Function

    Public Function RunCmain(rows As List(Of String())) As String
        Dim sw As New StringWriter()
        sw.NewLine = vbCrLf
        Program.Writer = sw
        Program.Errors = 0
        Program.Cmain(rows)
        Return sw.ToString()
    End Function

End Module
