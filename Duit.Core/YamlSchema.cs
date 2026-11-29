using System;
using System.Collections.Generic;

namespace Duit
{
    public class YamlMenuDoc
    {
        public string? DeviceName { get; set; }
        public string? Initial { get; set; }
        public int? ScreenWidth { get; set; }
        public int? ScreenHeight { get; set; }
        public List<YamlNode> Nodes { get; set; } = new();
    }

    public class YamlNode
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Parent { get; set; }
        public string? Mode { get; set; }
        public string Grid { get; set; } = "1x1";
        public List<YamlWidget> Widgets { get; set; } = new();
        public Dictionary<string, YamlKey> Keys { get; set; } = new();
    }

    public class YamlWidget
    {
        public string Type { get; set; } = "";
        public int[] Cell { get; set; } = Array.Empty<int>();
        public int[] Span { get; set; } = Array.Empty<int>();
        public double[] Pos { get; set; } = Array.Empty<double>();
        public double[] Size { get; set; } = Array.Empty<double>();
        public Dictionary<string, string>? Params { get; set; }
    }

    public class YamlKey
    {
        public string? Label { get; set; }
        public string? Action { get; set; }
        public string? Param { get; set; }
        public string? Nav { get; set; }
        public string? Style { get; set; }
        public string? ActiveWhen { get; set; }
        public string? EnabledWhen { get; set; }
        public string? Confirm { get; set; }
        public string? ConfirmWhen { get; set; }
    }

    public class YamlCompositeWidget
    {
        public string Name { get; set; } = "";
        public string Title { get; set; } = "";
        public string Grid { get; set; } = "1x1";
        public Dictionary<string, string> Defaults { get; set; } = new();
        public List<YamlWidget> Widgets { get; set; } = new();
    }
}
