using System;

// Проверки правки колонки D: встроенные блоки — позиционно, шаблоны — KEY=VALUE.
public static class UnitEditor
{
    public static void Run()
    {
        // Встроенный EQ: порты A/B позиционные.
        TestRunner.Eq("editor builtin A", "X,1",
            GnrcInputs.Set("builtin", "M201_R,1", "A", 0, false, "X"));
        TestRunner.Eq("editor builtin B", "M,2",
            GnrcInputs.Set("builtin", "M,1", "B", 1, false, "2"));
        TestRunner.Eq("editor builtin disconnect", "0,1",
            GnrcInputs.Set("builtin", "M201_R,1", "A", 0, false, ""));
        TestRunner.Eq("editor builtin invert", "@M,1",
            GnrcInputs.Set("builtin", "0,1", "A", 0, false, "@M"));

        // MOVE: единственный вход IN.
        TestRunner.Eq("editor builtin MOVE", "X",
            GnrcInputs.Set("builtin", "", "IN", 0, false, "X"));

        // AND/OR/NUMBITS: переменное число входов, имя порта — буква.
        TestRunner.Eq("editor variable add C", "A,B,1",
            GnrcInputs.Set("builtin", "A,B", "C", -1, true, "1"));
        TestRunner.Eq("editor variable A", "X,B",
            GnrcInputs.Set("builtin", "A,B", "A", -1, true, "X"));

        // Шаблон: замена, добавление и удаление ключа.
        TestRunner.Eq("editor named replace", "IN=X,PT=2",
            GnrcInputs.Set("template", "IN=A,PT=2", "IN", -1, false, "X"));
        TestRunner.Eq("editor named add", "IN=A,PT=2,Q=Z",
            GnrcInputs.Set("template", "IN=A,PT=2", "Q", -1, false, "Z"));
        TestRunner.Eq("editor named remove", "PT=2",
            GnrcInputs.Set("template", "IN=A,PT=2", "IN", -1, false, ""));
        TestRunner.Eq("editor named remove missing", "PT=2",
            GnrcInputs.Set("template", "PT=2", "X", -1, false, ""));
    }
}
