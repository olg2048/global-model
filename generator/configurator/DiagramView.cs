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
        const double Top = 60;
        const double Left = 40;
        const double BandLabelWidth = 120;
        const double BandGap = 48;
        const double DeviceWidth = 240;
        const double DeviceHeaderHeight = 34;
        const double DeviceRowHeight = 18;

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
            public double ContentX;   // мировые координаты левого верхнего угла содержимого
            public double ContentY;
        }

        class ContainerRead
        {
            public string NodeId;
            public string Port;
            public bool Inverted;
            public bool Multiple;
        }

        // Контейнер — именованная переменная программы, общая для нескольких
        // листов: блоки пишут в неё и читают из неё. Это не порт блока.
        class ContainerBox
        {
            public string Signal;
            public Rect Rect;
            public Point InPin;
            public Point OutPin;
            public List<KeyValuePair<GnrcNode, string>> Writers = new List<KeyValuePair<GnrcNode, string>>();
            public List<ContainerRead> Reads = new List<ContainerRead>();
            public int WriteCount { get { return Writers.Count; } }
            public int ReadCount { get { return Reads.Count; } }
        }

        class DevicePortRow
        {
            public string Port = "";
            public string Signal = "";
            public bool IsSource;
        }

        class DevicePlan
        {
            public AsusimInstanceInfo Instance;
            public bool Source;
            public bool Target;
            public List<DevicePortRow> Ports = new List<DevicePortRow>();
            public double Height
            {
                get { return DeviceHeaderHeight + Math.Max(1, Ports.Count) * DeviceRowHeight + 10; }
            }
        }

        class DeviceBox
        {
            public AsusimInstanceInfo Instance;
            public string Sheet = "";
            public Rect Rect;
            public double BandLeft;
            public double BandTop;
            public bool OnLeft;
            public List<DevicePortRow> Ports = new List<DevicePortRow>();
            public Dictionary<string, Point> SourcePin = new Dictionary<string, Point>(StringComparer.Ordinal);
            public Dictionary<string, Point> TargetPin = new Dictionary<string, Point>(StringComparer.Ordinal);
        }

        class DeviceLink
        {
            public DeviceBox Device;
            public string Port = "";
            public bool DeviceIsSource;
            public NodeBox Block;
            public string BlockPort = "";
            public string Signal = "";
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
        static readonly Brush ContainerFill = new SolidColorBrush(Color.FromRgb(0xFF, 0xF8, 0xE1));
        static readonly Brush ContainerBorder = new SolidColorBrush(Color.FromRgb(0xC9, 0xA2, 0x27));
        static readonly Brush ContainerText = new SolidColorBrush(Color.FromRgb(0x6B, 0x52, 0x00));
        static readonly Brush DeviceHeader = new SolidColorBrush(Color.FromRgb(0x00, 0x5A, 0x7A));
        static readonly Brush DeviceBorder = new SolidColorBrush(Color.FromRgb(0x7F, 0xB3, 0xC8));
        static readonly Brush DeviceEdge = new SolidColorBrush(Color.FromRgb(0x2A, 0x7F, 0x9E));

        readonly List<NodeBox> boxes = new List<NodeBox>();
        readonly List<BandBox> bands = new List<BandBox>();
        readonly List<ContainerBox> containers = new List<ContainerBox>();
        readonly Dictionary<string, NodeBox> boxById = new Dictionary<string, NodeBox>(StringComparer.Ordinal);
        readonly Dictionary<string, ContainerBox> containerBySignal = new Dictionary<string, ContainerBox>(StringComparer.Ordinal);
        readonly Dictionary<GnrcEdge, Geometry> edgeGeometry = new Dictionary<GnrcEdge, Geometry>();
        readonly List<DeviceBox> deviceBoxes = new List<DeviceBox>();
        readonly List<DeviceLink> deviceLinks = new List<DeviceLink>();
        readonly Dictionary<int, DeviceBox> deviceById = new Dictionary<int, DeviceBox>();
        Dictionary<string, double> liveValues = new Dictionary<string, double>(StringComparer.Ordinal);
        HashSet<string> liveForced = new HashSet<string>(StringComparer.Ordinal);

        GnrcDocument doc;
        AsusimExport asusimExport;
        AsusimDeviceLayout deviceLayout = new AsusimDeviceLayout();
        double zoom = 1;
        Point pan;
        Rect bounds = Rect.Empty;
        string sheetFilter = "";

        NodeBox pendingBox;
        string pendingPort = "";
        string pendingSignal = "";
        Point mouseWorld;

        bool panning;
        bool panLeft;
        bool handMode;
        bool spaceDown;
        Point panStart;
        Point panOrigin;

        bool dragging;
        bool dragMoved;
        NodeBox dragBox;
        Point dragStartScreen;
        Point dragOffset;

        GnrcNode selectedNode;
        string selectedPort = "";
        GnrcEdge selectedEdge;
        AsusimInstanceInfo selectedDevice;
        string selectedDevicePort = "";

        bool draggingDevice;
        bool dragDeviceMoved;
        DeviceBox dragDevice;
        Point dragDeviceStartScreen;
        Point dragDeviceOffset;

        public event Action<GnrcNode, string> SelectionChanged;
        public event Action<string, string, string> InputChanged;
        public event Action<GnrcEdge> EdgePicked;
        public event Action<string> StatusChanged;
        public event Action<string, int, int> PositionChanged;
        public event Action<Point> RightClicked;
        public event Action<AsusimInstanceInfo, string> DeviceSelected;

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

        public AsusimInstanceInfo SelectedDevice
        {
            get { return selectedDevice; }
        }

        public void SetAsusimExport(AsusimExport export)
        {
            asusimExport = export;
            selectedDevice = null;
            selectedDevicePort = "";
            if (DeviceSelected != null) DeviceSelected(null, null);
            if (doc != null) Relayout(false);
        }

        public bool HandMode
        {
            get { return handMode; }
            set
            {
                handMode = value;
                Cursor = handMode ? Cursors.Hand : Cursors.Arrow;
            }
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
            if (selectedDevice != null)
            {
                selectedDevice = null;
                selectedDevicePort = "";
                if (DeviceSelected != null) DeviceSelected(null, null);
            }
            Relayout(false);
        }

        public void SetDocument(GnrcDocument document, bool fit)
        {
            string coord = selectedNode != null ? selectedNode.Coord : "";
            string port = selectedPort;
            selectedDevice = null;
            selectedDevicePort = "";
            doc = document;
            deviceLayout = AsusimDeviceLayout.Load(doc != null ? doc.GnrcPath : "");
            Relayout(fit);
            if (coord.Length > 0 && doc != null)
            {
                GnrcNode n = doc.FindCoord(coord);
                if (n != null) { SelectNode(n, port); return; }
            }
            ClearSelection();
        }

        public void SetLiveValues(Dictionary<string, double> values, HashSet<string> forced)
        {
            liveValues = values ?? new Dictionary<string, double>(StringComparer.Ordinal);
            liveForced = forced ?? new HashSet<string>(StringComparer.Ordinal);
            InvalidateVisual();
        }

        static string FormatLiveValue(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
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
            containers.Clear();
            boxById.Clear();
            containerBySignal.Clear();
            edgeGeometry.Clear();
            deviceBoxes.Clear();
            deviceLinks.Clear();
            deviceById.Clear();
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

            Dictionary<string, List<ContainerBox>> containersBySheet = BuildContainers();
            AsusimInstanceInfo model = asusimExport != null ? asusimExport.ModelInstanceFor(doc) : null;

            double cursorY = Top;
            bounds = Rect.Empty;
            foreach (KeyValuePair<int, List<GnrcNode>> group in groups)
            {
                List<GnrcNode> nodes = group.Value;
                nodes.Sort(CompareNodes);
                string sheetKey = group.Key.ToString("00", CultureInfo.InvariantCulture);

                List<DevicePlan> plans = asusimExport != null && model != null
                    ? CollectDevicePlans(nodes, model) : new List<DevicePlan>();
                plans.Sort(delegate(DevicePlan a, DevicePlan b)
                {
                    return string.Compare(a.Instance.Name, b.Instance.Name, StringComparison.Ordinal);
                });
                List<DevicePlan> leftPlans = plans.FindAll(delegate(DevicePlan p) { return p.Source; });
                List<DevicePlan> rightPlans = plans.FindAll(delegate(DevicePlan p) { return !p.Source; });

                double bandTop = cursorY;
                double baseOriginX = Left + BandLabelWidth;
                double originX = baseOriginX + (leftPlans.Count > 0 ? DeviceWidth + 40 : 0);
                double maxRight = originX;
                double bandBottom = bandTop;

                foreach (GnrcNode n in nodes)
                {
                    double h = NodeHeight(n);
                    double px = n.HasPosition ? n.PosX : 0;
                    double py = n.HasPosition ? n.PosY : 0;
                    NodeBox box = new NodeBox();
                    box.Node = n;
                    box.Rect = new Rect(originX + px, bandTop + py, NodeWidth, h);
                    boxes.Add(box);
                    boxById[n.Id] = box;
                    if (box.Rect.Right > maxRight) maxRight = box.Rect.Right;
                    if (box.Rect.Bottom > bandBottom) bandBottom = box.Rect.Bottom;
                }

                double bandLeft = Left - 20;
                double leftY = bandTop;
                foreach (DevicePlan plan in leftPlans)
                {
                    double x, y, rx, ry;
                    if (deviceLayout.TryGet(sheetKey, plan.Instance.Name, out rx, out ry))
                    {
                        x = bandLeft + rx;
                        y = bandTop + ry;
                    }
                    else
                    {
                        x = baseOriginX;
                        y = leftY;
                        leftY += plan.Height + 16;
                    }
                    DeviceBox db = MakeDeviceBox(plan, sheetKey, bandLeft, bandTop, true, x, y);
                    deviceBoxes.Add(db);
                    deviceById[plan.Instance.Id] = db;
                    if (db.Rect.Right > maxRight) maxRight = db.Rect.Right;
                    if (db.Rect.Bottom > bandBottom) bandBottom = db.Rect.Bottom;
                }

                double rightX = maxRight + 48;
                double rightY = bandTop;
                double rightBottom = bandTop;
                foreach (DevicePlan plan in rightPlans)
                {
                    double x, y, rx, ry;
                    if (deviceLayout.TryGet(sheetKey, plan.Instance.Name, out rx, out ry))
                    {
                        x = bandLeft + rx;
                        y = bandTop + ry;
                    }
                    else
                    {
                        x = rightX;
                        y = rightY;
                        rightY += plan.Height + 16;
                    }
                    DeviceBox db = MakeDeviceBox(plan, sheetKey, bandLeft, bandTop, false, x, y);
                    deviceBoxes.Add(db);
                    deviceById[plan.Instance.Id] = db;
                    if (db.Rect.Right > maxRight) maxRight = db.Rect.Right;
                    if (db.Rect.Bottom > bandBottom) bandBottom = db.Rect.Bottom;
                    if (db.Rect.Bottom + 16 > rightBottom) rightBottom = db.Rect.Bottom + 16;
                }

                List<ContainerBox> sheetContainers;
                if (containersBySheet.TryGetValue(sheetKey, out sheetContainers) && sheetContainers.Count > 0)
                {
                    double cx = maxRight + 48;
                    double cy = rightPlans.Count > 0 ? rightBottom + 8 : bandTop;
                    foreach (ContainerBox cb in sheetContainers)
                    {
                        cb.Rect = new Rect(cx, cy, 240, 52);
                        cb.InPin = new Point(cx, cy + 26);
                        cb.OutPin = new Point(cx + 240, cy + 26);
                        containers.Add(cb);
                        containerBySignal[cb.Signal] = cb;
                        cy += 52 + 16;
                    }
                    if (cx + 240 > maxRight) maxRight = cx + 240;
                    if (cy - 16 > bandBottom) bandBottom = cy - 16;
                }

                BandBox band = new BandBox();
                band.Key = sheetKey;
                string sheetName = doc.SheetName(sheetKey);
                if (sheetName.Length == 0) sheetName = "Лист " + sheetKey;
                band.Label = sheetName + " · " + nodes.Count.ToString(CultureInfo.InvariantCulture) + " бл.";
                band.ContentX = originX;
                band.ContentY = bandTop;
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

            BuildDeviceLinks();

            if (bounds.IsEmpty) bounds = new Rect(0, 0, 100, 100);
            if (fit) Fit();
            InvalidateVisual();
        }

        DeviceBox MakeDeviceBox(DevicePlan plan, string sheet, double bandLeft, double bandTop, bool onLeft, double x, double y)
        {
            DeviceBox db = new DeviceBox();
            db.Instance = plan.Instance;
            db.Sheet = sheet;
            db.Rect = new Rect(x, y, DeviceWidth, plan.Height);
            db.BandLeft = bandLeft;
            db.BandTop = bandTop;
            db.OnLeft = onLeft;
            db.Ports.AddRange(plan.Ports);
            return db;
        }

        List<DevicePlan> CollectDevicePlans(List<GnrcNode> nodes, AsusimInstanceInfo model)
        {
            List<DevicePlan> result = new List<DevicePlan>();
            if (asusimExport == null) return result;
            Dictionary<int, DevicePlan> byId = new Dictionary<int, DevicePlan>();
            foreach (GnrcNode node in nodes)
            {
                foreach (InputPort p in node.Inputs)
                {
                    if (p.HasValue || string.IsNullOrEmpty(p.Signal) || p.Signal.IndexOf('-') < 0) continue;
                    string normalized = AsusimExport.NormalizeSignalName(p.Signal);
                    string port;
                    AsusimInstanceInfo inst = asusimExport.FindDeviceSource(normalized, model, out port);
                    if (inst == null) continue;
                    DevicePlan plan = GetDevicePlan(result, byId, inst);
                    plan.Source = true;
                    if (!HasDevicePort(plan, port, true))
                        plan.Ports.Add(new DevicePortRow { Port = port, Signal = normalized, IsSource = true });
                }
                foreach (OutputPort o in node.Outputs)
                {
                    if (o == null || string.IsNullOrEmpty(o.Signal) || o.Signal.IndexOf('-') < 0) continue;
                    string normalized = AsusimExport.NormalizeSignalName(o.Signal);
                    string port;
                    AsusimInstanceInfo inst = asusimExport.FindDeviceTarget(normalized, model, out port);
                    if (inst == null) continue;
                    DevicePlan plan = GetDevicePlan(result, byId, inst);
                    plan.Target = true;
                    if (!HasDevicePort(plan, port, false))
                        plan.Ports.Add(new DevicePortRow { Port = port, Signal = normalized, IsSource = false });
                }
            }
            foreach (DevicePlan plan in result)
            {
                plan.Ports.Sort(delegate(DevicePortRow a, DevicePortRow b)
                {
                    if (a.IsSource != b.IsSource) return a.IsSource ? -1 : 1;
                    return string.Compare(a.Port, b.Port, StringComparison.Ordinal);
                });
            }
            return result;
        }

        static DevicePlan GetDevicePlan(List<DevicePlan> result, Dictionary<int, DevicePlan> byId, AsusimInstanceInfo inst)
        {
            DevicePlan plan;
            if (!byId.TryGetValue(inst.Id, out plan))
            {
                plan = new DevicePlan();
                plan.Instance = inst;
                byId[inst.Id] = plan;
                result.Add(plan);
            }
            return plan;
        }

        static bool HasDevicePort(DevicePlan plan, string port, bool source)
        {
            foreach (DevicePortRow row in plan.Ports)
                if (row.IsSource == source && row.Port == port) return true;
            return false;
        }

        void BuildDeviceLinks()
        {
            if (doc == null || asusimExport == null) return;
            foreach (DeviceBox db in deviceBoxes)
            {
                for (int i = 0; i < db.Ports.Count; i++)
                {
                    DevicePortRow row = db.Ports[i];
                    double pinY = db.Rect.Top + DeviceHeaderHeight + 8 + i * DeviceRowHeight + DeviceRowHeight / 2.0;
                    Point pin = new Point(db.OnLeft ? db.Rect.Right : db.Rect.Left, pinY);
                    if (row.IsSource) db.SourcePin[row.Port] = pin;
                    else db.TargetPin[row.Port] = pin;
                }
            }
            AsusimInstanceInfo model = asusimExport.ModelInstanceFor(doc);
            foreach (GnrcNode node in doc.Nodes)
            {
                NodeBox block;
                if (!boxById.TryGetValue(node.Id, out block)) continue;
                foreach (InputPort p in node.Inputs)
                {
                    if (p.HasValue || string.IsNullOrEmpty(p.Signal) || p.Signal.IndexOf('-') < 0) continue;
                    string normalized = AsusimExport.NormalizeSignalName(p.Signal);
                    string port;
                    AsusimInstanceInfo inst = asusimExport.FindDeviceSource(normalized, model, out port);
                    if (inst == null) continue;
                    DeviceBox db;
                    if (!deviceById.TryGetValue(inst.Id, out db)) continue;
                    Point dpin, bpin;
                    if (!db.SourcePin.TryGetValue(port, out dpin) || !block.InPin.TryGetValue(p.Port, out bpin)) continue;
                    DeviceLink link = new DeviceLink();
                    link.Device = db;
                    link.Port = port;
                    link.DeviceIsSource = true;
                    link.Block = block;
                    link.BlockPort = p.Port;
                    link.Signal = normalized;
                    deviceLinks.Add(link);
                }
                foreach (OutputPort o in node.Outputs)
                {
                    if (o == null || string.IsNullOrEmpty(o.Signal) || o.Signal.IndexOf('-') < 0) continue;
                    string normalized = AsusimExport.NormalizeSignalName(o.Signal);
                    string port;
                    AsusimInstanceInfo inst = asusimExport.FindDeviceTarget(normalized, model, out port);
                    if (inst == null) continue;
                    DeviceBox db;
                    if (!deviceById.TryGetValue(inst.Id, out db)) continue;
                    Point dpin, bpin;
                    if (!db.TargetPin.TryGetValue(port, out dpin) || !block.OutPin.TryGetValue(o.Port, out bpin)) continue;
                    DeviceLink link = new DeviceLink();
                    link.Device = db;
                    link.Port = port;
                    link.DeviceIsSource = false;
                    link.Block = block;
                    link.BlockPort = o.Port;
                    link.Signal = normalized;
                    deviceLinks.Add(link);
                }
            }
        }

        // Контейнер — явно названный сигнал, который пишется и читается
        // на разных листах. Автоимена Cxxxxx — это порты блоков, не контейнеры.
        Dictionary<string, List<ContainerBox>> BuildContainers()
        {
            Dictionary<string, List<ContainerBox>> result = new Dictionary<string, List<ContainerBox>>(StringComparer.Ordinal);
            if (doc == null) return result;

            Dictionary<string, List<GnrcEdge>> bySignal = new Dictionary<string, List<GnrcEdge>>(StringComparer.Ordinal);
            foreach (GnrcEdge e in doc.Edges)
            {
                if (e.FromNode == null || e.ToNode == null) continue;
                List<GnrcEdge> list;
                if (!bySignal.TryGetValue(e.Signal, out list)) { list = new List<GnrcEdge>(); bySignal[e.Signal] = list; }
                list.Add(e);
            }

            foreach (KeyValuePair<string, List<GnrcEdge>> kv in bySignal)
            {
                if (!IsContainerName(kv.Key)) continue;
                List<GnrcEdge> edges = kv.Value;
                List<string> sheets = new List<string>();
                foreach (GnrcEdge e in edges)
                {
                    if (!sheets.Contains(e.FromNode.Sheet)) sheets.Add(e.FromNode.Sheet);
                    if (!sheets.Contains(e.ToNode.Sheet)) sheets.Add(e.ToNode.Sheet);
                }
                if (sheets.Count < 2) continue;

                ContainerBox cb = new ContainerBox();
                cb.Signal = kv.Key;
                List<string> writerKeys = new List<string>();
                foreach (GnrcEdge e in edges)
                {
                    ContainerRead r = new ContainerRead();
                    r.NodeId = e.To;
                    r.Port = e.ToPort;
                    r.Inverted = e.Inverted;
                    r.Multiple = e.Multiple;
                    cb.Reads.Add(r);

                    string key = e.From + "|" + e.FromPort;
                    if (writerKeys.Contains(key)) continue;
                    writerKeys.Add(key);
                    cb.Writers.Add(new KeyValuePair<GnrcNode, string>(e.FromNode, e.FromPort));
                }

                string sheet = cb.Writers.Count > 0 ? cb.Writers[0].Key.Sheet : edges[0].ToNode.Sheet;
                AddContainer(result, sheet, cb);
            }

            // Контейнер, который блоки читают: запись может быть вне программы.
            foreach (ExternalSignal ext in doc.Externals)
            {
                if (!IsContainerName(ext.Signal)) continue;
                if (ext.ConsumerNodes.Count == 0) continue;
                List<string> sheets = new List<string>();
                foreach (GnrcNode n in ext.ConsumerNodes)
                    if (!sheets.Contains(n.Sheet)) sheets.Add(n.Sheet);
                if (sheets.Count < 2) continue;

                ContainerBox cb = new ContainerBox();
                cb.Signal = ext.Signal;
                for (int i = 0; i < ext.ConsumerNodes.Count; i++)
                {
                    ContainerRead r = new ContainerRead();
                    r.NodeId = ext.ConsumerNodes[i].Id;
                    r.Port = ext.Consumers[i].Port;
                    r.Inverted = ext.Consumers[i].Inverted;
                    r.Multiple = false;
                    cb.Reads.Add(r);
                }
                AddContainer(result, ext.ConsumerNodes[0].Sheet, cb);
            }
            return result;
        }

        static void AddContainer(Dictionary<string, List<ContainerBox>> result, string sheet, ContainerBox cb)
        {
            List<ContainerBox> list;
            if (!result.TryGetValue(sheet, out list)) { list = new List<ContainerBox>(); result[sheet] = list; }
            list.Add(cb);
        }

        static bool IsContainerName(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return false;
            if (signal.Length < 6 || signal[0] != 'C') return true;
            for (int i = 1; i <= 5; i++)
                if (signal[i] < '0' || signal[i] > '9') return true;
            return false;   // Cxxxxx или Cxxxxx_PORT — автоматическое имя порта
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
            DrawDeviceEdges(dc);
            DrawPending(dc);
            DrawNodes(dc);
            DrawContainers(dc);
            DrawDeviceBoxes(dc);
            DrawDragGhost(dc);
            DrawDeviceDragGhost(dc);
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
                if (containerBySignal.ContainsKey(e.Signal)) continue;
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

            // Запись в контейнер и чтение из него.
            Pen wire = new Pen(ContainerBorder, 1.3);
            foreach (ContainerBox cb in containers)
            {
                foreach (KeyValuePair<GnrcNode, string> w in cb.Writers)
                {
                    NodeBox box;
                    Point from;
                    if (boxById.TryGetValue(w.Key.Id, out box) && box.OutPin.TryGetValue(w.Value, out from))
                        DrawWire(dc, from, cb.InPin, wire);
                }
                foreach (ContainerRead r in cb.Reads)
                {
                    NodeBox box;
                    Point to;
                    if (!boxById.TryGetValue(r.NodeId, out box) || !box.InPin.TryGetValue(r.Port, out to)) continue;
                    Pen readPen = wire;
                    if (r.Inverted)
                    {
                        readPen = new Pen(EdgeInverted, 1.3);
                        readPen.DashStyle = DashStyles.Dash;
                    }
                    else if (r.Multiple)
                    {
                        readPen = new Pen(EdgeMultiple, 1.6);
                    }
                    DrawWire(dc, cb.OutPin, to, readPen);
                }
            }
        }

        static void DrawWire(DrawingContext dc, Point from, Point to, Pen pen)
        {
            double dx = Math.Max(40, Math.Abs(to.X - from.X) * 0.5);
            double sign = to.X >= from.X ? 1 : -1;
            PathFigure fig = new PathFigure();
            fig.StartPoint = from;
            fig.Segments.Add(new BezierSegment(new Point(from.X + dx * sign, from.Y), new Point(to.X - dx * sign, to.Y), to, true));
            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(fig);
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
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
                    // Инверсия входа — кружок на линии перед блоком (как в LD/FB).
                    if (p.Inverted && !p.HasValue)
                        dc.DrawEllipse(Brushes.White, new Pen(InputBrush, 1.2),
                            new Point(pin.X - 7.5, pin.Y), 3.3, 3.3);
                    if (selectedNode == n && selectedPort == p.Port)
                        dc.DrawEllipse(null, new Pen(SelectBrush, 2), pin, 7.5, 7.5);
                    dc.DrawText(Text(p.Port, 9.5, Dark, true, 46, TextAlignment.Left),
                        new Point(pin.X + 8, pin.Y - 7));
                    string sig = p.EffectiveText;
                    if (sig.Length == 0) sig = "—";
                    dc.DrawText(Text(sig, 9, p.HasValue ? InputBrush : Muted, p.HasValue, 72, TextAlignment.Left),
                        new Point(pin.X + 55, pin.Y - 7));
                    string liveVar = ProbeMap.InputVariable(p);
                    double liveValue;
                    if (liveVar.Length > 0 && liveValues.TryGetValue(liveVar, out liveValue))
                    {
                        bool forced = liveForced.Contains(liveVar);
                        dc.DrawText(Text(FormatLiveValue(liveValue), 8.5,
                            forced ? EdgeMultiple : PhysicalHeader, true, 74, TextAlignment.Right),
                            new Point(r.X + r.Width - 82, pin.Y - 7));
                    }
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
                    string liveVar = ProbeMap.OutputVariable(p);
                    double liveValue;
                    if (liveVar.Length > 0 && liveValues.TryGetValue(liveVar, out liveValue))
                    {
                        bool forced = liveForced.Contains(liveVar);
                        dc.DrawText(Text(FormatLiveValue(liveValue), 8.5,
                            forced ? EdgeMultiple : PhysicalHeader, true, 76, TextAlignment.Left),
                            new Point(r.X + 9, pin.Y - 7));
                    }
                }

                if (selectedNode == n)
                    dc.DrawRoundedRectangle(null, new Pen(SelectBrush, 2.5), r, 7, 7);
            }
        }

        void DrawContainers(DrawingContext dc)
        {
            foreach (ContainerBox cb in containers)
            {
                dc.DrawRoundedRectangle(ContainerFill, new Pen(ContainerBorder, 1.3), cb.Rect, 8, 8);
                dc.DrawText(Text(cb.Signal, 11, ContainerText, true, cb.Rect.Width - 20, TextAlignment.Left),
                    new Point(cb.Rect.X + 10, cb.Rect.Y + 7));
                string sub = cb.WriteCount == 0
                    ? "контейнер · чтение " + cb.ReadCount
                    : "контейнер · запись " + cb.WriteCount + " · чтение " + cb.ReadCount;
                dc.DrawText(Text(sub, 9, Muted, false, cb.Rect.Width - 20, TextAlignment.Left),
                    new Point(cb.Rect.X + 10, cb.Rect.Y + 27));
                if (cb.WriteCount > 0)
                    dc.DrawEllipse(ContainerBorder, new Pen(Brushes.White, 1), cb.InPin, 4, 4);
                dc.DrawEllipse(ContainerBorder, new Pen(Brushes.White, 1), cb.OutPin, 4, 4);
            }
        }

        void DrawDeviceEdges(DrawingContext dc)
        {
            foreach (DeviceLink link in deviceLinks)
            {
                Point from, to;
                if (link.DeviceIsSource)
                {
                    if (!link.Device.SourcePin.TryGetValue(link.Port, out from)) continue;
                    if (!link.Block.InPin.TryGetValue(link.BlockPort, out to)) continue;
                }
                else
                {
                    if (!link.Block.OutPin.TryGetValue(link.BlockPort, out from)) continue;
                    if (!link.Device.TargetPin.TryGetValue(link.Port, out to)) continue;
                }
                Pen pen = new Pen(DeviceEdge, selectedDevice != null && selectedDevice.Id == link.Device.Instance.Id ? 2.4 : 1.3);
                DrawWire(dc, from, to, pen);
            }
        }

        void DrawDeviceBoxes(DrawingContext dc)
        {
            foreach (DeviceBox db in deviceBoxes)
            {
                Rect r = db.Rect;
                dc.DrawRoundedRectangle(CardFill, new Pen(DeviceBorder, 1.2), r, 7, 7);
                dc.DrawRoundedRectangle(DeviceHeader, null, new Rect(r.X, r.Y, r.Width, DeviceHeaderHeight), 7, 7);
                dc.DrawRectangle(DeviceHeader, null, new Rect(r.X, r.Y + DeviceHeaderHeight - 10, r.Width, 10));
                dc.DrawText(Text(db.Instance.Name, 11, Brushes.White, true, r.Width - 88, TextAlignment.Left),
                    new Point(r.X + 9, r.Y + 9));
                dc.DrawText(Text(db.Instance.TemplateName, 9, Brushes.White, false, 76, TextAlignment.Right),
                    new Point(r.X + r.Width - 85, r.Y + 11));
                for (int i = 0; i < db.Ports.Count; i++)
                {
                    DevicePortRow row = db.Ports[i];
                    double rowTop = r.Top + DeviceHeaderHeight + 8 + i * DeviceRowHeight;
                    double pinY = rowTop + DeviceRowHeight / 2.0;
                    string label = row.IsSource
                        ? row.Port + " → " + row.Signal
                        : row.Signal + " → " + row.Port;
                    string liveVar = row.IsSource
                        ? ProbeMap.DeviceSourceVariable(db.Instance.Name, row.Port)
                        : ProbeMap.DeviceTargetVariable(db.Instance.Name, row.Port);
                    double liveValue;
                    bool hasLive = liveValues.TryGetValue(liveVar, out liveValue);
                    dc.DrawText(Text(label, 9, Dark, false, hasLive ? r.Width - 92 : r.Width - 20, TextAlignment.Left),
                        new Point(r.X + 9, rowTop));
                    if (hasLive)
                    {
                        bool forced = liveForced.Contains(liveVar);
                        dc.DrawText(Text(FormatLiveValue(liveValue), 8.5,
                            forced ? EdgeMultiple : PhysicalHeader, true, 74, TextAlignment.Right),
                            new Point(r.X + r.Width - 86, rowTop));
                    }
                    Point pin = new Point(db.OnLeft ? r.Right : r.Left, pinY);
                    dc.DrawEllipse(row.IsSource ? OutputBrush : InputBrush, new Pen(Brushes.White, 1), pin, 4, 4);
                }
                if (selectedDevice != null && selectedDevice.Id == db.Instance.Id)
                    dc.DrawRoundedRectangle(null, new Pen(SelectBrush, 2.5), r, 7, 7);
            }
        }

        void DrawDeviceDragGhost(DrawingContext dc)
        {
            if (!draggingDevice || !dragDeviceMoved || dragDevice == null) return;
            Rect r = new Rect(mouseWorld.X - dragDeviceOffset.X, mouseWorld.Y - dragDeviceOffset.Y,
                dragDevice.Rect.Width, dragDevice.Rect.Height);
            Brush fill = new SolidColorBrush(Color.FromArgb(60, 0x00, 0x5A, 0x7A));
            Pen pen = new Pen(DeviceHeader, 2);
            pen.DashStyle = DashStyles.Dash;
            dc.DrawRoundedRectangle(fill, pen, r, 7, 7);
            dc.DrawText(Text(dragDevice.Instance.Name, 11, DeviceHeader, true, r.Width - 16, TextAlignment.Left),
                new Point(r.X + 8, r.Y + 8));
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

        // Лист определяется по вертикали: свободное место под блоком и справа
        // от полосы тоже принадлежит листу, иначе блок нельзя поставить ниже.
        BandBox BandAt(Point world)
        {
            for (int i = 0; i < bands.Count; i++)
            {
                BandBox band = bands[i];
                double top = i == 0
                    ? double.NegativeInfinity
                    : (bands[i - 1].Rect.Bottom + band.Rect.Top) / 2;
                double bottom = i == bands.Count - 1
                    ? double.PositiveInfinity
                    : (band.Rect.Bottom + bands[i + 1].Rect.Top) / 2;
                if (world.Y >= top && world.Y < bottom) return band;
            }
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

        bool HitDevice(Point world, out DeviceBox device, out string port, out bool source)
        {
            for (int i = deviceBoxes.Count - 1; i >= 0; i--)
            {
                DeviceBox db = deviceBoxes[i];
                if (!db.Rect.Contains(world)) continue;
                device = db;
                port = "";
                source = false;
                for (int j = 0; j < db.Ports.Count; j++)
                {
                    double rowTop = db.Rect.Top + DeviceHeaderHeight + 8 + j * DeviceRowHeight;
                    if (world.Y >= rowTop && world.Y < rowTop + DeviceRowHeight)
                    {
                        port = db.Ports[j].Port;
                        source = db.Ports[j].IsSource;
                        break;
                    }
                }
                return true;
            }
            device = null;
            port = "";
            source = false;
            return false;
        }

        void SelectNode(GnrcNode node, string port)
        {
            selectedDevice = null;
            selectedDevicePort = "";
            selectedNode = node;
            selectedPort = port == null ? "" : port;
            selectedEdge = null;
            if (DeviceSelected != null) DeviceSelected(null, null);
            if (SelectionChanged != null) SelectionChanged(selectedNode, selectedPort);
            InvalidateVisual();
        }

        void SelectEdge(GnrcEdge edge)
        {
            selectedDevice = null;
            selectedDevicePort = "";
            selectedNode = null;
            selectedPort = "";
            selectedEdge = edge;
            if (DeviceSelected != null) DeviceSelected(null, null);
            if (SelectionChanged != null) SelectionChanged(null, null);
            if (EdgePicked != null) EdgePicked(edge);
            InvalidateVisual();
        }

        void ClearSelection()
        {
            bool hadDevice = selectedDevice != null;
            selectedNode = null;
            selectedPort = "";
            selectedEdge = null;
            selectedDevice = null;
            selectedDevicePort = "";
            if (hadDevice && DeviceSelected != null) DeviceSelected(null, null);
            if (SelectionChanged != null) SelectionChanged(null, null);
            InvalidateVisual();
        }

        void SelectDevice(DeviceBox device, string port)
        {
            selectedNode = null;
            selectedPort = "";
            selectedEdge = null;
            selectedDevice = device.Instance;
            selectedDevicePort = port == null ? "" : port;
            if (DeviceSelected != null) DeviceSelected(selectedDevice, selectedDevicePort);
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
            if (handMode || spaceDown)
            {
                panning = true;
                panLeft = true;
                panStart = e.GetPosition(this);
                panOrigin = pan;
                CaptureMouse();
                Cursor = Cursors.Hand;
                e.Handled = true;
                return;
            }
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
            DeviceBox device;
            string devicePort;
            bool deviceSource;
            if (HitDevice(world, out device, out devicePort, out deviceSource))
            {
                SelectDevice(device, devicePort);
                draggingDevice = true;
                dragDeviceMoved = false;
                dragDevice = device;
                dragDeviceStartScreen = e.GetPosition(this);
                dragDeviceOffset = new Point(world.X - device.Rect.X, world.Y - device.Rect.Y);
                CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
                return;
            }
            if (HitNode(world, out box))
            {
                SelectNode(box.Node, "");
                if (pendingBox != null) ClearPending();
                dragging = true;
                dragMoved = false;
                dragBox = box;
                dragStartScreen = e.GetPosition(this);
                dragOffset = new Point(world.X - box.Rect.X, world.Y - box.Rect.Y);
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
            if (panLeft && panning)
            {
                panLeft = false;
                panning = false;
                ReleaseMouseCapture();
                Cursor = (handMode || spaceDown) ? Cursors.Hand : Cursors.Arrow;
                e.Handled = true;
                return;
            }
            Point world = ToWorld(e.GetPosition(this));
            if (dragging)
            {
                bool moved = dragMoved;
                NodeBox box = dragBox;
                BandBox dropBand = moved && box != null ? BandAt(world) : null;
                dragging = false;
                dragMoved = false;
                dragBox = null;
                ReleaseMouseCapture();
                Cursor = Cursors.Arrow;
                if (moved && box != null)
                {
                    if (dropBand == null)
                    {
                        if (StatusChanged != null) StatusChanged("Отпустите блок над листом FB-диаграммы");
                    }
                    else if (dropBand.Key != box.Node.Sheet)
                    {
                        if (StatusChanged != null) StatusChanged("Блок перемещается в пределах листа; лист меняется полем «Координата»");
                    }
                    else if (PositionChanged != null)
                    {
                        double x = world.X - dragOffset.X - dropBand.ContentX;
                        double y = world.Y - dragOffset.Y - dropBand.ContentY;
                        if (x < 0) x = 0;
                        if (y < 0) y = 0;
                        PositionChanged(box.Node.Coord, (int)Math.Round(x), (int)Math.Round(y));
                    }
                }
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            if (draggingDevice)
            {
                bool moved = dragDeviceMoved;
                DeviceBox device = dragDevice;
                Point offset = dragDeviceOffset;
                double worldX = world.X;
                double worldY = world.Y;
                draggingDevice = false;
                dragDeviceMoved = false;
                dragDevice = null;
                ReleaseMouseCapture();
                Cursor = Cursors.Arrow;
                if (moved && device != null)
                {
                    double relX = worldX - offset.X - device.BandLeft;
                    double relY = worldY - offset.Y - device.BandTop;
                    if (relX < 0) relX = 0;
                    if (relY < 0) relY = 0;
                    deviceLayout.Set(device.Sheet, device.Instance.Name, relX, relY);
                    try { deviceLayout.Save(); } catch { }
                    Relayout(false);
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

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point screen = e.GetPosition(this);
            if (panning)
            {
                pan = new Point(panOrigin.X + screen.X - panStart.X, panOrigin.Y + screen.Y - panStart.Y);
                Cursor = Cursors.Hand;
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            if (handMode || spaceDown)
            {
                Cursor = Cursors.Hand;
                mouseWorld = ToWorld(screen);
                e.Handled = true;
                return;
            }
            if (draggingDevice)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    draggingDevice = false;
                    dragDeviceMoved = false;
                    dragDevice = null;
                    ReleaseMouseCapture();
                    Cursor = Cursors.Arrow;
                    InvalidateVisual();
                    return;
                }
                if (!dragDeviceMoved)
                {
                    double dx0 = screen.X - dragDeviceStartScreen.X;
                    double dy0 = screen.Y - dragDeviceStartScreen.Y;
                    if (dx0 * dx0 + dy0 * dy0 > 16) dragDeviceMoved = true;
                }
                mouseWorld = ToWorld(screen);
                Cursor = Cursors.SizeAll;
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
            DeviceBox hoverDevice;
            string hoverPort;
            bool hoverSource;
            if (HitPin(mouseWorld, out box, out port, out output)) Cursor = Cursors.Hand;
            else if (HitDevice(mouseWorld, out hoverDevice, out hoverPort, out hoverSource)) Cursor = Cursors.SizeAll;
            else if (HitNode(mouseWorld, out box)) Cursor = Cursors.SizeAll;
            else Cursor = Cursors.Arrow;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.ChangedButton == MouseButton.Middle)
            {
                panning = true;
                panLeft = false;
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
                panLeft = false;
                ReleaseMouseCapture();
                Cursor = (handMode || spaceDown) ? Cursors.Hand : Cursors.Arrow;
                e.Handled = true;
            }
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonDown(e);
            panning = true;
            panLeft = false;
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
                Point end = e.GetPosition(this);
                double dx = end.X - panStart.X;
                double dy = end.Y - panStart.Y;
                bool shortClick = dx * dx + dy * dy < 16;
                panning = false;
                panLeft = false;
                ReleaseMouseCapture();
                Cursor = (handMode || spaceDown) ? Cursors.Hand : Cursors.Arrow;
                e.Handled = true;
                if (shortClick && RightClicked != null) RightClicked(end);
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
            if (e.Key == Key.Space)
            {
                if (!spaceDown)
                {
                    spaceDown = true;
                    Cursor = Cursors.Hand;
                }
                e.Handled = true;
                return;
            }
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

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.Key == Key.Space)
            {
                spaceDown = false;
                Cursor = handMode ? Cursors.Hand : Cursors.Arrow;
                e.Handled = true;
            }
        }
    }
}
