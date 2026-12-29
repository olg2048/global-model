using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace GnrcStudio
{
    // Постоянная ширина столбцов таблицы КТ: хранится рядом с проектом
    // в файле <проект>.tests.widths.txt (одна строка, ширины через TAB).
    public static class TestsLayout
    {
        public const double MinWidth = 40;
        public const double MaxWidth = 4000;

        public static readonly double[] DefaultWidths = new double[]
        {
            62, 140, 230, 280, 200, 70, 180, 32
        };

        public static string WidthsPathFor(string gnrcPath)
        {
            if (string.IsNullOrEmpty(gnrcPath)) return "";
            return Path.ChangeExtension(gnrcPath, ".tests.widths.txt");
        }

        public static double[] Defaults()
        {
            return (double[])DefaultWidths.Clone();
        }

        public static double[] Load(string gnrcPath)
        {
            string path = WidthsPathFor(gnrcPath);
            if (path.Length == 0 || !File.Exists(path)) return Defaults();
            try
            {
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return Defaults();
            }
        }

        public static void Save(string gnrcPath, double[] widths)
        {
            string path = WidthsPathFor(gnrcPath);
            if (path.Length == 0) return;
            File.WriteAllText(path, Format(widths), new UTF8Encoding(false));
        }

        public static double[] Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return Defaults();
            string[] parts = text.Trim().Split(new char[] { '\t', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != DefaultWidths.Length) return Defaults();
            double[] result = new double[DefaultWidths.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                double value;
                if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    return Defaults();
                double min = i == DefaultWidths.Length - 1 ? 20 : MinWidth;
                if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > MaxWidth)
                    return Defaults();
                result[i] = value;
            }
            return result;
        }

        public static string Format(double[] widths)
        {
            if (widths == null || widths.Length != DefaultWidths.Length)
                widths = DefaultWidths;
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < widths.Length; i++)
            {
                if (i > 0) b.Append('\t');
                double value = widths[i];
                if (double.IsNaN(value) || double.IsInfinity(value)) value = DefaultWidths[i];
                double min = i == widths.Length - 1 ? 20 : MinWidth;
                if (value < min) value = min;
                if (value > MaxWidth) value = MaxWidth;
                b.Append(value.ToString("0.##", CultureInfo.InvariantCulture));
            }
            b.AppendLine();
            return b.ToString();
        }
    }
}
