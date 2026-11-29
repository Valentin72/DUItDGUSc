using System.Collections.Generic;

namespace Duit
{
    public enum ExpanderChipType
    {
        Pca9535_16Bit,
        Pcf8574_8Bit
    }

    public class IoPanelConfig
    {
        public string TransportType { get; set; } = "Serial";
        public string PortOrDevice { get; set; } = "COM3";
        public bool AutoConnect { get; set; } = false;

        public byte ButtonsI2cAddr { get; set; } = 0x20;
        public ExpanderChipType ButtonsChip { get; set; } = ExpanderChipType.Pca9535_16Bit;
        public bool ButtonsActiveLow { get; set; } = true;

        public byte LedsI2cAddr { get; set; } = 0x24;
        public ExpanderChipType LedsChip { get; set; } = ExpanderChipType.Pca9535_16Bit;
        public bool UseAdapterFirmwareLedCmd { get; set; } = true;
        public byte DefaultBrightnessPct { get; set; } = 60;

        public Dictionary<int, string> ButtonMap { get; set; } = new()
        {
            { 0, "L1" }, { 1, "L2" }, { 2, "L3" }, { 3, "L4" }, { 4, "L5" },
            { 5, "R1" }, { 6, "R2" }, { 7, "R3" }, { 8, "R4" }, { 9, "R5" },
            { 10, "Tab1" }, { 11, "Tab2" }, { 12, "Tab3" }, { 13, "Tab4" }, { 14, "Tab5" }
        };

        public Dictionary<int, string> LedConditionMap { get; set; } = new()
        {
            { 0, "Terminal==0" },
            { 1, "Terminal==1" },
            { 2, "PsuEnabled==true" },
            { 3, "IsHold==true" },
            { 4, "Node==dwin.splash" },
            { 5, "Node==dwin.volt" },
            { 6, "Node==dwin.amp" }
        };
    }
}
