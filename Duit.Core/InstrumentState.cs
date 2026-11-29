using System;
using System.Collections.Generic;

namespace Duit
{
    public class InstrumentState
    {
        private readonly IDeviceTransport _transport;
        public IDeviceTransport Transport => _transport;

        public TerminalType Terminal { get; set; } = TerminalType.Voltage600V;
        public int RangeIdx { get; set; } = 1;
        public DetectorMode Detector { get; set; } = DetectorMode.TrueRMS;
        public PhasePairMode PhasePair { get; set; } = PhasePairMode.Uout_Iout;
        public bool IsHold { get; set; }

        public MetricType[] ActiveSlots { get; } =
            { MetricType.PhaseAngle, MetricType.CosPhi, MetricType.PowerP, MetricType.ThirdHarmonic };
        public int SelectedSlotIndex { get; set; }
        public int SlotGroupIndex { get; set; }

        public float OffsetI01 { get; set; }
        public float PhaseI01 { get; set; }
        public float OffsetU2 { get; set; }
        public float PhaseU2 { get; set; }
        public double ClampRatio { get; set; } = 1.0;

        public float PsuTargetVoltage { get; set; } = 24.0f;
        public float PsuTargetCurrent { get; set; } = 1.5f;
                private DateTime _dischargeUntilUtc = DateTime.MinValue;
        private double _dischargePeakU;

        public bool IsDischarging
        {
            get
            {
                double rem = (_dischargeUntilUtc - DateTime.UtcNow).TotalSeconds;
                if (rem > 0)
                {
                    SetTag("CapDischargeActive", 1);
                    SetTag("CapDischargeSec", Math.Round(rem, 1));
                    return true;
                }
                if (GetTag("CapDischargeActive", 0) > 0.5)
                {
                    SetTag("CapDischargeActive", 0);
                    SetTag("CapDischargeSec", 0);
                }
                return false;
            }
        }

        public double ResidualCapVoltage
        {
            get
            {
                double rem = (_dischargeUntilUtc - DateTime.UtcNow).TotalSeconds;
                if (rem <= 0) return 0;
                // Экспоненциальный спад напряжения разряда с 4.0 с до безопасного порога < 36 В
                double ratio = Math.Clamp(rem / 4.0, 0.0, 1.0);
                return Math.Round(_dischargePeakU * Math.Pow(ratio, 1.6), 1);
            }
        }

        public void TriggerFilterDischargeIfNeeded()
        {
            bool capOn = GetTag("CapFilter", 0) > 0.5;
            double uSet = Math.Max(PsuTargetVoltage, 15.0);
            if (capOn)
            {
                double dur = uSet > 36.0 ? 4.5 : 2.5;
                _dischargePeakU = uSet;
                _dischargeUntilUtc = DateTime.UtcNow.AddSeconds(dur);
                SetTag("CapDischargeActive", 1);
                SetTag("CapDischargeSec", dur);
            }
        }

        public bool PsuEnabled { get; set; }
        public byte RelayTestMode { get; set; }
        public double KRetValue { get; set; } = 0.965;

        public event Action? StateChanged;
        public event Action<string, double>? TagChanged;
        public Dictionary<string, double> Tags { get; } = new(StringComparer.OrdinalIgnoreCase);

        public RangeConfig CurrentRange => InstrumentRanges.All[Terminal][Math.Clamp(RangeIdx, 0, InstrumentRanges.All[Terminal].Count - 1)];

        public InstrumentState(IDeviceTransport transport) => _transport = transport;

                public double GetTag(string? name, double def = 0.0, BareMetalTelemetry tel = default)
        {
            if (string.IsNullOrWhiteSpace(name)) return def;
            double u = PsuEnabled ? tel.PsuActualVoltage : tel.MainTrueRms;
            double i = PsuEnabled ? tel.PsuActualCurrent : tel.RefCurrentIout;
            double rad = tel.PhaseUoutIout * Math.PI / 180.0;
            double z = i > 0.0005 ? (u / i) : 0.0;

            switch (name.Trim().ToLowerInvariant())
            {
                case "voltage": case "u": case "uout": return u;
                case "current": case "i": case "iout": return i;
                case "scaledcurrent": return i * ClampRatio;
                case "clampratio": return ClampRatio;
                case "offsetu2": return OffsetU2;
                case "phaseu2": return PhaseU2;
                case "impedancedz": case "z": return z;
                case "resistancer": case "r": return z * Math.Cos(rad);
                case "reactancex": case "x": return z * Math.Sin(rad);
                case "cosphi": return Math.Cos(rad);
                case "powers": return u * i;
                case "powerp": return u * i * Math.Cos(rad);
                case "powerq": return u * i * Math.Sin(rad);
                case "maintruerms": return tel.MainTrueRms;
                case "mainfirstharmonic": return tel.MainFirstHarmonic;
                case "frequency": case "freq": return tel.Frequency > 0 ? tel.Frequency : 50.0;
                case "phaseangle": case "phi": return tel.PhaseUoutIout;
                case "thirdharmonicpct": case "h3": return tel.ThirdHarmonicPct;
                case "psuactualvoltage": return tel.PsuActualVoltage;
                case "psuactualcurrent": return tel.PsuActualCurrent;
                case "relaytimems": case "triptimems": return tel.RelayTimeMs;
                case "relaycontactstate": return tel.RelayContactState;
                case "psutargetvoltage": case "psuvoltageset": return PsuTargetVoltage;
                case "psutargetcurrent": case "psucurrentlimit": return PsuTargetCurrent;
                case "psuenabled": return PsuEnabled ? 1.0 : 0.0;
                case "ishold": case "hold": return IsHold ? 1.0 : 0.0;
                case "terminal": return (int)Terminal;
                case "detector": return (int)Detector;
                case "rangeidx": return RangeIdx;
                case "kretvalue": return KRetValue;

                case "isac": return GetTag("IsDc", 0, tel) < 0.5 ? 1.0 : 0.0;
                case "rangeac10": return GetTag("IsDc", 0, tel) < 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 0 ? 1.0 : 0.0;
                case "rangeac50": return GetTag("IsDc", 0, tel) < 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 1 ? 1.0 : 0.0;
                case "rangeac100": return GetTag("IsDc", 0, tel) < 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 2 ? 1.0 : 0.0;
                case "rangeac200": return GetTag("IsDc", 0, tel) < 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 3 ? 1.0 : 0.0;
                case "rangeac300": return GetTag("IsDc", 0, tel) < 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 4 ? 1.0 : 0.0;
                case "rangedc14": return GetTag("IsDc", 0, tel) > 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 0 ? 1.0 : 0.0;
                case "rangedc70": return GetTag("IsDc", 0, tel) > 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 1 ? 1.0 : 0.0;
                case "rangedc140": return GetTag("IsDc", 0, tel) > 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 2 ? 1.0 : 0.0;
                case "rangedc280": return GetTag("IsDc", 0, tel) > 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 3 ? 1.0 : 0.0;
                case "rangedc420": return GetTag("IsDc", 0, tel) > 0.5 && Math.Round(GetTag("WindingIdx", 0, tel)) == 4 ? 1.0 : 0.0;

                default: return Tags.TryGetValue(name.Trim(), out var v) ? v : def;
            }
        }


        public void SetTag(string? name, double value)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            switch (name.Trim().ToLowerInvariant())
            {
                case "clampratio": ClampRatio = Math.Clamp(value, 0.001, 10000.0); StateChanged?.Invoke(); return;
                case "offsetu2": OffsetU2 = (float)value; SyncHardware(); return;
                case "phaseu2": PhaseU2 = (float)value; SyncHardware(); return;
                case "psutargetvoltage": case "psuvoltageset": PsuTargetVoltage = (float)value; SyncHardware(); return;
                case "psutargetcurrent": case "psucurrentlimit": PsuTargetCurrent = (float)value; SyncHardware(); return;
                case "psuenabled": PsuEnabled = value != 0; SyncHardware(); return;
                case "ishold": case "hold": IsHold = value != 0; SyncHardware(); return;
                case "terminal": Terminal = (TerminalType)Math.Clamp((int)value, 0, 3); SyncHardware(); return;
                case "detector": Detector = (DetectorMode)Math.Clamp((int)value, 0, 2); SyncHardware(); return;
                case "rangeidx": RangeIdx = (int)value; SyncHardware(); return;
                default: Tags[name.Trim()] = value; TagChanged?.Invoke(name.Trim(), value); StateChanged?.Invoke(); return;
            }
        }

        public void CycleSlotGroup()
        {
            SlotGroupIndex = (SlotGroupIndex + 1) % 3;
            if (SlotGroupIndex == 0)
            {
                ActiveSlots[0] = MetricType.PhaseAngle; ActiveSlots[1] = MetricType.CosPhi;
                ActiveSlots[2] = MetricType.PowerP; ActiveSlots[3] = MetricType.ThirdHarmonic;
            }
            else if (SlotGroupIndex == 1)
            {
                ActiveSlots[0] = MetricType.ImpedanceZ; ActiveSlots[1] = MetricType.ResistanceR;
                ActiveSlots[2] = MetricType.ReactanceX; ActiveSlots[3] = MetricType.PowerQ;
            }
            else
            {
                ActiveSlots[0] = MetricType.PowerS; ActiveSlots[1] = MetricType.FirstHarmonic;
                ActiveSlots[2] = MetricType.ReturnRatio; ActiveSlots[3] = MetricType.Frequency;
            }
            StateChanged?.Invoke();
        }

        public void SyncHardware()
        {
            _transport.SendCommand(new UiCommandPacket
            {
                TerminalId = (byte)Terminal, RangeIndex = (byte)RangeIdx, DetectorMode = (byte)Detector,
                OffsetI01 = OffsetI01, PhaseI01 = PhaseI01, OffsetU2 = OffsetU2, PhaseU2 = PhaseU2,
                PsuTargetVoltage = PsuTargetVoltage, PsuTargetCurrent = PsuTargetCurrent,
                PsuOutputEnable = (byte)(PsuEnabled ? 1 : 0), RelayTestCommand = RelayTestMode
            });
            StateChanged?.Invoke();
        }

        public bool EvaluateCondition(string? expr, string currentNodeId) =>
            ConditionEvaluator.Evaluate(expr, this, currentNodeId, _transport.LatestTelemetry);
    }
}
