using System;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using System.Collections.Generic;
using Duit;

public static class DwinWidgetDecomposer
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Power.Supply"] = "PowerSupply.Control",
        ["Scope.Oscilloscope"] = "Oscilloscope.Waveform",
        ["Multimeter.Slots"] = "Multimeter.SlotGrid",
    };

    private readonly record struct Area(int R, int C, int Rs, int Cs)
    {
        public Area Top => new(R, C, Math.Max(1, Rs / 2), Cs);
        public Area Bottom => new(R + Top.Rs, C, Math.Max(1, Rs - Top.Rs), Cs);
        public Area Left => new(R, C, Rs, Math.Max(1, Cs / 2));
        public Area Right => new(R, C + Left.Cs, Rs, Math.Max(1, Cs - Left.Cs));
        public Area TL => Top.Left;
        public Area TR => Top.Right;
        public Area BL => Bottom.Left;
        public Area BR => Bottom.Right;
    }

    public static AppUiConfiguration ConvertToBasicWidgets(AppUiConfiguration src)
    {
        var clone = new AppUiConfiguration
        {
            DeviceName = src.DeviceName,
            HeaderStatusTemplate = src.HeaderStatusTemplate,
            InitialNodeId = src.InitialNodeId,
            ScreenWidth = src.ScreenWidth,
            ScreenHeight = src.ScreenHeight
        };

        foreach (var node in src.Nodes)
        {
            bool hasComplex = node.Layout.Widgets.Exists(w => !IsPrimitive(w.WidgetType));
            int mul = hasComplex ? 2 : 1;

            var newNode = new MenuNodeConfig
            {
                Id = node.Id,
                ParentNodeId = node.ParentNodeId,
                Title = node.Title,
                SoftKeys = new Dictionary<SoftKeyId, SoftKeyConfig>(node.SoftKeys),
                Layout = new ScreenLayoutConfig { Mode = node.Layout.Mode,
                    Rows = Math.Max(1, node.Layout.Rows) * mul,
                    Columns = Math.Max(1, node.Layout.Columns) * mul
                }
            };

            foreach (var w in node.Layout.Widgets)
            {
                var a = new Area(w.Row * mul, w.Col * mul, Math.Max(1, w.RowSpan) * mul, Math.Max(1, w.ColSpan) * mul);
                if (IsPrimitive(w.WidgetType))
                    newNode.Layout.Widgets.Add(new WidgetPlacementConfig { WidgetType = w.WidgetType, Row = a.R, Col = a.C, RowSpan = a.Rs, ColSpan = a.Cs, X = w.X, Y = w.Y, Width = w.Width, Height = w.Height, Parameters = new Dictionary<string, string>(w.Parameters) });
                else { int bCnt = newNode.Layout.Widgets.Count; Decompose(newNode, node.Id, w, a); if (w.X.HasValue || w.Y.HasValue) { double bx = w.X ?? 0, by = w.Y ?? 0, bw = w.Width ?? 200, bh = w.Height ?? 140; for (int k = bCnt; k < newNode.Layout.Widgets.Count; k++) { var sub = newNode.Layout.Widgets.Skip(k).First(); sub.X = bx + ((sub.Col - a.C) / (double)Math.Max(1, a.Cs)) * bw; sub.Y = by + ((sub.Row - a.R) / (double)Math.Max(1, a.Rs)) * bh; sub.Width = (sub.ColSpan / (double)Math.Max(1, a.Cs)) * bw; sub.Height = (sub.RowSpan / (double)Math.Max(1, a.Rs)) * bh; } } }
            }

            clone.Nodes.Add(newNode);
        }

        return clone;
    }

    private static bool IsPrimitive(string type) => type.StartsWith("Basic.", StringComparison.OrdinalIgnoreCase);

    private static void Decompose(MenuNodeConfig n, string nodeId, WidgetPlacementConfig w, Area a)
    {
        string type = Aliases.TryGetValue(w.WidgetType, out var canon) ? canon : w.WidgetType;
        string P(string key, string def) => w.Parameters.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : def;

        void Val(Area at, string label, string tag, string unit) => Add(n, "Basic.TagText", at, ("Label", label), ("Var", tag), ("Unit", unit));
        void Big(Area at, string tag) => Add(n, "Basic.ArtisticVar", at, ("Var", tag), ("IntDigits", "3"));
        void Icon(Area at, string tag, string states) => Add(n, "Basic.IconVar", at, ("Var", tag), ("States", states));
        void Bar(Area at, string label, string tag, string max) => Add(n, "Basic.Progress", at, ("Label", label), ("Var", tag), ("Max", max));
        void Spin(Area at, string label, string tag, string unit, string max) => Add(n, "Basic.SpinBox", at, ("Label", label), ("Var", tag), ("Unit", unit), ("Max", max));
        void Note(Area at, string text) => Add(n, "Basic.Text", at, ("Text", text));

        switch (type)
        {
            case "Multimeter.MainLcd":
            case "Multimeter.SlotGrid":
                Big(a.Top, P("Var", "Voltage"));
                Val(a.BL, "Ток I", "Current", "А");
                Val(a.BR, "Частота", "Frequency", "Гц");
                break;

            case "Multimeter.Single":
            {
                string main = P("Var", P("Mode", "Voltage"));
                bool isU = main.Equals("Voltage", StringComparison.OrdinalIgnoreCase);
                Add(n, "Basic.ArtisticVar", a, ("Var", main), ("Label", isU ? "ВОЛЬТМЕТР (TRUE RMS)" : "АМПЕРМЕТР (TRUE RMS)"), ("Unit", isU ? "В" : "А"), ("IntDigits", "3"), ("Decimals", isU ? "2" : "3"));
                
                
                break;
            }

            case "Oscilloscope.Waveform":
            {
                var curve = a.Rs >= 4 ? new Area(a.R, a.C, a.Rs - 1, a.Cs) : a.Top;
                var info = new Area(curve.R + curve.Rs, a.C, a.Rs - curve.Rs, a.Cs);
                Add(n, "Basic.Curve", curve, ("Label", "ОСЦИЛЛОГРАФ U(t) — CH0"));
                Val(info.Left, "U действ.", "Voltage", "В");
                Val(info.Right, "Частота", "Frequency", "Гц");
                break;
            }

            case "Settings.Form":
                Spin(a.TL, "Номер профиля", "ProfileId", "№", "8");
                Spin(a.TR, "Адрес MODBUS", "ModbusSlaveId", "", "247");
                Spin(a.BL, "Ограничение U", "PsuVoltageSet", "В", "300");
                Spin(a.BR, "Ограничение I", "PsuCurrentLimit", "А", "200");
                break;

            case "Unused.Legacy":
            case "Basic.Svg":
                Add(n, "Basic.Svg", a, w.Parameters);
                
                break;

            /*default:
                Note(a, $"{w.WidgetType}: нет DWIN-конвертера");
                Console.WriteLine($"[WARN] {nodeId}: для '{w.WidgetType}' нет правила декомпозиции — заменён текстовой плашкой");
                break;*/
			default:
			if (TryDecomposeYamlComposite(n, type, a, w.Parameters))
				break;
			Note(a, string.Concat(w.WidgetType, ": нет DWIN-конвертера"));
			Console.WriteLine(string.Concat("[WARN] ", nodeId, ": для '", w.WidgetType, "' нет правила декомпозиции — заменён текстовой плашкой"));
			break;
        }
    }
private sealed class YamlPolyComposite
    {
        public string Name { get; set; } = "";
        public string Title { get; set; } = "";
        public string Grid { get; set; } = "3x3";
        public string ZoneColor { get; set; } = "#16A34A";
        public string ActiveWhen { get; set; } = "";
        public string ActiveStrokeColor { get; set; } = "#22C55E";
        public List<int[]> ActiveCells { get; set; } = new();
        public List<SoftKeyId> PolySoftKeys { get; set; } = new();
        public Dictionary<SoftKeyId, SoftKeyConfig> SoftKeys { get; set; } = new();
        public List<YamlPolyChild> Widgets { get; set; } = new();
    }

    private sealed class YamlPolyChild
    {
        public string Type { get; set; } = "";
        public int[] Cell { get; set; } = new[] { 0, 0 };
        public int[] Span { get; set; } = Array.Empty<int>();
        public Dictionary<string, string>? Params { get; set; }
    }

    private static readonly Lazy<Dictionary<string, YamlPolyComposite>> LoadedComposites = new(() =>
    {
        var map = new Dictionary<string, YamlPolyComposite>(StringComparer.OrdinalIgnoreCase);
        string[] dirs = { "widgets/composite", Path.Combine(AppContext.BaseDirectory, "widgets/composite"), "../widgets/composite" };
        string? dir = dirs.FirstOrDefault(Directory.Exists);
        if (dir == null) return map;

        var des = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
        foreach (var file in Directory.GetFiles(dir, "*.yaml"))
        {
            try
            {
                var dto = des.Deserialize<YamlPolyComposite>(File.ReadAllText(file));
                if (dto != null && !string.IsNullOrWhiteSpace(dto.Name))
                {
                    map[dto.Name] = dto;
                    map[string.Concat("Composite.", dto.Name)] = dto;
                }
            }
            catch { }
        }
        return map;
    });

    private static bool TryDecomposeYamlComposite(MenuNodeConfig n, string type, Area a, Dictionary<string, string> overrides)
    {
        if (!LoadedComposites.Value.TryGetValue(type, out var tpl)) return false;

        var parts = (tpl.Grid ?? "3x3").ToLowerInvariant().Split('x');
        int gRows = int.TryParse(parts.ElementAtOrDefault(0), out var rv) ? Math.Max(1, rv) : 3;
        int gCols = int.TryParse(parts.ElementAtOrDefault(1), out var cv) ? Math.Max(1, cv) : 3;

        string zoneId = string.Concat(tpl.Name, "_", Guid.NewGuid().ToString("N").AsSpan(0, 6));
        string polyCsv = string.Join(",", tpl.PolySoftKeys);
        var covered = new HashSet<(int, int)>();

        void StampZone(Dictionary<string, string> p)
        {
            p["Zone"] = zoneId;
            p["ZoneTitle"] = tpl.Title;
            p["ZoneColor"] = tpl.ZoneColor;
            if (!string.IsNullOrEmpty(polyCsv)) p["ZonePolyKeys"] = polyCsv;
            if (!string.IsNullOrEmpty(tpl.ActiveWhen)) p["ZoneActiveWhen"] = tpl.ActiveWhen;
            if (!string.IsNullOrEmpty(tpl.ActiveStrokeColor)) p["ZoneActiveColor"] = tpl.ActiveStrokeColor;
            foreach (var ov in overrides) p[ov.Key] = ov.Value;
        }

        foreach (var ch in tpl.Widgets)
        {
            int r0 = ch.Cell.ElementAtOrDefault(0);
            int c0 = ch.Cell.ElementAtOrDefault(1);
            int rs = Math.Max(1, ch.Span.ElementAtOrDefault(0));
            int cs = Math.Max(1, ch.Span.ElementAtOrDefault(1));
            var pars = ch.Params != null ? new Dictionary<string, string>(ch.Params) : new Dictionary<string, string>();
            StampZone(pars);

            int subR = a.R + (r0 * a.Rs) / gRows;
            int subC = a.C + (c0 * a.Cs) / gCols;
            int subRs = Math.Max(1, (rs * a.Rs) / gRows);
            int subCs = Math.Max(1, (cs * a.Cs) / gCols);
            Add(n, ch.Type, new Area(subR, subC, subRs, subCs), pars);

            for (int rr = r0; rr < r0 + rs; rr++)
                for (int cc = c0; cc < c0 + cs; cc++)
                    covered.Add((rr, cc));
        }

        foreach (var cell in tpl.ActiveCells)
        {
            if (cell.Length < 2) continue;
            int cr = cell.ElementAt(0), cc = cell.ElementAt(1);
            if (covered.Contains((cr, cc))) continue;
            var pars = new Dictionary<string, string> { ["PolySpacer"] = "1" };
            StampZone(pars);
            int subR = a.R + (cr * a.Rs) / gRows;
            int subC = a.C + (cc * a.Cs) / gCols;
            Add(n, "Basic.Box", new Area(subR, subC, Math.Max(1, a.Rs / gRows), Math.Max(1, a.Cs / gCols)), pars);
        }

        foreach (var kvp in tpl.SoftKeys)
            n.SoftKeys[kvp.Key] = kvp.Value;

        return true;
    }
    private static void Add(MenuNodeConfig node, string type, Area a, params (string k, string v)[] pars)
    {
        var p = new Dictionary<string, string>();
        foreach (var (k, v) in pars) p[k] = v;
        Add(node, type, a, p);
    }

    private static void Add(MenuNodeConfig node, string type, Area a, Dictionary<string, string> pars) =>
        node.Layout.Widgets.Add(new WidgetPlacementConfig { WidgetType = type, Row = a.R, Col = a.C, RowSpan = a.Rs, ColSpan = a.Cs, Parameters = pars });
}
