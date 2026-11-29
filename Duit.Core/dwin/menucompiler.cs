using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duit;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

public static class MenuCompiler
{
    public static Dictionary<string, YamlCompositeWidget> LoadComposites(string dir = "widgets/composite")
    {
        var map = new Dictionary<string, YamlCompositeWidget>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir)) return map;

        var des = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
        foreach (var file in Directory.GetFiles(dir, "*.yaml"))
        {
            var cw = des.Deserialize<YamlCompositeWidget>(File.ReadAllText(file));
            if (cw != null && !string.IsNullOrWhiteSpace(cw.Name))
                map[cw.Name] = cw;
        }
        return map;
    }

    public static AppUiConfiguration ToAppConfig(YamlMenuDoc doc, Dictionary<string, YamlCompositeWidget>? composites = null)
    {
        composites ??= LoadComposites();
        var cfg = new AppUiConfiguration
        {
            InitialNodeId = doc.Initial ?? doc.Nodes.FirstOrDefault()?.Id ?? "Main.1",
            ScreenWidth = doc.ScreenWidth ?? 1024,
            ScreenHeight = doc.ScreenHeight ?? 600
        };

        foreach (var yn in doc.Nodes)
        {
            int rows = 1, cols = 1;
            var parts = (yn.Grid ?? "1x1").ToLowerInvariant().Split('x', 'х');
            if (parts.Length == 2) { int.TryParse(parts.First(), out rows); int.TryParse(parts.Last(), out cols); }

            var node = new MenuNodeConfig
            {
                Id = yn.Id,
                Title = yn.Title,
                ParentNodeId = yn.Parent,
                Layout = new ScreenLayoutConfig
                {
                    Mode = string.IsNullOrWhiteSpace(yn.Mode) ? "Grid" : yn.Mode,
                    Rows = Math.Max(1, rows),
                    Columns = Math.Max(1, cols)
                }
            };

            foreach (var yw in yn.Widgets)
            {
                var cell = yw.Cell ?? Array.Empty<int>();
                var span = yw.Span ?? Array.Empty<int>();
                var pos = yw.Pos ?? Array.Empty<double>();
                var size = yw.Size ?? Array.Empty<double>();

                int baseR = cell.Length > 0 ? cell.First() : 0;
                int baseC = cell.Length > 1 ? cell.Skip(1).First() : 0;
                int spanR = span.Length > 0 ? span.First() : 1;
                int spanC = span.Length > 1 ? span.Skip(1).First() : 1;

                if (yw.Type.StartsWith("Composite.", StringComparison.OrdinalIgnoreCase))
                {
                    string compName = yw.Type.Substring("Composite.".Length);
                    if (composites.TryGetValue(compName, out var tpl))
                    {
                        ExpandComposite(node, tpl, baseR, baseC, yw.Params);
                        continue;
                    }
                }

                node.Layout.Widgets.Add(new WidgetPlacementConfig
                {
                    WidgetType = yw.Type,
                    Row = baseR,
                    Col = baseC,
                    RowSpan = spanR,
                    ColSpan = spanC,
                    X = pos.Length > 0 ? pos.First() : null,
                    Y = pos.Length > 1 ? pos.Skip(1).First() : null,
                    Width = size.Length > 0 ? size.First() : null,
                    Height = size.Length > 1 ? size.Skip(1).First() : null,
                    Parameters = yw.Params ?? new Dictionary<string, string>()
                });
            }

            foreach (var kv in yn.Keys)
            {
                if (Enum.TryParse<SoftKeyId>(kv.Key, true, out var keyId))
                {
                    node.SoftKeys[keyId] = new SoftKeyConfig
                    {
                        Label = kv.Value.Label ?? "",
                        Action = kv.Value.Action,
                        Param = kv.Value.Param,
                        NavigateTo = kv.Value.Nav,
                        Style = kv.Value.Style,
                        ActiveWhen = kv.Value.ActiveWhen,
                        EnabledWhen = kv.Value.EnabledWhen,
                        ConfirmText = kv.Value.Confirm
                    };
                }
            }
            cfg.Nodes.Add(node);
        }
        return cfg;
    }

    private static void ExpandComposite(MenuNodeConfig node, YamlCompositeWidget tpl, int offR, int offC, Dictionary<string, string>? args)
    {
        var resolvedArgs = new Dictionary<string, string>(tpl.Defaults, StringComparer.OrdinalIgnoreCase);
        if (args != null)
            foreach (var kv in args) resolvedArgs[kv.Key] = kv.Value;

        foreach (var child in tpl.Widgets)
        {
            var cell = child.Cell ?? Array.Empty<int>();
            var span = child.Span ?? Array.Empty<int>();
            int r = offR + (cell.Length > 0 ? cell.First() : 0);
            int c = offC + (cell.Length > 1 ? cell.Skip(1).First() : 0);
            int rs = span.Length > 0 ? span.First() : 1;
            int cs = span.Length > 1 ? span.Skip(1).First() : 1;

            var prms = new Dictionary<string, string>();
            if (child.Params != null)
            {
                foreach (var kv in child.Params)
                {
                    string val = kv.Value;
                    if (val.StartsWith("@") && resolvedArgs.TryGetValue(val.Substring(1), out var sub))
                        val = sub;
                    prms[kv.Key] = val;
                }
            }

            node.Layout.Widgets.Add(new WidgetPlacementConfig
            {
                WidgetType = child.Type, Row = r, Col = c, RowSpan = rs, ColSpan = cs, Parameters = prms
            });
        }
    }

    public static YamlMenuDoc ToYamlDoc(AppUiConfiguration cfg)
    {
        var doc = new YamlMenuDoc { DeviceName = cfg.DeviceName,
                Initial = cfg.InitialNodeId, ScreenWidth = cfg.ScreenWidth, ScreenHeight = cfg.ScreenHeight };
        foreach (var n in cfg.Nodes)
        {
            var yn = new YamlNode
            {
                Id = n.Id,
                Title = n.Title,
                Parent = n.ParentNodeId,
                Mode = n.Layout.Mode == "Grid" ? null : n.Layout.Mode,
                Grid = $"{n.Layout.Rows}x{n.Layout.Columns}"
            };

            foreach (var w in n.Layout.Widgets)
            {
                bool hasFree = w.X.HasValue || w.Y.HasValue;
                yn.Widgets.Add(new YamlWidget
                {
                    Type = w.WidgetType,
                    Cell = hasFree ? Array.Empty<int>() : new[] { w.Row, w.Col },
                    Span = (!hasFree && (w.RowSpan > 1 || w.ColSpan > 1)) ? new[] { w.RowSpan, w.ColSpan } : Array.Empty<int>(),
                    Pos = hasFree ? new[] { w.X ?? 0, w.Y ?? 0 } : Array.Empty<double>(),
                    Size = (w.Width.HasValue || w.Height.HasValue) ? new[] { w.Width ?? 220, w.Height ?? 130 } : Array.Empty<double>(),
                    Params = w.Parameters.Count > 0 ? w.Parameters : null
                });
            }

            foreach (var kv in n.SoftKeys)
            {
                yn.Keys[kv.Key.ToString()] = new YamlKey
                {
                    Label = kv.Value.Label,
                    Action = kv.Value.Action,
                    Param = kv.Value.Param,
                    Nav = kv.Value.NavigateTo,
                    Style = kv.Value.Style,
                    ActiveWhen = kv.Value.ActiveWhen,
                    EnabledWhen = kv.Value.EnabledWhen,
                    Confirm = kv.Value.ConfirmText
                };
            }
            doc.Nodes.Add(yn);
        }
        return doc;
    }

    public static List<string> Lint(AppUiConfiguration cfg)
    {
        var msgs = new List<string>();
        var ids = cfg.Nodes.Select(n => n.Id).ToHashSet();
        var special = new HashSet<string> { "BACK", "NEXT", "PREV" };

        if (!ids.Contains(cfg.InitialNodeId))
            msgs.Add($"[ERR] InitialNodeId '{cfg.InitialNodeId}' не найден.");

        foreach (var n in cfg.Nodes)
        {
            if (!string.IsNullOrEmpty(n.ParentNodeId) && !ids.Contains(n.ParentNodeId))
                msgs.Add($"[ERR] '{n.Id}': несуществующий Parent '{n.ParentNodeId}'.");

            bool isFree = n.Layout.Mode.Equals("Free", StringComparison.OrdinalIgnoreCase);
            foreach (var w in n.Layout.Widgets)
            {
                if (!isFree && !w.X.HasValue && (w.Row < 0 || w.Row >= n.Layout.Rows || w.Col < 0 || w.Col >= n.Layout.Columns))
                    msgs.Add($"[ERR] '{n.Id}': '{w.WidgetType}' в [{w.Row},{w.Col}] вне сетки {n.Layout.Rows}x{n.Layout.Columns}.");
            }

            foreach (var sk in n.SoftKeys)
                if (!string.IsNullOrEmpty(sk.Value.NavigateTo) && !special.Contains(sk.Value.NavigateTo) && !ids.Contains(sk.Value.NavigateTo))
                    msgs.Add($"[ERR] '{n.Id}' [{sk.Key}]: битый переход на '{sk.Value.NavigateTo}'.");
        }
        if (msgs.Count == 0) msgs.Add("[OK] Ошибок валидации не найдено.");
        return msgs;
    }
}
