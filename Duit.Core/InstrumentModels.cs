using System.Collections.Generic;

namespace Duit
{
    public enum TerminalType { Voltage600V, Current10A, UniversalClamp, RogowskiCoil }
    public enum DetectorMode { TrueRMS, FirstHarmonic, MeanRectified }
    public enum PhasePairMode { Uout_Iout, Iout_External, Uout_External }

    public enum MetricType
    {
        PhaseAngle, CosPhi, PowerS, PowerP, PowerQ,
        ImpedanceZ, ResistanceR, ReactanceX,
        FirstHarmonic, ThirdHarmonic, ReturnRatio, Frequency
    }

    public class RangeConfig
    {
        public string Name { get; set; } = "";
        public double Min { get; set; }
        public double Max { get; set; }
        public string Unit { get; set; } = "";
        public string LcdUnit { get; set; } = "";
        public string Format { get; set; } = "";
        public double Lsd { get; set; }
    }

    public static class InstrumentRanges
    {
        public static readonly Dictionary<TerminalType, List<RangeConfig>> All = new()
        {
            { TerminalType.Voltage600V, new() {
                new() { Name = "6 В", Min = 0.006, Max = 6.0, Unit = "В", LcdUnit = "V", Format = "0.000", Lsd = 0.001 },
                new() { Name = "600 В", Min = 6.0, Max = 600.0, Unit = "В", LcdUnit = "V", Format = "000.00", Lsd = 0.01 }
            }},
            { TerminalType.Current10A, new() {
                new() { Name = "1 А", Min = 0.1, Max = 1.0, Unit = "А", LcdUnit = "A", Format = "0.000", Lsd = 0.001 },
                new() { Name = "10 А", Min = 1.0, Max = 10.0, Unit = "А", LcdUnit = "A", Format = "00.000", Lsd = 0.001 }
            }},
            { TerminalType.UniversalClamp, new() {
                new() { Name = "Iвн 0.01 А", Min = 0.0001, Max = 0.01, Unit = "А", LcdUnit = "A", Format = "0.0000", Lsd = 0.0001 },
                new() { Name = "Iвн 0.1 А", Min = 0.01, Max = 0.1, Unit = "А", LcdUnit = "A", Format = "0.0000", Lsd = 0.0001 },
                new() { Name = "Uвн 2 В", Min = 0.001, Max = 2.0, Unit = "В", LcdUnit = "V", Format = "0.000", Lsd = 0.001 }
            }},
            { TerminalType.RogowskiCoil, new() {
                new() { Name = "30 А", Min = 3.0, Max = 30.0, Unit = "А", LcdUnit = "A", Format = "00.00", Lsd = 0.01 },
                new() { Name = "300 А", Min = 30.0, Max = 300.0, Unit = "А", LcdUnit = "A", Format = "000.0", Lsd = 0.1 },
                new() { Name = "3000 А", Min = 300.0, Max = 3000.0, Unit = "А", LcdUnit = "A", Format = "0000.", Lsd = 1.0 }
            }}
        };
    }
}
