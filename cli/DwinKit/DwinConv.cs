using Duit;
namespace Duit.DwinKit;

public sealed partial class DwinConv
{
    private readonly Dictionary<ushort, string> _vpRealTag = new();
    public sealed record Rect(int X1, int Y1, int X2, int Y2)
    { public int W => X2 - X1; public int H => Y2 - Y1; }

    public AppUiConfiguration Cfg;
    public List<MenuNodeConfig> Nodes = new();
    public Dictionary<string, ushort> PageIdx = new();
    public List<List<IDgusRec>> Show = new(), Touch = new();
    public List<byte[]> Jpegs = new();
    public List<string> Warn = new();
    public int Width = 480, Height = 480;
    public static DwinThemePalette Theme = DwinThemePalette.HighContrast;
    private Dictionary<string, ModbusTagEntry> _regs = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, ushort> _scratch = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, int> _scale = new(StringComparer.OrdinalIgnoreCase);

    public (ushort Vp, int Scale) Tag(string tag, string where)
    {
        if (_regs.TryGetValue(tag, out var r))
            return (DwinVpMap.ToVp(r.Addr), DwinVpMap.Scale(r));
        if (!_scratch.TryGetValue(tag, out var vp))
        {
            vp = (ushort)(DwinVpMap.ScratchVpBase + _scratch.Count * 2);
            _scratch[tag] = vp;
            Warn.Add($"[WARN] {where}: тег '{tag}' не в registers.yaml -> VP 0x{vp:X4} локальный");
        }
        _vpRealTag[vp] = tag;
        return (vp, 1);
    }

    public short RawS(double v, int scale) => Be.ClampS((int)Math.Round(v * scale));
    public ushort RawU(double v, int scale) => Be.ClampU((int)Math.Round(v * scale));

    public void Load(string menuPath, string regsPath)
    {
        if (menuPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            var o = new System.Text.Json.JsonSerializerOptions
            { PropertyNameCaseInsensitive = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
            Cfg = System.Text.Json.JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(menuPath), o);
        }
        else
        {
            var y = new YamlDotNet.Serialization.DeserializerBuilder()
                .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties().Build();
            Cfg = MenuCompiler.ToAppConfig(y.Deserialize<YamlMenuDoc>(File.ReadAllText(menuPath)));
        }
        Cfg = DwinWidgetDecomposer.ConvertToBasicWidgets(Cfg);
        foreach (var r in ModbusRegisterLoader.Load(regsPath)) _regs[r.Tag] = r;
        Nodes = Cfg.Nodes.ToList();
        int i0 = Nodes.FindIndex(n => n.Id == Cfg.InitialNodeId);
        if (i0 > 0) { var f = Nodes[i0]; Nodes.RemoveAt(i0); Nodes.Insert(0, f); }
        PageIdx = Nodes.Select((n, i) => (n.Id, (ushort)i)).ToDictionary(x => x.Id, x => x.Item2);
    }

        public Rect Body() => new(10 + SideW + 3, 10 + TopH + 3, Width - 10 - SideW - 3, Height - 10 - BotH - 3);
    public Rect Body(MenuNodeConfig n)
    {
        bool hasL = new[] { SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5 }
            .Any(k => n.SoftKeys.TryGetValue(k, out var s) && !string.IsNullOrWhiteSpace(s.Label));
        bool hasR = new[] { SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4, SoftKeyId.R5 }
            .Any(k => n.SoftKeys.TryGetValue(k, out var s) && !string.IsNullOrWhiteSpace(s.Label));
        int x1 = hasL ? 8 + SideW + 3 : 8;
        int x2 = hasR ? Width - 8 - SideW - 3 : Width - 8;
        return new(x1, 8 + TopH + 3, x2, Height - 8 - BotH - 3);
    }
    public bool Small => Width <= 500;
    public int SideW => Small ? 84 : 130;
    public int TopH => Small ? 28 : 50;
    public int BotH => Small ? 34 : 48;
}