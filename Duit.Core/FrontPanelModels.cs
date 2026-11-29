using System.Collections.Generic;

namespace Duit
{
    public enum BiLedColor : byte
    {
        Off = 0,
        Green = 1,
        Red = 2
    }

    public class FrontPanelConfig
    {
        public string TransportType { get; set; } = "Serial";
        public string PortOrDevice { get; set; } = "COM18";
        public bool AutoConnect { get; set; } = false;
        public string ProfileId { get; set; } = "ip7_hal";
        public Dictionary<int, string> InputMapOverrides => InputMap;

        // Адреса 4-х PCA9535 на плате
        public byte AddrLedBoard0x20 { get; set; } = 0x20; // 8 двухцветных LED (V9..V16)
        public byte AddrMatrix0x21 { get; set; } = 0x21;   // Матрица 8x6 + SrtLED1/2
        public byte AddrMisc0x25 { get; set; } = 0x25;     // Вход[0], LED[1], MT3608[2], Лампа12В[3], 5 двухцвет. LED[4..13]
        public byte AddrEncoder0x26 { get; set; } = 0x26;  // ENCA[0], ENCB[1], ENCSW[2], ENCL1..6[3..8], SUNPU[9..15]

        // Логические входы:
        // 0..47 = Матрица 0x21 (row * 6 + col)
        // 48    = Кнопка энкодера ENCSW (0x26 P0.2)
        // 49    = Отдельная кнопка GPIO1 (0x25 P0.0)
        // 50    = Энкодер ВЛЕВО (ENC-)
        // 51    = Энкодер ВПРАВО (ENC+)
        public Dictionary<int, string> InputMap { get; set; } = new()
        {
            { 0, "L1" }, { 1, "L2" }, { 2, "L3" }, { 3, "L4" }, { 4, "L5" },
            { 6, "R1" }, { 7, "R2" }, { 8, "R3" }, { 9, "R4" }, { 10, "R5" },
            { 12, "Tab1" }, { 13, "Tab2" }, { 14, "Tab3" }, { 15, "Tab4" }, { 16, "Tab5" },
            { 48, "L1" }
        };

        // Логические двухцветные светодиоды (0..13):
        // 0..7   = D3 (0x20): V9..V16
        // 8      = D2 (0x21): SrtLED1/2
        // 9..13  = D4 (0x25): GPIO5..GPIO14
        public Dictionary<int, string> GreenConditionMap { get; set; } = new()
        {
            { 0, "Terminal==0" },
            { 1, "Terminal==1" },
            { 2, "PsuEnabled==true" }
        };

        public Dictionary<int, string> RedConditionMap { get; set; } = new()
        {
            { 2, "IsHold==true" }
        };
    }
}
