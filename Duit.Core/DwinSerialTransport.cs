using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Threading;

namespace Duit
{
    public sealed class DwinSerialTransport : IDeviceTransport
    {
        private SerialPort? _port;
        private Thread? _worker;
        private volatile bool _running;
        private InstrumentState? _state;
        private List<ModbusTagEntry> _regs = new();
        private readonly Dictionary<ushort, ModbusTagEntry> _vpToReg = new();
        private readonly Dictionary<ushort, short> _lastSent = new();
        private BareMetalTelemetry _telemetry = new() { Frequency = 50f };
        private double _scopePhase;
        private const double ScopeFullScaleVolts = 300.0;
        private const int ScopePointsPerPeriod = 64;
        private const int ScopePointsPerTick = 8;

        public string PortName { get; set; } = "COM15";
        public int BaudRate { get; set; } = 115200;
        public bool TestSweepEnabled { get; set; } = false;
        public string LastRxHex { get; private set; } = "";
        public string LastTxHex { get; private set; } = "";
        public string LastError { get; private set; } = "";

        public bool IsConnected => _port != null && _port.IsOpen;
        public BareMetalTelemetry LatestTelemetry => _telemetry;

        public void BindState(InstrumentState state, string? regsPath = null)
        {
            _state = state;
            _regs = string.IsNullOrEmpty(regsPath)
                ? ModbusRegisterLoader.Load()
                : ModbusRegisterLoader.Load(regsPath);
            _vpToReg.Clear();
            foreach (var r in _regs)
                _vpToReg[DwinVpMap.ToVp(r.Addr)] = r;
        }

        public void Start()
        {
            Stop();
            LastError = "";
            try
            {
                _lastSent.Clear();
                _port = new SerialPort(PortName, BaudRate, Parity.None, 8, StopBits.One)
                {
                    ReadTimeout = 50,
                    WriteTimeout = 200
                };
                _port.Open(); try { byte[] mute = { 0x5A, 0xA5, 0x07, 0x82, 0x00, 0x80, 0x5A, 0x00, 0x00, 0x34 }; _port.Write(mute, 0, mute.Length); } catch { }
                _running = true;
                _worker = new Thread(Loop) { IsBackground = true, Name = "DwinRs485Worker" };
                _worker.Start();
            }
            catch (Exception ex)
            {
                Stop();
                LastError = ex.Message;
            }
        }

        public void Stop()
        {
            _running = false;
            try { _port?.Close(); } catch { }
            try { _port?.Dispose(); } catch { }
            _port = null;
        }

        public void WriteVp(ushort vp, short value)
        {
            if (_port == null || !_port.IsOpen) return;
            byte[] pkt = new byte[8];
            pkt[0] = 0x5A; pkt[1] = 0xA5;
            pkt[2] = 0x05; pkt[3] = 0x82;
            BinaryPrimitives.WriteUInt16BigEndian(pkt.AsSpan(4, 2), vp);
            BinaryPrimitives.WriteInt16BigEndian(pkt.AsSpan(6, 2), value);
            try
            {
                _port.Write(pkt, 0, pkt.Length);
                LastTxHex = BitConverter.ToString(pkt).Replace("-", " ");
            }
            catch { }
        }

        public void WriteTag(string tag, double val)
        {
            UpdateTelemetry(tag, val);
            var reg = _regs.FirstOrDefault(r => r.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));
            if (reg == null) return;
            ushort vp = DwinVpMap.ToVp(reg.Addr);
            short raw = DwinVpMap.ToRaw(val, DwinVpMap.Scale(reg));
            WriteVp(vp, raw);
            _lastSent[vp] = raw;
        }

        private void UpdateTelemetry(string tag, double val)
        {
            switch (tag.ToLowerInvariant())
            {
                case "voltage": _telemetry.MainTrueRms = _telemetry.PsuActualVoltage = (float)val; break;
                case "current": _telemetry.RefCurrentIout = _telemetry.PsuActualCurrent = (float)val; break;
                case "phaseangle": _telemetry.PhaseUoutIout = (float)val; break;
                case "frequency": _telemetry.Frequency = (float)val; break;
                case "relaytimems": _telemetry.RelayTimeMs = (float)val; break;
                case "relaycontactstate": _telemetry.RelayContactState = (byte)(val > 0.5 ? 1 : 0); break;
            }
        }

        public void SendCommand(UiCommandPacket cmd) { }

        private void Loop()
        {
            var rxBuf = new List<byte>(128);
            byte[] tmp = new byte[64];

            while (_running && _port != null && _port.IsOpen)
            {
                try
                {
                    int n = _port.BytesToRead;
                    if (n > 0)
                    {
                        int read = _port.Read(tmp, 0, Math.Min(n, tmp.Length));
                        for (int i = 0; i < read; i++) rxBuf.Add(tmp[i]);
                        ParseIncomingFrames(rxBuf);
                    }
                }
                catch { }

                if (_state != null && _port != null && _port.IsOpen)
                {
                    short reqPage = (short)_state.GetTag("DwinPage", -1);
                    if (reqPage >= 0 && (!_lastSent.TryGetValue(0x0084, out var prevP) || prevP != reqPage))
                    {
                        byte[] pCmd = { 0x5A, 0xA5, 0x07, 0x82, 0x00, 0x84, 0x5A, 0x01, 0x00, (byte)reqPage };
                        try { _port.Write(pCmd, 0, pCmd.Length); _lastSent[0x0084] = reqPage; } catch { }
                    }

                    short reqLed = (short)_state.GetTag("DwinLed", -1);
                    if (reqLed >= 0 && (!_lastSent.TryGetValue(0x0082, out var prevL) || prevL != reqLed))
                    {
                        byte[] lCmd = { 0x5A, 0xA5, 0x05, 0x82, 0x00, 0x82, (byte)Math.Clamp((int)reqLed, 0, 100), 0x10 };
                        try { _port.Write(lCmd, 0, lCmd.Length); _lastSent[0x0082] = reqLed; } catch { }
                    }

                    short reqBeep = (short)_state.GetTag("DwinBeep", 0);
                    if (reqBeep > 0)
                    {
                        byte[] bCmd = { 0x5A, 0xA5, 0x05, 0x82, 0x00, 0xA0, 0x00, (byte)Math.Clamp((int)reqBeep, 1, 255) };
                        try { _port.Write(bCmd, 0, bCmd.Length); _state.SetTag("DwinBeep", 0); } catch { }
                    }

                    StreamScopePoints();

                    foreach (var r in _regs)
                    {
                        ushort vp = DwinVpMap.ToVp(r.Addr);
                        short raw = DwinVpMap.ToRaw(_state.GetTag(r.Tag, 0.0, _telemetry), DwinVpMap.Scale(r));

                        if (!_lastSent.TryGetValue(vp, out short prev) || prev != raw)
                        {
                            WriteVp(vp, raw);
                            _lastSent[vp] = raw;
                        }
                    }
                }

                Thread.Sleep(80);
            }
        }

        private void ParseIncomingFrames(List<byte> buf)
        {
            while (buf.Count >= 6)
            {
                if (buf[0] != 0x5A || buf[1] != 0xA5)
                {
                    buf.RemoveAt(0);
                    continue;
                }
                int len = buf[2];
                if (buf.Count < 3 + len) break;

                byte[] frame = buf.Take(3 + len).ToArray();
                buf.RemoveRange(0, 3 + len);
                LastRxHex = BitConverter.ToString(frame).Replace("-", " ");

                // Ответ тачскрина DWIN: 5A A5 06 83 <VP_Hi> <VP_Lo> 01 <Val_Hi> <Val_Lo>
                if (frame.Length >= 9 && frame[3] == 0x83)
                {
                    ushort vp = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(4, 2));
                    short rawVal = BinaryPrimitives.ReadInt16BigEndian(frame.AsSpan(7, 2));
                    if (!_vpToReg.TryGetValue(vp, out var reg)) continue;
                    if (!reg.Access.Contains('W', StringComparison.OrdinalIgnoreCase))
                    {
                        // Измерение нельзя перезаписать с панели: при следующем цикле вернём фактическое значение.
                        _lastSent.Remove(vp);
                        continue;
                    }
                    _lastSent[vp] = rawVal;
                    if (_state != null)
                    {
                        double val = (double)rawVal / DwinVpMap.Scale(reg);
                        UpdateTelemetry(reg.Tag, val);
                        _state.SetTag(reg.Tag, val);
                    }
                }
            }
        }

        private void StreamScopePoints()
        {
            if (_state == null || _port == null) return;
            double u = _state.GetTag("Voltage", 0.0, _telemetry);
            double h3 = _state.GetTag("ThirdHarmonicPct", 0.0, _telemetry) / 100.0;
            double amp = Math.Clamp(u / ScopeFullScaleVolts, 0.02, 1.0) / (1.0 + Math.Abs(h3));
            var pts = new ushort[ScopePointsPerTick];
            for (int i = 0; i < pts.Length; i++)
            {
                pts[i] = DwinVpMap.CurveSample(amp * (Math.Sin(_scopePhase) + h3 * Math.Sin(3.0 * _scopePhase)));
                _scopePhase = (_scopePhase + 2.0 * Math.PI / ScopePointsPerPeriod) % (2.0 * Math.PI);
            }
            byte[] frame = DwinVpMap.CurveFrame(0, pts);
            try { _port.Write(frame, 0, frame.Length); } catch { }
        }

        public void Dispose() => Stop();
    }
}





