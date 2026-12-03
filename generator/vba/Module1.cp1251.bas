Sub Cmain()
Dim Parths1 As String, i As Integer, CH As Integer
Dim TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, s1 As String, s2 As String
Dim i1 As Integer, i2 As Integer, i3
'vbCrLf - перенос строки <- из /

' Подготовка цикла генерации программы С
CH = 0
On Error Resume Next
Parths1 = ThisWorkbook.Path & "\Программа С для АСУСИМ.txt"
Kill Parths1
On Error GoTo 0

With Worksheets("GNRC")
    KGNRC = 2
    Do While Len(Trim(.Range("A" & Trim(Str(KGNRC))))) > 0
        If InStr(Trim(.Range("H" & Trim(Str(KGNRC)))), "+") > 0 Then
        TypeS = Trim(.Range("A" & Trim(Str(KGNRC))))
        XYS = Trim(.Range("B" & Trim(Str(KGNRC))))
        NameS = Trim(.Range("C" & Trim(Str(KGNRC))))
        Ins = Trim(.Range("D" & Trim(Str(KGNRC))))
        Outs = Trim(.Range("E" & Trim(Str(KGNRC)))):         If Len(Outs) = 0 Then Outs = XYS
        If TypeS = "EQ" Then
            Call EQC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "SUB" Then
            Call SUBC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "DIV" Then
            Call DIVC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "ADD" Then
            Call ADDC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "MUL" Then
            Call MULC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "MOVE" Then
            Call MOVEC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "LT" Then
            Call LTC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "LE" Then
            Call LEC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "GE" Then
            Call GEC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "AND" Then
            Call ANDC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "OR" Then
            Call ORC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "NUMBITS" Then
            Call NUMBITC(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
        End If
        If TypeS = "//" Then
            m = AddIntoTXTfile(Parths1, "// " & XYS & vbCrLf)
        End If
        If TypeS = "First_OUT" Or TypeS = "MODELF" Or TypeS = "LOCKCO" Or TypeS = "FACTS" Or TypeS = "MOVEN" Or TypeS = "GT4" Or TypeS = "EQ4" Or TypeS = "SELECT_INT" Or TypeS = "LIMIT" Or TypeS = "CTU" Or TypeS = "TP_RESET" Or TypeS = "TOF" Or TypeS = "TON" Or TypeS = "RS" Or TypeS = "SR" Or TypeS = "TP" Or TypeS = "R_TRIG" Or TypeS = "F_TRIG" Or TypeS = "PUMP1" Or TypeS = "BLINK" Or TypeS = "CH_2" Then
            Call GetParam1(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
            f = FreeFile
            Parths2 = ThisWorkbook.Path & "\" & TypeS & ".txt"
            Open Parths2 For Input As #f
            Do While Not EOF(f)
                Line Input #f, s1
                i1 = 1
                s2 = s1
                Do While i1 <= Len(s1)
                    i2 = InStr(i1, s1, "#")
                    If i2 > 0 Then
                        i3 = InStr(i2 + 1, s1, "#")
                        If i3 = 0 Then Exit Do
                        s3 = Mid(s1, i2, i3 - i2 + 1)
                        s4 = Mid(s1, i2 + 1, i3 - i2 - 1)
                        s5 = "__private[""" & XYS & "_" & s4 & """]"
                        s2 = Replace(s2, s3, s5)
                        i1 = i3 + 1
                    Else
                        Exit Do
                    End If
                Loop

                    m = AddIntoTXTfile(Parths1, s2 & "  // " & TypeS & vbCrLf)
                    If TypeS = "MOVEN" And InStr(s2, "OUT10") > 0 Then ' только для MOVEN параметры выхода размещаются в основной программе
                        Call PutParam1(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
                    End If


            Loop
            Close f
            If TypeS <> "FACTS" And TypeS <> "MOVEN" Then
                Call PutParam1(Parths1, TypeS, XYS, NameS, Ins, Outs, KGNRC, CH)
            End If
        End If
        End If
        KGNRC = KGNRC + 1
    Loop
End With
MsgBox "Генерация программы завершена с количеством ошибок= " & Str(CH)
End Sub
Function SelectInPosition(Field1 As String) As String
Dim Outs As String
' Определение входной позиции
' если это число, строка Field1 - не меняется
' если это строка и в строке есть тире, это выход другого блока. Т.е. __in["xxx"]. тире меняется на подчеркивание
' если есть/нет подчеркивание - позиция сохраняется
Outs = Field1
If InStr("-0123456789", Mid(Outs, 1, 1)) > 0 Then
    SelectInPosition = Field1
    Exit Function
End If
If InStr(Outs, "-") > 0 Then ' в позиции есть тире
    Outs = Replace(Outs, "-", "_")
    SelectInPosition = InversPosition("__in[""" & Outs & """]")
    Exit Function
Else ' в позиции нет подчеркивания. Поле сохраняется
    SelectInPosition = InversPosition("__private[""" & Outs & """]")
End If
End Function
Function InversPosition(Field1 As String) As String
Dim s2 As String
If InStr(Field1, "@") > 0 Then 'есть инверсия
        s2 = Replace(Field1, "@", "")
        InversPosition = "(" & s2 & ">0 ? 0:1)"
Else
    InversPosition = Field1
End If

End Function

Function SelectOutPosition(Field1 As String) As String
Dim Outs As String
' Определение выходной позиции
' не может быть числом. Это ошька
' если это строка и в строке есть тире, это вход другого блока. Т.е. __out["xxx"]. тире меняется на подчеркивание
' если есть/нет подчеркивание - позиция сохраняется
Outs = Field1
If InStr("-0123456789", Mid(Outs, 1, 1)) > 0 Then
    SelectOutPosition = Field1
    Exit Function
End If
If InStr(Outs, "-") > 0 Then ' в позиции есть тире
    Outs = Replace(Outs, "-", "_")
    SelectOutPosition = "__out[""" & Outs & """]"
    Exit Function
ElseIf InStr(Outs, "_") > 0 Then ' в позиции есть подчеркивание. Поле без изменений
    SelectOutPosition = "__private[""" & Outs & """]"
Else ' в позиции нет подчеркивания. Поле сохраняется
    SelectOutPosition = "__private[""" & Outs & """]"
End If
End Function
Function GetParam1(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer, i2 As Integer, i3 As Integer, i4 As Integer, i5 As Integer, KIns As Integer
If InStr(Ins, "=") = 0 Then 'есть параметры сектора)
    Exit Function
End If
' поиск параметров в цикле
i1 = 1
i11 = 1
KIns = 1
Do While i1 < Len(Ins)
    i2 = InStr(i1, Ins, ",")
    If i2 = 0 Then
        i2 = Len(Ins) ' определили границы поля входа
    Else
        i2 = i2 - 1
    End If
    i22 = InStr(i11, Outs, ",")
    If i22 = 0 Then
        i22 = Len(Outs) ' определили границы поля входа
    Else
        i22 = i22 - 1
    End If
    i3 = InStr(i1, Ins, "=")
    i33 = InStr(i11, Outs, "=")
    If i3 > 0 Then 'это поле с параметром
        If TypeS = "MOVENхxxxxxxxxxx" Then ' неисполняемый сегмент
            i5 = 1
            i55 = 1
            For i4 = 1 To KIns - 1
                If KIns > 1 Then
                    i5 = InStr(i5 + 1, Ins, ",")
                    i55 = InStr(i55 + 1, Outs, ",")
                 End If
            Next i4
            i6 = InStr(i5 + 1, Ins, "=")
            i66 = InStr(i55 + 1, Outs, "=")
            If i6 > 0 Then
                s8 = Mid(Outs, i55 + 1, i66 - i55 - 1)
            Else
                s8 = Mid(Outs, i66 + 1, Len(Outs) - i66 - 1)
            End If
            s9 = SelectInPosition(Mid(Ins, i3 + 1, i2 - i3))
            s10 = "__private[""" & s8 & """]"
            If InStr(s10, "-") > 0 Then s10 = Replace(s10, "private", "out")
            If KIns > 1 Then
                s3 = "__private[""" & XYS & "_IN" & Trim(Str(KIns)) & """]" & "=(" & "__private[""" & XYS & "_IN1" & """]" & ">0 ? " & s9 & ":" & s10 & ");"
            Else
                s3 = "__private[""" & XYS & "_" & Mid(Ins, i1, i3 - i1) & """]=" & SelectInPosition(Mid(Ins, i3 + 1, i2 - i3)) & ";"
            End If


        ElseIf TypeS = "FACTS" Then
            i5 = 1
            i55 = 1
            For i4 = 1 To KIns - 1
                If KIns > 1 Then
                    i5 = InStr(i5 + 1, Ins, ",")
                    i55 = InStr(i55 + 1, Outs, ",")
                 End If
            Next i4
            i6 = InStr(i55 + 1, Outs, "=")
            i66 = InStr(i6 + 1, Outs, ",")
            If KIns = 1 Then
                s8 = SelectOutPosition(Mid(Outs, i55, i6 - i55))
            Else
                s8 = SelectOutPosition(Mid(Outs, i55 + 1, i6 - i55 - 1))
            End If

            s9 = "__private[""" & "FACT" & Trim(Str(KIns)) & """]"
            s10 = SelectInPosition(Mid(Ins, i3 + 1, i2 - i3))
            s12 = "__private[""" & XYS & "_TFACT" & """]"
            s3 = s9 & "=((" & s10 & "==" & s8 & "&&" & s9 & "==0" & ") ? " & s12 & ":" & s9 & ");"

        Else
            s3 = "__private[""" & XYS & "_" & Mid(Ins, i1, i3 - i1) & """]=" & SelectInPosition(Mid(Ins, i3 + 1, i2 - i3)) & ";"
        End If


        m = AddIntoTXTfile(Parths1, s3 & " //" & TypeS & vbCrLf)
    End If
    KIns = KIns + 1
    i1 = i2 + 2
    i11 = i22 + 2
Loop
End Function
Function PutParam1(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer, Outs2 As String
If InStr(Outs, "=") = 0 Then 'есть параметры сектора)
    Exit Function
End If
' поиск параметров в цикле
i1 = 1
s1 = Outs
Do While i1 < Len(Outs)
i2 = InStr(i1, Outs, ",")
If i2 = 0 Then
    i2 = Len(Outs) ' определили границы поля входа
Else
    i2 = i2 - 1
End If

i3 = InStr(i1, Outs, "=")
If i3 > 0 Then 'это поле с параметром
'    s3 = "__private[""" & XYS & "_" & Mid(Outs, i1, i3 - i1) & """]=" & SelectInPosition(Mid(Outs, i3 + 1, i2 - i3)) & ";"


    Outs2 = Mid(Outs, i3 + 1, i2 - i3)
    If InStr("0123456789", Mid(Outs2, 1, 1)) > 0 Then ' присваивается цифра




    ElseIf InStr(Outs2, "-") > 0 Then ' в позиции есть тире
        Outs2 = Replace(Outs2, "-", "_")
        Outs2 = "__out[""" & Outs2 & """]"
    Else ' в позиции нет подчеркивания. Поле сохраняется
        Outs2 = "__private[""" & XYS & "_" & Outs2 & """]"
    End If









s3 = SelectOutPosition(Mid(Outs, i1, i3 - i1)) & "=" & Outs2 & ";"
'    s3 = SelectOutPosition(Mid(Outs, i1, i3 - i1)) & "=" & "__private[""" & XYS & "_" & Mid(Outs, i3 + 1, i2 - i3) & """];"
    m = AddIntoTXTfile(Parths1, s3 & " //" & TypeS & vbCrLf)
End If


i1 = i2 + 2
Loop
End Function
Sub NUMBITC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer, KALRM As Integer
Dim i As Integer, j As Integer, k As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош OR. Позиция выходов нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск входов AND
i1 = 1
s1 = s3 & "=("
Do While i1 < Len(Ins)
i2 = InStr(i1, Ins, ",")
If i2 = 0 Then
    i2 = Len(Ins) ' определили границы поля входа
Else
    i2 = i2 - 1
End If
s2 = Mid(Ins, i1, i2 - i1 + 1)
s4 = SelectInPosition(s2)
s5 = "(" & s4 & ">0 ? 1:0)"
s1 = s1 & s5 & "+"
i1 = i2 + 2
Loop
s1 = Mid(s1, 1, Len(s1) - 1) & ");"
m = AddIntoTXTfile(Parths1, s1 & "  // " & TypeS & vbCrLf)

End Sub

Sub ADDC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош GE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=" & s1 & "+" & s2 & ";"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub

Sub MULC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош GE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=" & s1 & "*" & s2 & ";"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub

Sub DIVC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош GE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=" & s1 & "/" & s2 & ";"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub

Sub SUBC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош GE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=" & s1 & "-" & s2 & ";"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub
Sub MOVEC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
If Len(Outs) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош MOVE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
If Len(Ins) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош MOVE. Позиция входа нулевой длины  " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
s3 = SelectOutPosition(Outs)
s2 = SelectInPosition(Ins)
s4 = s3 & "=" & s2 & ";"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)
End Sub



Sub ORC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer, KIns As Integer
Dim i As Integer, j As Integer, k As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош OR. Позиция выходов нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск входов AND
i1 = 1
KIns = 0 ' количество входов
s1 = s3 & "=("
Do While i1 < Len(Ins)
i2 = InStr(i1, Ins, ",")
'If i2 = 0 And KIns = 0 Then
'    m = AddIntoTXTfile(Parths1, "Ош OR. Только один параметр входа " & Str(KGNRC) & vbCrLf): CH = CH + 1
'    Exit Sub
'End If
KIns = KIns + 1
If i2 = 0 Then
    i2 = Len(Ins) ' определили границы поля входа
Else
    i2 = i2 - 1
End If
s2 = Mid(Ins, i1, i2 - i1 + 1)
k = 0
For i = 1 To 4
    If i = 1 Then
        k = InStr(s2, "="): If k > 0 Then Exit For
    ElseIf i = 2 Then
        k = InStr(s2, ">"): If k > 0 Then Exit For
    ElseIf i = 3 Then
        k = InStr(s2, "<"): If k > 0 Then Exit For
    ElseIf i = 4 Then
        k = InStr(s2, "#"): If k > 0 Then Exit For
    Else
        Exit For
    End If
Next i
If k = 0 Then
    s2 = SelectInPosition(Mid(Ins, i1, i2 - i1 + 1)) ' определили поле
    If InStr(s2, "@") > 0 Then 'есть инверсия
        s2 = Replace(s2, "@", "")
        s1 = s1 & "(" & s2 & ">0 ? 0:1)==1 " & "||"
    Else ' нет инверсии
        s1 = s1 & s2 & ">0 " & "||"
    End If
Else
    s4 = SelectInPosition(Mid(Ins, i1, k - 1)) ' определили 3 поля
    s5 = Mid("=><#", i, 1)
    If s5 = "=" Then s5 = "=="
    s6 = SelectInPosition(Mid(s2, k + 1))
    s2 = s4 & s5 & s6
    s1 = s1 & s2 & "||"

End If
i1 = i2 + 2
Loop
s1 = Mid(s1, 1, Len(s1) - 2) & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s1 & "  // " & TypeS & vbCrLf)

End Sub


Sub ANDC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer, KIns As Integer
Dim i As Integer, j As Integer, k As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош OR. Позиция выходов нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск входов AND
i1 = 1
KIns = 0 ' количество входов
s1 = s3 & "=("
Do While i1 < Len(Ins)
i2 = InStr(i1, Ins, ",")
'If i2 = 0 And KIns = 0 Then
'    m = AddIntoTXTfile(Parths1, "Ош OR. Только один параметр входа " & Str(KGNRC) & vbCrLf): CH = CH + 1
'    Exit Sub
'End If
KIns = KIns + 1
If i2 = 0 Then
    i2 = Len(Ins) ' определили границы поля входа
Else
    i2 = i2 - 1
End If
s2 = Mid(Ins, i1, i2 - i1 + 1)
k = 0
For i = 1 To 4
    If i = 1 Then
        k = InStr(s2, "="): If k > 0 Then Exit For
    ElseIf i = 2 Then
        k = InStr(s2, ">"): If k > 0 Then Exit For
    ElseIf i = 3 Then
        k = InStr(s2, "<"): If k > 0 Then Exit For
    ElseIf i = 4 Then
        k = InStr(s2, "#"): If k > 0 Then Exit For
    Else
        Exit For
    End If
Next i
If k = 0 Then
    s2 = SelectInPosition(Mid(Ins, i1, i2 - i1 + 1)) ' определили поле
    If InStr(s2, "@") > 0 Then 'есть инверсия
        s2 = Replace(s2, "@", "")
        s1 = s1 & "(" & s2 & ">0 ? 0:1)==1 " & "&&"
    Else ' нет инверсии
        s1 = s1 & s2 & ">0 " & "&&"
    End If
Else
    s4 = SelectInPosition(Mid(Ins, i1, k - 1)) ' определили 3 поля
    s5 = Mid("=><#", i, 1)
    If s5 = "=" Then s5 = "=="
    s6 = SelectInPosition(Mid(s2, k + 1))
    s2 = s4 & s5 & s6
    s1 = s1 & s2 & "&&"

End If
i1 = i2 + 2
Loop
s1 = Mid(s1, 1, Len(s1) - 2) & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s1 & "  // " & TypeS & vbCrLf)

End Sub

Sub EQC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош EQ. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош EQ. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош EQ. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=(" & s1 & "==" & s2 & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub
Sub GEC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош GE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош GE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=(" & s1 & ">=" & s2 & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub
Sub LTC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош LE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош LT. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош LT. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=(" & s1 & "<" & s2 & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub
Sub LEC(Parths1 As String, TypeS As String, XYS As String, NameS As String, Ins As String, Outs As String, KGNRC As Integer, CH As Integer)
Dim s1 As String, s2 As String, s3 As String, s4 As String, i1 As Integer
s3 = SelectOutPosition(Outs)
If Len(s3) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош LE. Позиция выхода нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If
' поиск полей сравнения
i1 = InStr(Ins, ",")
If i1 > 0 Then
    s1 = Mid(Ins, 1, i1 - 1)
    s2 = Mid(Ins, i1 + 1)
Else
    m = AddIntoTXTfile(Parths1, "Ош LE. Нет разделителя полей сравнения " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Return
End If
If Len(s1) = 0 Or Len(s2) = 0 Then
    m = AddIntoTXTfile(Parths1, "Ош LE. Поля сравнения нулевой длины " & Str(KGNRC) & vbCrLf): CH = CH + 1
    Exit Sub
End If

s1 = SelectInPosition(s1)
s2 = SelectInPosition(s2)

s4 = s3 & "=(" & s1 & "<=" & s2 & " ? 1:0);"
m = AddIntoTXTfile(Parths1, s4 & "  // " & TypeS & vbCrLf)

End Sub
Function SaveTXTfile(ByVal filename As String, ByVal txt As String) As Boolean
    On Error Resume Next: Err.Clear
    Set fso = CreateObject("scripting.filesystemobject")
    Set ts = fso.CreateTextFile(filename, True)
    ts.Write txt: ts.Close
    SaveTXTfile = Err = 0
    Set ts = Nothing: Set fso = Nothing
End Function

Function AddIntoTXTfile(ByVal filename As String, ByVal txt As String) As Boolean
    On Error Resume Next: Err.Clear
    Set fso = CreateObject("scripting.filesystemobject")
    Set ts = fso.OpenTextFile(filename, 8, True): ts.Write txt: ts.Close
    Set ts = Nothing: Set fso = Nothing
    AddIntoTXTfile = Err = 0
End Function
