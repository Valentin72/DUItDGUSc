using System;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public class PcEmulatorTransport : IDeviceTransport
    {
        private readonly Random _rnd = new();
        private CancellationTokenSource? _cts;
        private UiCommandPacket _cmd;
        private uint _counter;

        public double SimLoadRatio { get; set; } = 0.384;
        public double SimFrequency { get; set; } = 50.00;
        public double SimHarm3Pct { get; set; } = 2.4;
        public double SimPhaseUI { get; set; } = 24.5;
        public double SimPhaseIExt { get; set; } = -12.3;
        public double SimPhaseUExt { get; set; } = 41.8;
        public bool SimulateLinkLoss { get; set; } = false;

        public bool IsConnected { get; private set; }
        public BareMetalTelemetry LatestTelemetry { get; private set; }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            Task.Run(() => EmulationLoop(_cts.Token));
        }

        private async Task EmulationLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try { await Task.Delay(25, token); }
                catch (OperationCanceledException) { break; }

                if (SimulateLinkLoss) { IsConnected = false; continue; }
                IsConnected = true;

                double maxVal = _cmd.TerminalId switch
                {
                    0 => _cmd.RangeIndex == 0 ? 6.0 : 600.0,
                    1 => _cmd.RangeIndex == 0 ? 1.0 : 10.0,
                    2 => _cmd.RangeIndex == 0 ? 0.01 : (_cmd.RangeIndex == 1 ? 0.1 : 2.0),
                    3 => _cmd.RangeIndex == 0 ? 30.0 : (_cmd.RangeIndex == 1 ? 300.0 : 3000.0),
                    _ => 600.0
                };

                double lsd = maxVal / 1000.0;
                double offset = (_cmd.TerminalId == 2) ? (_cmd.RangeIndex == 2 ? _cmd.OffsetU2 : _cmd.OffsetI01) : 0.0;
                double h1 = Math.Max(0, maxVal * SimLoadRatio - offset + (_rnd.NextDouble() - 0.5) * (lsd * 2.5));
                double h3Ratio = SimHarm3Pct / 100.0;
                double rms = h1 * Math.Sqrt(1.0 + h3Ratio * h3Ratio);

                bool psuOn = _cmd.PsuOutputEnable == 1;
                float psuV = psuOn ? (float)(_cmd.PsuTargetVoltage + (_rnd.NextDouble() - 0.5) * 0.02) : 0f;
                float psuI = psuOn ? (float)Math.Min(_cmd.PsuTargetCurrent, psuV / 12.0) : 0f;

                LatestTelemetry = new BareMetalTelemetry
                {
                    MainTrueRms = (float)rms,
                    MainFirstHarmonic = (float)h1,
                    MainMeanRectified = (float)(h1 * (1.0 + h3Ratio * 0.33)),
                    ThirdHarmonicPct = (float)SimHarm3Pct,
                    Frequency = (float)(SimFrequency + (_rnd.NextDouble() - 0.5) * 0.01),
                    PhaseUoutIout = (float)(SimPhaseUI + (_rnd.NextDouble() - 0.5) * 0.06),
                    PhaseIoutExt = (float)(SimPhaseIExt - _cmd.PhaseI01 + (_rnd.NextDouble() - 0.5) * 0.06),
                    PhaseUoutExt = (float)(SimPhaseUExt - _cmd.PhaseU2 + (_rnd.NextDouble() - 0.5) * 0.06),
                    RefVoltageUout = 230.45f,
                    RefCurrentIout = 5.00f,
                    PsuActualVoltage = psuV,
                    PsuActualCurrent = psuI,
                    RelayTimeMs = _cmd.RelayTestCommand > 0 ? 18.4f : 0f,
                    RelayContactState = (byte)(psuV > 12.0f ? 1 : 0),
                    StatusFlags = (byte)((rms > maxVal ? 1 : 0) | (psuOn && psuI >= _cmd.PsuTargetCurrent ? 4 : 0)),
                    PacketCounter = ++_counter
                };
            }
        }

        public void SendCommand(UiCommandPacket cmd) => _cmd = cmd;
        public void Dispose() => _cts?.Cancel();
    }
}
