using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GnrcStudio
{
    // Раскладка устройств АСУСИМ на листах FBD: <проект>.asusim.layout.txt.
    // Это только слой визуализации GMC; в GNRC.xlsx и в АСУСИМ не записывается.
    public class AsusimDeviceLayout
    {
        public class Item
        {
            public string Sheet = "";
            public string Instance = "";
            public double X;
            public double Y;
        }

        public string FilePath = "";
        readonly Dictionary<string, Item> items = new Dictionary<string, Item>(StringComparer.Ordinal);

        public static string PathFor(string gnrcPath)
        {
            if (string.IsNullOrEmpty(gnrcPath)) return "";
            return Path.ChangeExtension(gnrcPath, ".asusim.layout.txt");
        }

        public static AsusimDeviceLayout Load(string gnrcPath)
        {
            AsusimDeviceLayout layout = new AsusimDeviceLayout();
            layout.FilePath = PathFor(gnrcPath);
            if (layout.FilePath.Length == 0 || !File.Exists(layout.FilePath)) return layout;
            try
            {
                foreach (string raw in File.ReadAllLines(layout.FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 4) continue;
                    double x, y;
                    if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                    if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                    Item item = new Item();
                    item.Sheet = parts[0];
                    item.Instance = parts[1];
                    item.X = x;
                    item.Y = y;
                    layout.items[Key(item.Sheet, item.Instance)] = item;
                }
            }
            catch
            {
            }
            return layout;
        }

        static string Key(string sheet, string instance)
        {
            return (sheet ?? "") + "|" + (instance ?? "");
        }

        public bool TryGet(string sheet, string instance, out double x, out double y)
        {
            Item item;
            if (items.TryGetValue(Key(sheet, instance), out item))
            {
                x = item.X;
                y = item.Y;
                return true;
            }
            x = 0;
            y = 0;
            return false;
        }

        public void Set(string sheet, string instance, double x, double y)
        {
            Item item = new Item();
            item.Sheet = sheet ?? "";
            item.Instance = instance ?? "";
            item.X = x;
            item.Y = y;
            items[Key(item.Sheet, item.Instance)] = item;
        }

        public void Save()
        {
            if (FilePath.Length == 0) return;
            List<Item> list = new List<Item>(items.Values);
            list.Sort(delegate(Item left, Item right)
            {
                int c = string.Compare(left.Sheet, right.Sheet, StringComparison.Ordinal);
                if (c != 0) return c;
                return string.Compare(left.Instance, right.Instance, StringComparison.Ordinal);
            });
            StringBuilder b = new StringBuilder();
            b.AppendLine("# GlobalModelConfigurator: раскладка устройств АСУСИМ на листах FBD (лист, экземпляр, X, Y).");
            foreach (Item item in list)
            {
                b.Append(item.Sheet).Append('\t')
                    .Append(item.Instance).Append('\t')
                    .Append(item.X.ToString("0.##", CultureInfo.InvariantCulture)).Append('\t')
                    .AppendLine(item.Y.ToString("0.##", CultureInfo.InvariantCulture));
            }
            File.WriteAllText(FilePath, b.ToString(), new UTF8Encoding(true));
        }
    }
}
