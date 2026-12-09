using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GnrcStudio
{
    // Полотно FB-диаграммы: полосы листов, блоки, порты, связи.
    // Рисуется в мировых координатах, масштаб и панорама — матрицей.
    public class DiagramView : FrameworkElement
    {
        const double NodeWidth = 300;
        const double XGap = 48;
        const double YGap = 24;
        const double Top = 60;
        const double Left = 40;
        const double BandLabelWidth = 120;
        const double BandGap = 48;
        const int MaxPerRow = 6;

        class NodeBox
        {
            public GnrcNode Node;
            public Rect Rect;
            public Dictionary<string, Point> InPin = new Dictionary<string, Point>(StringComparer.Ordinal);
            public Dictionary<string, Point> OutPin = new Dictionary<string, Point>(StringComparer.Ordinal);
        }

        class BandBox
        {
            public string Key;
            public Rect Rect;
            public string Label;
        }

        static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF8));
        static readonly Brush BandFill = new SolidColorBrush(Color.FromRgb(0xEC, 0xF1, 0xF6));
        static readonly Brush BandBorder = new SolidColorBrush(Color.FromRgb(0xD3, 0xDC, 0xE6));
        static readonly Brush BandText = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));
        static readonly Brush CardFill = Brushes.White;
        static readonly Brush CardBorder = new SolidColorBrush(Color.FromRgb(0xC7, 0xD0, 0xDB));
        static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x6B, 0x77, 0x85));
        static readonly Brush Dark = new SolidColorBrush(Color.FromRgb(0x26, 0x32, 0x38));
        static readonly Brush InputBrush = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0));
        static readonly Brush OutputBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
        static readonly Brush SelectBrush = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0));
        static readonly Brush EdgeBrush = new SolidColorBrush(Color.FromRgb(0x7F, 0x8C, 0x9D));
        static readonly Brush EdgeMultiple = new SolidColorBrush(Color.FromRgb(0xE6, 0x7E, 0x22));
        static readonly Brush EdgeInverted = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
        static readonly Brush EdgeSelected = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0));
        static readonly Brush BuiltinHeader = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64));
        static readonly Brush PhysicalHeader = new SolidColorBrush(Color.FromRgb(0x00, 0x69, 0x5C));
        static readonly Brush TemplateHeader = new SolidColorBrush(Color.FromRgb(0x5E, 0x35, 0xB1));
        static readonly Brush UnknownHeader = new SolidColorBrush(Color.FromRgb(0x54, 0x6E, 0x7A));

        readonly List<NodeBox> boxes = new List<NodeBox>();
        readonly List<BandBox> bands = new List<BandBox>();
        readonly Dictionary<string, NodeBox> boxById = new Dictionary<string, NodeBox>(StringComparer.Ordinal);
        readonly Dictionary<GnrcEdge, Geometry> edgeGeometry = new Dictionary<GnrcEdge, Geometry>();

        GnrcDocument doc;
        double zoom = 1;
        Point pan;
        Rect bounds = Rect.Empty;
        string sheetFilter = "";

        NodeBox pendingBox;
        string pendingPort = "";
        string pendingSignal = "";
        Point mouseWorld;

        bool panning;
        Point panStart;
        Point panOrigin;

        bool dragging;
        bool dragMoved;
        NodeBox dragBox;
        Point dragStartScreen;

        GnrcNode selectedNode;
        string selectedPort = "";
        GnrcEdge selectedEdge;

        public event Action<GnrcNode, string> SelectionChanged;
        public event Action<string, string, string> InputChanged;
        public event Action<GnrcEdge> EdgePicked;
        public event Action<string> StatusChanged;
        public event Action<string, string, int> BlockMoveRequested;

        public DiagramView()
        {
            ClipToBounds = true;
            Focusable = true;
            Cursor = Cursors.Arrow;
        }

        public GnrcDocument Document
        {
            get { return doc; }
        }

        public GnrcNode SelectedNode
        {
            get { return selectedNode; }
        }

        public string SelectedPort
        {
            get { return selectedPort; }
        }

        public GnrcEdge SelectedEdge
        {
            get { return selectedEdge; }
        }

        public string SheetFilter
        {
            get { return sheetFilter; }
        }

        public void SetSheetFilter(string sheet)
        {
            sheetFilter = sheet == null ? "" : sheet;
            if (selectedNode != null && sheetFilter.Length > 0 && selectedNode.Sheet != sheetFilter)
                ClearSelection();
            Relayout(false);
        }

        public void SetDocument(GnrcDocument document, bool fit)
        {
            string coord = selectedNode != null ? selectedNode.Coord : "";
            string port = selectedPort;
            doc = document;
            Relayout(fit);
            if (coord.Length > 0 && doc != null)
            {
                GnrcNode n = doc.FindCoord(coord);
                if (n != null) { SelectNode(n, port); return; }
            }
            ClearSelection();
        }

        public void SelectCoord(string coord, string port)
        {
            if (doc == null) return;
            GnrcNode n = doc.FindCoord(coord);
            if (n == null) return;
            SelectNode(n, port);
            CenterOn(n);
        }

        public void SelectId(string id)
        {
            if (doc == null) return;
            GnrcNode n = doc.FindId(id);
            if (n == null) return;
            SelectNode(n, "");
            CenterOn(n);
        }

        public bool FindNext(string query)
        {
            if (doc == null || string.IsNullOrEmpty(query)) return false;
            string q = query.Trim().ToLowerInvariant();
            int start = 0;
            if (selectedNode != null)
            {
                for (int i = 0; i < boxes.Count; i++)
                    if (boxes[i].Node == selectedNode) { start = i + 1; break; }
            }
            for (int k = 0; k < boxes.Count; k++)
            {
                NodeBox b = boxes[(start + k) % boxes.Count];
                if (Matches(b.Node, q))
                {
                    SelectNode(b.Node, "");
                    CenterOn(b.Node);
                    return true;
                }
            }
            return false;
        }

        static bool Matches(GnrcNode n, string q)
        {
            if (Contains(n.Coord, q) || Contains(n.Type, q) || Contains(n.Name, q)) return true;
            foreach (InputPort p in n.Inputs)
                if (Contains(p.Port, q) || Contains(p.Signal, q)) return true;
            foreach (OutputPort p in n.Outputs)
                if (Contains(p.Port, q) || Contains(p.Signal, q)) return true;
            return false;
        }

        static bool Contains(string s, string q)
        {
            return s != null && s.ToLowerInvariant().Contains(q);
        }

        public void Fit()
        {
            if (bounds.IsEmpty) return;
            double vw = ActualWidth > 10 ? ActualWidth : 1200;
            // Схема высокая: вписываем по ширине, иначе 442 блока превращаются в точку.
            double z = (vw - 60) / Math.Max(bounds.Width, 1);
            zoom = Math.Max(0.25, Math.Min(1.0, z));
            pan = new Point(30 - bounds.X * zoom, 30 - bounds.Y * zoom);
            InvalidateVisual();
        }

        public void ZoomIn() { ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), 1.2); }
        public void ZoomOut() { ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), 1 / 1.2); }

        void ZoomAt(Point screen, double factor)
        {
            Point before = ToWorld(screen);
            zoom = Math.Max(0.08, Math.Min(3.0, zoom * factor));
            pan = new Point(screen.X - before.X * zoom, screen.Y - before.Y * zoom);
            InvalidateVisual();
        }

        void CenterOn(GnrcNode node)
        {
            NodeBox b;
            if (!boxById.TryGetValue(node.Id, out b)) return;
            pan = new Point(ActualWidth / 2 - (b.Rect.X + b.Rect.Width / 2) * zoom,
                            ActualHeight / 2 - (b.Rect.Y + b.Rect.Height / 2) * zoom);
            InvalidateVisual();
        }

        Point ToWorld(Point p)
        {
            return new Point((p.X - pan.X) / zoom, (p.Y - pan.Y) / zoom);
        }

        void Relayout(bool fit)
        {
            boxes.Clear();
            bands.Clear();
            boxById.Clear();
            edgeGeometry.Clear();
            pendingBox = null;
            pendingPort = "";
            pendingSignal = "";

            if (doc == null)
            {
                bounds = Rect.Empty;
                InvalidateVisual();
                return;
            }

            SortedDictionary<int, List<GnrcNode>> groups = new SortedDictionary<int, List<GnrcNode>>();
            foreach (GnrcNode n in doc.AllNodes)
            {
                if (sheetFilter.Length > 0 && n.Sheet != sheetFilter) continue;
                int sheet = SheetNumber(n);
                List<GnrcNode> list;
                if (!groups.TryGetValue(sheet, out list)) { list = new List<GnrcNode>(); groups[sheet] = list; }
                list.Add(n);
            }
            // Пустой лист тоже должен быть виден: он есть в списке листов проекта.
            if (sheetFilter.Length > 0)
            {
                int only = SheetKey(sheetFilter);
                if (!groups.ContainsKey(only)) groups[only] = new List<GnrcNode>();
            }
            else if (doc.Sheets != null)
            {
                foreach (SheetInfo info in doc.Sheets.Items)
                {
                    int key = SheetKey(info.Number);
                    if (!groups.ContainsKey(key)) groups[key] = new List<GnrcNode>();
                }
            }

            double cursorY = Top;
            bounds = Rect.Empty;
            foreach (KeyValuePair<int, List<GnrcNode>> group in groups)
            {
                List<GnrcNode> nodes = group.Value;
                nodes.Sort(CompareNodes);

                double bandTop = cursorY;
                double rowTop = bandTop;
                double rowHeight = 0;
                double x = Left + BandLabelWidth;
                double maxRight = x;

                for (int i = 0; i < nodes.Count; i++)
                {
                    if (i > 0 && i % MaxPerRow == 0)
                    {
                        rowTop += rowHeight + YGap;
                        rowHeight = 0;
                        x = Left + BandLabelWidth;
                    }
                    GnrcNode n = nodes[i];
                    double h = NodeHeight(n);
                    NodeBox box = new NodeBox();
                    box.Node = n;
                    box.Rect = new Rect(x, rowTop, NodeWidth, h);
                    boxes.Add(box);
                    boxById[n.Id] = box;
                    x += NodeWidth + XGap;
                    if (h > rowHeight) rowHeight = h;
                    if (x - XGap > maxRight) maxRight = x - XGap;
                }

                double bandBottom = rowTop + rowHeight;
                BandBox band = new BandBox();
                band.Key = group.Key.ToString("00", CultureInfo.InvariantCulture);
                string sheetName = doc.SheetName(band.Key);
                if (sheetName.Length == 0) sheetName = "Лист " + band.Key;
                band.Label = sheetName + " · " + nodes.Count.ToString(CultureInfo.InvariantCulture) + " бл.";
                band.Rect = new Rect(Left - 20, bandTop - 34,
                    Math.Max(maxRight - Left + 40, 320), Math.Max(bandBottom - bandTop + 52, 80));
                bands.Add(band);
                bounds.Union(band.Rect);
                cursorY = bandBottom + BandGap;
            }

            foreach (NodeBox box in boxes)
            {
                int meta = MetaLines(box.Node).Count;
                double pinTop = 34 + meta * 14 + 9;
                for (int i = 0; i < box.Node.Inputs.Count; i++)
                    box.InPin[box.Node.Inputs[i].Port] = new Point(box.Rect.Left, box.Rect.Top + pinTop + i * 18);
                for (int i = 0; i < box.Node.Outputs.Count; i++)
                    box.OutPin[box.Node.Outputs[i].Port] = new Point(box.Rect.Right, box.Rect.Top + pinTop + i * 18);
                bounds.Union(box.Rect);
            }

            if (bounds.IsEmpty) bounds = new Rect(0, 0, 100, 100);
            if (fit) Fit();
            InvalidateVisual();
        }

        static int SheetNumber(GnrcNode n)
        {
            return SheetKey(n.Sheet);
        }

        static int SheetKey(string sheet)
        {
            int value;
            if (int.TryParse(sheet, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            return 999;
        }

        static int CompareNodes(GnrcNode a, GnrcNode b)
        {
            int ba, bb;
            int.TryParse(a.Block, NumberStyles.Integer, CultureInfo.InvariantCulture, out ba);
            int.TryParse(b.Block, NumberStyles.Integer, CultureInfo.InvariantCulture, out bb);
            if (ba != bb) return ba.CompareTo(bb);
            int c = string.Compare(a.Coord, b.Coord, StringComparison.Ordinal);
            if (c != 0) return c;
            return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
        }

        static List<string> MetaLines(GnrcNode n)
        {
            List<string> lines = new List<string>();
            if (!n.Enabled) lines.Add("ВЫКЛЮЧЕН (нет +)");
            foreach (NameValue p in n.Params)
                lines.Add("P: " + p.Name + (p.Value.Length > 0 ? "=" + p.Value : ""));
            if (n.State.Count > 4)
                lines.Add("S: " + n.State[0].Name + "…" + n.State[n.State.Count - 1].Name);
            else
                foreach (NameValue s in n.State)
                    lines.Add("S: " + s.Name + (s.Value.Length > 0 ? "=" + s.Value : ""));
            return lines;
        }

        static double NodeHeight(GnrcNode n)
        {
            int pins = Math.Max(Math.Max(n.Inputs.Count, n.Outputs.Count), 1);
            return 34 + MetaLines(n).Count * 14 + pins * 18 + 14;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(Bg, null, new Rect(0, 0, Math.Max(ActualWidth, 1), Math.Max(ActualHeight, 1)));
            if (doc == null)
            {
                FormattedText empty = Text("Откройте GNRC.xlsx: Файл → Открыть", 14, Muted, false, 0, TextAlignment.Left);
                dc.DrawText(empty, new Point(24, 24));
                return;
            }

            dc.PushClip(new RectangleGeometry(new Rect(0, 0, Math.Max(ActualWidth, 1), Math.Max(ActualHeight, 1))));
            dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom, pan.X, pan.Y));
            DrawBands(dc);
            DrawEdges(dc);
            DrawPending(dc);
            DrawNodes(dc);
            DrawDragGhost(dc);
            dc.Pop();
            dc.Pop();
        }

        void DrawBands(DrawingContext dc)
        {
            Pen pen = new Pen(BandBorder, 1);
            foreach (BandBox b in bands)
            {
                dc.DrawRoundedRectangle(BandFill, pen, b.Rect, 8, 8);
                FormattedText label = Text(b.Label, 11, BandText, true, b.Rect.Width - 16, TextAlignment.Left);
                dc.DrawText(label, new Point(b.Rect.X + 10, b.Rect.Y + 8));
            }
        }

        void DrawEdges(DrawingContext dc)
        {
            edgeGeometry.Clear();
            foreach (GnrcEdge e in doc.Edges)
            {
                Geometry g = BuildEdge(e);
                if (g == null) continue;
                edgeGeometry[e] = g;
                Brush brush = e.Multiple ? EdgeMultiple : (e.Inverted ? EdgeInverted : EdgeBrush);
                double width = e.Multiple ? 1.8 : 1.2;
                if (e == selectedEdge) { brush = EdgeSelected; width = 2.6; }
                Pen pen = new Pen(brush, width);
                if (e.Inverted) pen.DashStyle = DashStyles.Dash;
                dc.DrawGeometry(null, pen, g);
            }
        }

        Geometry BuildEdge(GnrcEdge e)
        {
            NodeBox a, b;
            if (!boxById.TryGetValue(e.From, out a)) return null;
            if (!boxById.TryGetValue(e.To, out b)) return null;
            Point from, to;
            if (!a.OutPin.TryGetValue(e.FromPort, out from)) return null;
            if (!b.InPin.TryGetValue(e.ToPort, out to)) return null;

            double dx = Math.Max(40, Math.Abs(to.X - from.X) * 0.5);
            PathFigure fig = new PathFigure();
            fig.StartPoint = from;
            fig.Segments.Add(new BezierSegment(new Point(from.X + dx, from.Y), new Point(to.X - dx, to.Y), to, true));
            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(fig);
            geo.Freeze();
            return geo;
        }

        void DrawPending(DrawingContext dc)
        {
            if (pendingBox == null) return;
            Point from;
            if (!pendingBox.OutPin.TryGetValue(pendingPort, out from)) return;
            Pen pen = new Pen(SelectBrush, 1.8);
            pen.DashStyle = DashStyles.Dash;
            double dx = Math.Max(40, Math.Abs(mouseWorld.X - from.X) * 0.5);
            PathFigure fig = new PathFigure();
            fig.StartPoint = from;
            fig.Segments.Add(new BezierSegment(new Point(from.X + dx, from.Y),
                new Point(mouseWorld.X - dx, mouseWorld.Y), mouseWorld, true));
            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(fig);
            dc.DrawGeometry(null, pen, geo);
            dc.DrawEllipse(SelectBrush, null, mouseWorld, 4, 4);
        }

        void DrawNodes(DrawingContext dc)
        {
            foreach (NodeBox box in boxes)
            {
                GnrcNode n = box.Node;
                Rect r = box.Rect;
                dc.DrawRoundedRectangle(CardFill, new Pen(CardBorder, 1), r, 7, 7);

                Brush header = HeaderBrush(n);
                dc.DrawRoundedRectangle(header, null, new Rect(r.X, r.Y, r.Width, 34), 7, 7);
                dc.DrawRectangle(header, null, new Rect(r.X, r.Y + 24, r.Width, 10));

                dc.DrawText(Text(n.Type, 12, Brushes.White, true, r.Width - 100, TextAlignment.Left),
                    new Point(r.X + 9, r.Y + 9));
                dc.DrawText(Text(n.Coord, 10, Brushes.White, false, 90, TextAlignment.Right),
                    new Point(r.X + r.Width - 99, r.Y + 11));

                List<string> meta = MetaLines(n);
                for (int i = 0; i < meta.Count; i++)
                    dc.DrawText(Text(meta[i], 9.5, Muted, false, r.Width - 18, TextAlignment.Left),
                        new Point(r.X + 9, r.Y + 39 + i * 14));

                for (int i = 0; i < n.Inputs.Count; i++)
                {
                    InputPort p = n.Inputs[i];
                    Point pin;
                    if (!box.InPin.TryGetValue(p.Port, out pin)) continue;
                    dc.DrawEllipse(InputBrush, new Pen(Brushes.White, 1), pin, 4.5, 4.5);
                    if (selectedNode == n && selectedPort == p.Port)
                        dc.DrawEllipse(null, new Pen(SelectBrush, 2), pin, 7.5, 7.5);
                    dc.DrawText(Text(p.Port, 9.5, Dark, true, 46, TextAlignment.Left),
                        new Point(pin.X + 8, pin.Y - 7));
                    string sig = p.EffectiveText;
                    if (sig.Length == 0) sig = "—";
                    dc.DrawText(Text(sig, 9, p.HasValue ? InputBrush : Muted, p.HasValue, 72, TextAlignment.Left),
                        new Point(pin.X + 55, pin.Y - 7));
                }

                for (int i = 0; i < n.Outputs.Count; i++)
                {
                    OutputPort p = n.Outputs[i];
                    Point pin;
                    if (!box.OutPin.TryGetValue(p.Port, out pin)) continue;
                    dc.DrawEllipse(OutputBrush, new Pen(Brushes.White, 1), pin, 4.5, 4.5);
                    dc.DrawText(Text(p.Port, 9.5, Dark, true, 46, TextAlignment.Right),
                        new Point(pin.X - 54, pin.Y - 7));
                    dc.DrawText(Text(p.Signal, 9, Muted, false, 88, TextAlignment.Right),
                        new Point(pin.X - 144, pin.Y - 7));
                }

                if (selectedNode == n)
                    dc.DrawRoundedRectangle(null, new Pen(SelectBrush, 2.5), r, 7, 7);
            }
        }

        void DrawDragGhost(DrawingContext dc)
        {
            if (!dragging || !dragMoved || dragBox == null) return;
            double h = dragBox.Rect.Height;
            Rect r = new Rect(mouseWorld.X - NodeWidth / 2, mouseWorld.Y - 18, NodeWidth, h);
            Brush fill = new SolidColorBrush(Color.FromArgb(55, 0x15, 0x65, 0xC0));
            Pen pen = new Pen(SelectBrush, 2);
            pen.DashStyle = DashStyles.Dash;
            dc.DrawRoundedRectangle(fill, pen, r, 7, 7);
            BandBox target = BandAt(mouseWorld);
            string text = dragBox.Node.Coord + " → " + (target == null ? "лист?" : target.Label);
            dc.DrawText(Text(text, 11, SelectBrush, true, NodeWidth - 16, TextAlignment.Left),
                new Point(r.X + 8, r.Y + 8));
        }

        BandBox BandAt(Point world)
        {
            foreach (BandBox band in bands)
                if (band.Rect.Contains(world)) return band;
            return null;
        }

        static Brush HeaderBrush(GnrcNode n)
        {
            if (!n.Enabled) return Muted;
            if (n.Type == "PRESS_DYN" || n.Type == "LOCKED" || n.Type == "FOLLOW") return PhysicalHeader;
            switch (n.Type)
            {
                case "EQ": case "SUB": case "DIV": case "ADD": case "MUL": case "MOVE":
                case "LT": case "LE": case "GE": case "AND": case "OR": case "NUMBITS":
                    return BuiltinHeader;
                default:
                    return n.Info.Kind == "template" ? TemplateHeader : UnknownHeader;
            }
        }

        FormattedText Text(string value, double size, Brush brush, bool bold, double maxWidth, TextAlignment align)
        {
            Typeface typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            FormattedText ft = new FormattedText(value == null ? "" : value,
                CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush);
            if (maxWidth > 1)
            {
                ft.MaxTextWidth = maxWidth;
                ft.Trimming = TextTrimming.CharacterEllipsis;
            }
            ft.TextAlignment = align;
            return ft;
        }

        bool HitPin(Point world, out NodeBox box, out string port, out bool output)
        {
            double threshold = 9 / Math.Max(zoom, 0.1);
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                NodeBox b = boxes[i];
                foreach (KeyValuePair<string, Point> kv in b.OutPin)
                {
                    if (Distance(world, kv.Value) <= threshold)
                    {
                        box = b; port = kv.Key; output = true; return true;
                    }
                }
                foreach (KeyValuePair<string, Point> kv in b.InPin)
                {
                    if (Distance(world, kv.Value) <= threshold)
                    {
                        box = b; port = kv.Key; output = false; return true;
                    }
                }
            }
            box = null; port = ""; output = false;
            return false;
        }

        bool HitNode(Point world, out NodeBox box)
        {
            for (int i = boxes.Count - 1; i >= 0; i--)
                if (boxes[i].Rect.Contains(world)) { box = boxes[i]; return true; }
            box = null;
            return false;
        }

        GnrcEdge HitEdge(Point world)
        {
            Pen pen = new Pen(Brushes.Black, 7 / Math.Max(zoom, 0.1));
            foreach (KeyValuePair<GnrcEdge, Geometry> kv in edgeGeometry)
                if (kv.Value.StrokeContains(pen, world)) return kv.Key;
            return null;
        }

        static double Distance(Point a, Point b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        void SelectNode(GnrcNode node, string port)
        {
            selectedNode = node;
            selectedPort = port == null ? "" : port;
            selectedEdge = null;
            if (SelectionChanged != null) SelectionChanged(selectedNode, selectedPort);
            InvalidateVisual();
        }

        void SelectEdge(GnrcEdge edge)
        {
            selectedNode = null;
            selectedPort = "";
            selectedEdge = edge;
            if (SelectionChanged != null) SelectionChanged(null, null);
            if (EdgePicked != null) EdgePicked(edge);
            InvalidateVisual();
        }

        void ClearSelection()
        {
            selectedNode = null;
            selectedPort = "";
            selectedEdge = null;
            if (SelectionChanged != null) SelectionChanged(null, null);
            InvalidateVisual();
        }

        void StartPending(NodeBox box, string port)
        {
            pendingBox = box;
            pendingPort = port;
            OutputPort p = box.Node.FindOutput(port);
            pendingSignal = p == null ? box.Node.Coord + "_" + port : p.Signal;
            if (StatusChanged != null) StatusChanged("Ведите связь от " + box.Node.Coord + "." + port + " ко входу");
            InvalidateVisual();
        }

        void ClearPending()
        {
            if (pendingBox == null) return;
            pendingBox = null;
            pendingPort = "";
            pendingSignal = "";
            if (StatusChanged != null) StatusChanged("");
            InvalidateVisual();
        }

        void FinishPending(NodeBox target, string port)
        {
            InputPort input = target.Node.FindInput(port);
            if (input == null) return;
            string value = input.Inverted ? "@" + pendingSignal : pendingSignal;
            string coord = target.Node.Coord;
            ClearPending();
            if (InputChanged != null) InputChanged(coord, port, value);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            Point world = ToWorld(e.GetPosition(this));
            NodeBox box;
            string port;
            bool output;
            if (HitPin(world, out box, out port, out output))
            {
                if (output) StartPending(box, port);
                else if (pendingBox != null) FinishPending(box, port);
                else SelectNode(box.Node, port);
                e.Handled = true;
                return;
            }
            if (HitNode(world, out box))
            {
                SelectNode(box.Node, "");
                dragging = true;
                dragMoved = false;
                dragBox = box;
                dragStartScreen = e.GetPosition(this);
                CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
                return;
            }
            GnrcEdge edge = HitEdge(world);
            if (edge != null)
            {
                SelectEdge(edge);
                e.Handled = true;
                return;
            }
            ClearPending();
            ClearSelection();
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            Point world = ToWorld(e.GetPosition(this));
            if (dragging)
            {
                bool moved = dragMoved;
                NodeBox box = dragBox;
                int drop = -1;
                BandBox dropBand = null;
                if (moved && box != null)
                {
                    dropBand = BandAt(world);
                    if (dropBand != null) drop = DropIndex(dropBand, world);
                }
                dragging = false;
                dragMoved = false;
                dragBox = null;
                ReleaseMouseCapture();
                Cursor = Cursors.Arrow;
                if (moved && box != null && BlockMoveRequested != null)
                {
                    if (dropBand != null)
                        BlockMoveRequested(box.Node.Coord, dropBand.Key, drop);
                    else if (StatusChanged != null)
                        StatusChanged("Отпустите блок над листом FB-диаграммы");
                }
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            if (pendingBox == null) return;
            NodeBox target;
            string port;
            bool output;
            if (HitPin(world, out target, out port, out output) && !output)
            {
                FinishPending(target, port);
                e.Handled = true;
            }
        }

        int DropIndex(BandBox band, Point world)
        {
            int index = 0;
            int count = 0;
            double best = double.MaxValue;
            foreach (NodeBox box in boxes)
            {
                if (box.Node.Sheet != band.Key) continue;
                if (box == dragBox) continue;
                double cx = box.Rect.X + box.Rect.Width / 2;
                double cy = box.Rect.Y + box.Rect.Height / 2;
                double dx = world.X - cx;
                double dy = world.Y - cy;
                double distance = dx * dx + dy * dy;
                if (distance < best)
                {
                    best = distance;
                    index = world.X < cx ? count : count + 1;
                }
                count++;
            }
            return index;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point screen = e.GetPosition(this);
            if (panning)
            {
                pan = new Point(panOrigin.X + screen.X - panStart.X, panOrigin.Y + screen.Y - panStart.Y);
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            if (dragging)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    dragging = false;
                    dragMoved = false;
                    dragBox = null;
                    ReleaseMouseCapture();
                    Cursor = Cursors.Arrow;
                    InvalidateVisual();
                    return;
                }
                if (!dragMoved)
                {
                    double dx = screen.X - dragStartScreen.X;
                    double dy = screen.Y - dragStartScreen.Y;
                    if (dx * dx + dy * dy > 16) dragMoved = true;
                }
                mouseWorld = ToWorld(screen);
                Cursor = Cursors.SizeAll;
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            mouseWorld = ToWorld(screen);
            if (pendingBox != null) InvalidateVisual();

            NodeBox box;
            string port;
            bool output;
            if (HitPin(mouseWorld, out box, out port, out output)) Cursor = Cursors.Hand;
            else if (HitNode(mouseWorld, out box)) Cursor = Cursors.SizeAll;
            else Cursor = Cursors.Arrow;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.ChangedButton == MouseButton.Middle)
            {
                panning = true;
                panStart = e.GetPosition(this);
                panOrigin = pan;
                CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
            }
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.ChangedButton == MouseButton.Middle && panning)
            {
                panning = false;
                ReleaseMouseCapture();
                Cursor = Cursors.Arrow;
                e.Handled = true;
            }
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonDown(e);
            panning = true;
            panStart = e.GetPosition(this);
            panOrigin = pan;
            CaptureMouse();
            Cursor = Cursors.SizeAll;
            e.Handled = true;
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonUp(e);
            if (panning)
            {
                panning = false;
                ReleaseMouseCapture();
                Cursor = Cursors.Arrow;
                e.Handled = true;
            }
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            ZoomAt(e.GetPosition(this), e.Delta > 0 ? 1.15 : 1 / 1.15);
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Escape)
            {
                ClearPending();
                ClearSelection();
                e.Handled = true;
            }
            else if (e.Key == Key.Delete && selectedEdge != null)
            {
                GnrcEdge edge = selectedEdge;
                ClearSelection();
                if (InputChanged != null) InputChanged(edge.To, edge.ToPort, "");
                e.Handled = true;
            }
        }
    }
}
