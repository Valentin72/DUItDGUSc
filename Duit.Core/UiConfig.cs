using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Duit
{
    public enum SoftKeyId
    {
        L1, L2, L3, L4, L5,
        R1, R2, R3, R4, R5,
        Tab1, Tab2, Tab3, Tab4, Tab5
    }

    public class AppUiConfiguration
    {
        public string InitialNodeId { get; set; } = "Combined.Main";
        public int ScreenWidth { get; set; } = 1024;
        public int ScreenHeight { get; set; } = 600;
        public string DeviceName { get; set; } = "DUItDGUSc HMI";
		public string? HeaderStatusTemplate { get; set; } = "U сети = {RefVoltageUout:F0} В";
        public List<MenuNodeConfig> Nodes { get; set; } = new();
		
    }

    public class MenuNodeConfig
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string? ParentNodeId { get; set; }
        public ScreenLayoutConfig Layout { get; set; } = new();
        public Dictionary<SoftKeyId, SoftKeyConfig> SoftKeys { get; set; } = new();
    }

    public class ScreenLayoutConfig
    {
        public string Mode { get; set; } = "Grid";
        public int Rows { get; set; } = 1;
        public int Columns { get; set; } = 1;
        public List<WidgetPlacementConfig> Widgets { get; set; } = new();
    }

    public class WidgetPlacementConfig
    {
        public string WidgetType { get; set; } = "";
        public int Row { get; set; } = 0;
        public int Col { get; set; } = 0;
        public int RowSpan { get; set; } = 1;
        public int ColSpan { get; set; } = 1;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? X { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Y { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Width { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Height { get; set; }

        public Dictionary<string, string> Parameters { get; set; } = new();
    }

    public class SoftKeyConfig
    {
        public string Label { get; set; } = "";
        public string? Action { get; set; }
        public string? Param { get; set; }
        public string? NavigateTo { get; set; }
        public string? Style { get; set; }
        public string? ActiveWhen { get; set; }
        public string? EnabledWhen { get; set; }
        public string? ConfirmText { get; set; }
        public string? ConfirmWhen { get; set; }
    }
}
