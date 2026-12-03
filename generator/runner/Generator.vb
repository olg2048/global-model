Imports System
Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports System.Collections.Generic
Imports System.Xml
Imports Microsoft.VisualBasic

Module Program

    Dim TemplatesDir As String
    Dim Writer As StreamWriter
    Dim Errors As Integer = 0

    Sub Main(args As String())
        Dim gnrcPath As String = "generator\data\GNRC.xlsx"
        Dim outPath As String = "out\Программа С для АСУСИМ.txt"
        TemplatesDir = "generator\templates"

        Dim i As Integer = 0
        While i < args.Length
            Select Case args(i)
                Case "--gnrc"
                    i += 1
                    If i < args.Length Then gnrcPath = args(i)
                Case "--templates"
                    i += 1
                    If i < args.Length Then TemplatesDir = args(i)
                Case "--out"
                    i += 1
                    If i < args.Length Then outPath = args(i)
                Case Else
                    Console.WriteLine("Неизвестный параметр: " & args(i))
            End Select
            i += 1
        End While

        If Not File.Exists(gnrcPath) Then
            Console.WriteLine("Не найден GNRC: " & gnrcPath)
            Environment.Exit(2)
        End If
        If Not Directory.Exists(TemplatesDir) Then
            Console.WriteLine("Не найдена папка шаблонов: " & TemplatesDir)
            Environment.Exit(2)
        End If

        Dim outDir As String = Path.GetDirectoryName(Path.GetFullPath(outPath))
        If Not String.IsNullOrEmpty(outDir) AndAlso Not Directory.Exists(outDir) Then
            Directory.CreateDirectory(outDir)
        End If

        Dim rows As List(Of String()) = LoadRows(gnrcPath)
        Writer = New StreamWriter(outPath, False, Encoding.GetEncoding(1251))
        Writer.NewLine = vbCrLf
        Try
            Cmain(rows)
        Finally
            Writer.Close()
        End Try

        Console.WriteLine("Готово: " & outPath)
        Console.WriteLine("Ошибок: " & Errors)
    End Sub

    Function LoadRows(path As String) As List(Of String())
        Dim ext As String = System.IO.Path.GetExtension(path).ToLower()
        If ext = ".xlsx" OrElse ext = ".xlsm" Then Return LoadXlsx(path)
        If ext = ".tsv" Then Return LoadTsv(path)
        Return LoadCsv(path)
    End Function

    Function LoadXlsx(path As String) As List(Of String())
        Dim sharedStrings As New List(Of String)
        Dim rows As New List(Of String())
        Using zip As ZipArchive = ZipFile.OpenRead(path)
            Dim sharedEntry As ZipArchiveEntry = zip.GetEntry("xl/sharedStrings.xml")
            If sharedEntry IsNot Nothing Then
                Dim doc As New XmlDocument()
                doc.Load(sharedEntry.Open())
                For Each si As XmlNode In doc.SelectNodes("//*[local-name()='si']")
                    Dim sb As New StringBuilder()
                    For Each t As XmlNode In si.SelectNodes(".//*[local-name()='t']")
                        sb.Append(t.InnerText)
                    Next
                    sharedStrings.Add(sb.ToString())
                Next
            End If

            Dim wbDoc As New XmlDocument()
            wbDoc.Load(zip.GetEntry("xl/workbook.xml").Open())
            Dim sheetNode As XmlNode = Nothing
            For Each n As XmlNode In wbDoc.SelectNodes("//*[local-name()='sheet']")
                Dim nameAttr As XmlAttribute = n.Attributes("name")
                If nameAttr IsNot Nothing AndAlso nameAttr.Value.Equals("GNRC", StringComparison.OrdinalIgnoreCase) Then
                    sheetNode = n
                    Exit For
                End If
            Next
            If sheetNode Is Nothing Then Throw New Exception("Лист GNRC не найден")
            Dim rid As String = ""
            For Each a As XmlAttribute In sheetNode.Attributes
                If a.LocalName = "id" Then rid = a.Value
            Next

            Dim relDoc As New XmlDocument()
            relDoc.Load(zip.GetEntry("xl/_rels/workbook.xml.rels").Open())
            Dim target As String = ""
            For Each n As XmlNode In relDoc.SelectNodes("//*[local-name()='Relationship']")
                Dim idAttr As XmlAttribute = n.Attributes("Id")
                If idAttr IsNot Nothing AndAlso idAttr.Value = rid Then
                    target = n.Attributes("Target").Value
                    Exit For
                End If
            Next
            If target = "" Then Throw New Exception("Не найден файл листа GNRC")
            If target.StartsWith("/") Then target = target.Substring(1) Else target = "xl/" & target

            Dim sheetDoc As New XmlDocument()
            sheetDoc.Load(zip.GetEntry(target).Open())
            Dim maxRow As Integer = 0
            Dim cells As New Dictionary(Of Integer, Dictionary(Of Integer, String))
            For Each rowNode As XmlNode In sheetDoc.SelectNodes("//*[local-name()='row']")
                Dim rAttr As XmlAttribute = rowNode.Attributes("r")
                Dim r As Integer = If(rAttr IsNot Nothing, Integer.Parse(rAttr.Value), maxRow + 1)
                If r > maxRow Then maxRow = r
                Dim dict As New Dictionary(Of Integer, String)
                For Each c As XmlNode In rowNode.SelectNodes("*[local-name()='c']")
                    Dim refAttr As XmlAttribute = c.Attributes("r")
                    Dim col As Integer = ColumnIndex(If(refAttr IsNot Nothing, refAttr.Value, ""))
                    Dim tAttr As XmlAttribute = c.Attributes("t")
                    Dim t As String = If(tAttr IsNot Nothing, tAttr.Value, "")
                    Dim val As String = ""
                    If t = "s" Then
                        Dim vNode As XmlNode = c.SelectSingleNode("*[local-name()='v']")
                        If vNode IsNot Nothing Then
                            Dim idx As Integer = Integer.Parse(vNode.InnerText)
                            If idx >= 0 AndAlso idx < sharedStrings.Count Then val = sharedStrings(idx)
                        End If
                    ElseIf t = "inlineStr" Then
                        Dim isNode As XmlNode = c.SelectSingleNode("*[local-name()='is']")
                        If isNode IsNot Nothing Then
                            Dim sb As New StringBuilder()
                            For Each tn As XmlNode In isNode.SelectNodes(".//*[local-name()='t']")
                                sb.Append(tn.InnerText)
                            Next
                            val = sb.ToString()
                        End If
                    Else
                        Dim vNode As XmlNode = c.SelectSingleNode("*[local-name()='v']")
                        If vNode IsNot Nothing Then val = vNode.InnerText
                    End If
                    val = val.Replace(vbCrLf, vbLf).Replace(ChrW(13), ChrW(10))
                    dict(col) = val
                Next
                cells(r) = dict
            Next

            For r As Integer = 1 To maxRow
                Dim arr(7) As String
                For c As Integer = 1 To 8
                    arr(c - 1) = ""
                    If cells.ContainsKey(r) AndAlso cells(r).ContainsKey(c) Then arr(c - 1) = cells(r)(c)
                Next
                rows.Add(arr)
            Next
        End Using
        Return rows
    End Function

    Function ColumnIndex(cellRef As String) As Integer
        Dim col As Integer = 0
        For Each ch As Char In cellRef
            If Char.IsLetter(ch) Then
                col = col * 26 + (Asc(UCase(ch)) - Asc("A"c) + 1)
            Else
                Exit For
            End If
        Next
        Return col
    End Function

    Function LoadTsv(path As String) As List(Of String())
        Dim list As New List(Of String())
        For Each line As String In File.ReadAllLines(path, Encoding.UTF8)
            list.Add(line.Split(ChrW(9)))
        Next
        Return list
    End Function

    Function LoadCsv(path As String) As List(Of String())
        Dim text As String = File.ReadAllText(path, Encoding.UTF8)
        If text.Length > 0 AndAlso text(0) = ChrW(&HFEFF) Then text = text.Substring(1)
        Dim rows As New List(Of String())
        Dim row As New List(Of String)
        Dim field As New StringBuilder
        Dim inQuotes As Boolean = False
        Dim i As Integer = 0
        While i < text.Length
            Dim c As Char = text(i)
            If inQuotes Then
                If c = """"c Then
                    If i + 1 < text.Length AndAlso text(i + 1) = """"c Then
                        field.Append(""""c)
                        i += 1
                    Else
                        inQuotes = False
                    End If
                Else
                    field.Append(c)
                End If
            Else
                Select Case c
                    Case """"c
                        inQuotes = True
                    Case ";"c
                        row.Add(field.ToString())
                        field.Clear()
                    Case ChrW(13)
                        ' CRLF: обрабатываем на LF
                    Case ChrW(10)
                        row.Add(field.ToString())
                        field.Clear()
                        rows.Add(row.ToArray())
                        row.Clear()
                    Case Else
                        field.Append(c)
                End Select
            End If
            i += 1
        End While
        If field.Length > 0 OrElse row.Count > 0 Then
            row.Add(field.ToString())
            rows.Add(row.ToArray())
        End If
        Return rows
    End Function

    Function GetField(row As String(), idx As Integer) As String
        If idx < row.Length Then Return row(idx)
        Return ""
    End Function

    Sub WriteOut(s As String)
        Writer.WriteLine(s)
    End Sub

    Sub ErrorOut(kind As String, msg As String)
        WriteOut("// ОШИБКА " & kind & ": " & msg)
        Errors += 1
    End Sub

    Function IsTemplateType(t As String) As Boolean
        Select Case t
            Case "First_OUT", "MODELF", "LOCKCO", "FACTS", "MOVEN", "GT4", "EQ4",
                 "SELECT_INT", "LIMIT", "CTU", "TP_RESET", "TOF", "TON", "RS",
                 "SR", "TP", "R_TRIG", "F_TRIG", "PUMP1", "BLINK", "CH_2"
                Return True
            Case Else
                Return False
        End Select
    End Function

    Sub Cmain(rows As List(Of String()))
        For r As Integer = 1 To rows.Count - 1
            Dim row As String() = rows(r)
            If row.Length = 0 Then Exit For
            Dim TypeS As String = GetField(row, 0).Trim()
            If TypeS.Length = 0 Then Exit For
            Dim H As String = GetField(row, 7).Trim()
            If H.Contains("+") Then
                Dim XYS As String = GetField(row, 1).Trim()
                Dim NameS As String = GetField(row, 2).Trim()
                Dim Ins As String = GetField(row, 3).Trim()
                Dim Outs As String = GetField(row, 4).Trim()
                If Outs.Length = 0 Then Outs = XYS

                Select Case TypeS
                    Case "EQ" : EQC(TypeS, XYS, NameS, Ins, Outs)
                    Case "SUB" : SUBC(TypeS, XYS, NameS, Ins, Outs)
                    Case "DIV" : DIVC(TypeS, XYS, NameS, Ins, Outs)
                    Case "ADD" : ADDC(TypeS, XYS, NameS, Ins, Outs)
                    Case "MUL" : MULC(TypeS, XYS, NameS, Ins, Outs)
                    Case "MOVE" : MOVEC(TypeS, XYS, NameS, Ins, Outs)
                    Case "LT" : LTC(TypeS, XYS, NameS, Ins, Outs)
                    Case "LE" : LEC(TypeS, XYS, NameS, Ins, Outs)
                    Case "GE" : GEC(TypeS, XYS, NameS, Ins, Outs)
                    Case "AND" : ANDC(TypeS, XYS, NameS, Ins, Outs)
                    Case "OR" : ORC(TypeS, XYS, NameS, Ins, Outs)
                    Case "NUMBITS" : NUMBITC(TypeS, XYS, NameS, Ins, Outs)
                End Select

                If TypeS = "//" Then
                    WriteOut("// " & XYS)
                End If

                If IsTemplateType(TypeS) Then
                    GetParam1(TypeS, XYS, NameS, Ins, Outs)
                    Dim tpl As String = Path.Combine(TemplatesDir, TypeS & ".txt")
                    If Not File.Exists(tpl) Then
                        ErrorOut(TypeS, "нет шаблона " & tpl)
                    Else
                        For Each s1 As String In File.ReadLines(tpl, Encoding.GetEncoding(1251))
                            Dim s2 As String = s1
                            Dim i1 As Integer = 1
                            Do While i1 <= Len(s1)
                                Dim i2 As Integer = InStr(i1, s1, "#")
                                If i2 > 0 Then
                                    Dim i3 As Integer = InStr(i2 + 1, s1, "#")
                                    If i3 = 0 Then Exit Do
                                    Dim s3 As String = Mid(s1, i2, i3 - i2 + 1)
                                    Dim s4 As String = Mid(s1, i2 + 1, i3 - i2 - 1)
                                    Dim s5 As String = "__private[""" & XYS & "_" & s4 & """]"
                                    s2 = Replace(s2, s3, s5)
                                    i1 = i3 + 1
                                Else
                                    Exit Do
                                End If
                            Loop
                            WriteOut(s2 & "  // " & TypeS)
                            If TypeS = "MOVEN" AndAlso InStr(s2, "OUT10") > 0 Then
                                PutParam1(TypeS, XYS, NameS, Ins, Outs)
                            End If
                        Next
                        If TypeS <> "FACTS" AndAlso TypeS <> "MOVEN" Then
                            PutParam1(TypeS, XYS, NameS, Ins, Outs)
                        End If
                    End If
                End If
            End If
        Next
    End Sub

    Function SelectInPosition(Field1 As String) As String
        Dim Outs As String = Field1
        If InStr("-0123456789", Mid(Outs, 1, 1)) > 0 Then Return Field1
        If InStr(Outs, "-") > 0 Then
            Outs = Replace(Outs, "-", "_")
            Return InversPosition("__in[""" & Outs & """]")
        Else
            Return InversPosition("__private[""" & Outs & """]")
        End If
    End Function

    Function InversPosition(Field1 As String) As String
        If InStr(Field1, "@") > 0 Then
            Dim s2 As String = Replace(Field1, "@", "")
            Return "(" & s2 & ">0 ? 0:1)"
        Else
            Return Field1
        End If
    End Function

    Function SelectOutPosition(Field1 As String) As String
        Dim Outs As String = Field1
        If InStr("-0123456789", Mid(Outs, 1, 1)) > 0 Then Return Field1
        If InStr(Outs, "-") > 0 Then
            Outs = Replace(Outs, "-", "_")
            Return "__out[""" & Outs & """]"
        Else
            Return "__private[""" & Outs & """]"
        End If
    End Function

    Sub GetParam1(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        If InStr(Ins, "=") = 0 Then Exit Sub
        Dim i1 As Integer = 1
        Dim i11 As Integer = 1
        Dim KIns As Integer = 1
        Do While i1 < Len(Ins)
            Dim i2 As Integer = InStr(i1, Ins, ",")
            If i2 = 0 Then i2 = Len(Ins) Else i2 = i2 - 1
            Dim i22 As Integer = InStr(i11, Outs, ",")
            If i22 = 0 Then i22 = Len(Outs) Else i22 = i22 - 1
            Dim i3 As Integer = InStr(i1, Ins, "=")
            If i3 > 0 Then
                If TypeS = "FACTS" Then
                    Dim i5 As Integer = 1
                    Dim i55 As Integer = 1
                    For i4 As Integer = 1 To KIns - 1
                        If KIns > 1 Then
                            i5 = InStr(i5 + 1, Ins, ",")
                            i55 = InStr(i55 + 1, Outs, ",")
                        End If
                    Next
                    Dim i6 As Integer = InStr(i55 + 1, Outs, "=")
                    Dim i66 As Integer = InStr(i6 + 1, Outs, ",")
                    Dim s8 As String
                    If KIns = 1 Then
                        s8 = SelectOutPosition(Mid(Outs, i55, i6 - i55))
                    Else
                        s8 = SelectOutPosition(Mid(Outs, i55 + 1, i6 - i55 - 1))
                    End If
                    Dim s9 As String = "__private[""FACT" & Trim(Str(KIns)) & """]"
                    Dim s10 As String = SelectInPosition(Mid(Ins, i3 + 1, i2 - i3))
                    Dim s12 As String = "__private[""" & XYS & "_TFACT""]"
                    Dim s3 As String = s9 & "=((" & s10 & "==" & s8 & "&&" & s9 & "==0" & ") ? " & s12 & ":" & s9 & ");"
                    WriteOut(s3 & " //" & TypeS)
                Else
                    Dim s3 As String = "__private[""" & XYS & "_" & Mid(Ins, i1, i3 - i1) & """]=" & SelectInPosition(Mid(Ins, i3 + 1, i2 - i3)) & ";"
                    WriteOut(s3 & " //" & TypeS)
                End If
            End If
            KIns += 1
            i1 = i2 + 2
            i11 = i22 + 2
        Loop
    End Sub

    Sub PutParam1(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        If InStr(Outs, "=") = 0 Then Exit Sub
        Dim i1 As Integer = 1
        Do While i1 < Len(Outs)
            Dim i2 As Integer = InStr(i1, Outs, ",")
            If i2 = 0 Then i2 = Len(Outs) Else i2 = i2 - 1
            Dim i3 As Integer = InStr(i1, Outs, "=")
            If i3 > 0 Then
                Dim Outs2 As String = Mid(Outs, i3 + 1, i2 - i3)
                If InStr("0123456789", Mid(Outs2, 1, 1)) > 0 Then
                    ' присваивается число — оставляем как есть
                ElseIf InStr(Outs2, "-") > 0 Then
                    Outs2 = Replace(Outs2, "-", "_")
                    Outs2 = "__out[""" & Outs2 & """]"
                Else
                    Outs2 = "__private[""" & XYS & "_" & Outs2 & """]"
                End If
                Dim s3 As String = SelectOutPosition(Mid(Outs, i1, i3 - i1)) & "=" & Outs2 & ";"
                WriteOut(s3 & " //" & TypeS)
            End If
            i1 = i2 + 2
        Loop
    End Sub

    Sub NUMBITC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        Dim s3 As String = SelectOutPosition(Outs)
        If Len(s3) = 0 Then
            ErrorOut(TypeS, "пустой выход")
            Exit Sub
        End If
        Dim i1 As Integer = 1
        Dim s1 As String = s3 & "=("
        Do While i1 < Len(Ins)
            Dim i2 As Integer = InStr(i1, Ins, ",")
            If i2 = 0 Then i2 = Len(Ins) Else i2 = i2 - 1
            Dim s2 As String = Mid(Ins, i1, i2 - i1 + 1)
            Dim s4 As String = SelectInPosition(s2)
            Dim s5 As String = "(" & s4 & ">0 ? 1:0)"
            s1 = s1 & s5 & "+"
            i1 = i2 + 2
        Loop
        s1 = Mid(s1, 1, Len(s1) - 1) & ");"
        WriteOut(s1 & "  // " & TypeS)
    End Sub

    Sub ADDC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryOp(TypeS, Ins, Outs, "+")
    End Sub

    Sub SUBC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryOp(TypeS, Ins, Outs, "-")
    End Sub

    Sub MULC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryOp(TypeS, Ins, Outs, "*")
    End Sub

    Sub DIVC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryOp(TypeS, Ins, Outs, "/")
    End Sub

    Sub BinaryOp(TypeS As String, Ins As String, Outs As String, op As String)
        Dim s3 As String = SelectOutPosition(Outs)
        If Len(s3) = 0 Then
            ErrorOut(TypeS, "пустой выход")
            Exit Sub
        End If
        Dim i1 As Integer = InStr(Ins, ",")
        If i1 = 0 Then
            ErrorOut(TypeS, "нет разделителя полей")
            Exit Sub
        End If
        Dim s1 As String = Mid(Ins, 1, i1 - 1)
        Dim s2 As String = Mid(Ins, i1 + 1)
        If Len(s1) = 0 OrElse Len(s2) = 0 Then
            ErrorOut(TypeS, "пустое поле")
            Exit Sub
        End If
        s1 = SelectInPosition(s1)
        s2 = SelectInPosition(s2)
        WriteOut(s3 & "=" & s1 & op & s2 & ";" & "  // " & TypeS)
    End Sub

    Sub EQC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryCmp(TypeS, Ins, Outs, "==")
    End Sub

    Sub LTC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryCmp(TypeS, Ins, Outs, "<")
    End Sub

    Sub LEC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryCmp(TypeS, Ins, Outs, "<=")
    End Sub

    Sub GEC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        BinaryCmp(TypeS, Ins, Outs, ">=")
    End Sub

    Sub BinaryCmp(TypeS As String, Ins As String, Outs As String, op As String)
        Dim s3 As String = SelectOutPosition(Outs)
        If Len(s3) = 0 Then
            ErrorOut(TypeS, "пустой выход")
            Exit Sub
        End If
        Dim i1 As Integer = InStr(Ins, ",")
        If i1 = 0 Then
            ErrorOut(TypeS, "нет разделителя полей")
            Exit Sub
        End If
        Dim s1 As String = Mid(Ins, 1, i1 - 1)
        Dim s2 As String = Mid(Ins, i1 + 1)
        If Len(s1) = 0 OrElse Len(s2) = 0 Then
            ErrorOut(TypeS, "пустое поле")
            Exit Sub
        End If
        s1 = SelectInPosition(s1)
        s2 = SelectInPosition(s2)
        WriteOut(s3 & "=(" & s1 & op & s2 & " ? 1:0);" & "  // " & TypeS)
    End Sub

    Sub MOVEC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        If Len(Outs) = 0 Then
            ErrorOut(TypeS, "пустой выход")
            Exit Sub
        End If
        If Len(Ins) = 0 Then
            ErrorOut(TypeS, "пустой вход")
            Exit Sub
        End If
        Dim s3 As String = SelectOutPosition(Outs)
        Dim s2 As String = SelectInPosition(Ins)
        WriteOut(s3 & "=" & s2 & ";" & "  // " & TypeS)
    End Sub

    Sub ORC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        LogicOp(TypeS, Ins, Outs, "||")
    End Sub

    Sub ANDC(TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String)
        LogicOp(TypeS, Ins, Outs, "&&")
    End Sub

    Sub LogicOp(TypeS As String, Ins As String, Outs As String, op As String)
        Dim s3 As String = SelectOutPosition(Outs)
        If Len(s3) = 0 Then
            ErrorOut(TypeS, "пустой выход")
            Exit Sub
        End If
        Dim i1 As Integer = 1
        Dim KIns As Integer = 0
        Dim s1 As String = s3 & "=("
        Do While i1 < Len(Ins)
            Dim i2 As Integer = InStr(i1, Ins, ",")
            KIns += 1
            If i2 = 0 Then i2 = Len(Ins) Else i2 = i2 - 1
            Dim s2 As String = Mid(Ins, i1, i2 - i1 + 1)
            Dim k As Integer = 0
            Dim i As Integer
            For i = 1 To 4
                If i = 1 Then
                    k = InStr(s2, "=") : If k > 0 Then Exit For
                ElseIf i = 2 Then
                    k = InStr(s2, ">") : If k > 0 Then Exit For
                ElseIf i = 3 Then
                    k = InStr(s2, "<") : If k > 0 Then Exit For
                ElseIf i = 4 Then
                    k = InStr(s2, "#") : If k > 0 Then Exit For
                End If
            Next
            If k = 0 Then
                s2 = SelectInPosition(Mid(Ins, i1, i2 - i1 + 1))
                If InStr(s2, "@") > 0 Then
                    s2 = Replace(s2, "@", "")
                    s1 = s1 & "(" & s2 & ">0 ? 0:1)==1 " & op
                Else
                    s1 = s1 & s2 & ">0 " & op
                End If
            Else
                Dim s4 As String = SelectInPosition(Mid(Ins, i1, k - 1))
                Dim s5 As String = Mid("=><#", i, 1)
                If s5 = "=" Then s5 = "=="
                Dim s6 As String = SelectInPosition(Mid(s2, k + 1))
                s2 = s4 & s5 & s6
                s1 = s1 & s2 & op
            End If
            i1 = i2 + 2
        Loop
        s1 = Mid(s1, 1, Len(s1) - 2) & " ? 1:0);"
        WriteOut(s1 & "  // " & TypeS)
    End Sub

End Module
