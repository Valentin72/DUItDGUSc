using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public sealed class ModbusDeviceTransport : IDeviceTransport
    {
        private readonly ModbusWireClient _wire = new();
        private readonly List<ModbusTagEntry> _entries;
        private readonly ConcurrentQueue<(ModbusTagEntry Entry, double Value)> _writeQueue = new();
        private CancellationTokenSource? _cts;
        private InstrumentState? _boundState;
        private uint _pktCounter;
        private double _lastCapturedReset;

        public ModbusLinkMode Mode { get; set; } = ModbusLinkMode.Tcp;
        public string Endpoint { get; set; } = "127.0.0.1:1502";
        public int BaudRate { get; set; } = 115200;
        public Parity SerialParity { get; set; } = Parity.Even;
        public byte SlaveId { get; set; } = 1;
        public bool SwapFloatWords { get; set; } = false;
        public string LastError { get; private set; } = "";

        public bool IsConnected { get; private set; }
        public BareMetalTelemetry LatestTelemetry { get; private set; }

        public ModbusDeviceTransport(string registersYaml = "registers.yaml") =>
            _entries = ModbusRegisterLoader.Load(registersYaml);

        public void BindState(InstrumentState state)
        {
            _boundState = state;
            state.TagChanged += (t, v) => EnqueueTagWrite(t, v);
        }

        public void Start()
        {
            Stop();
            _cts = new CancellationTokenSource();
            Task.Run(() => PollLoop(_cts.Token));
        }

        public void Stop()
        {
            _cts?.Cancel();
            _wire.Close();
            IsConnected = false;
        }

        public void EnqueueTagWrite(string tagName, double value)
        {
            var entry = _entries.FirstOrDefault(e => e.Tag.Equals(tagName, StringComparison.OrdinalIgnoreCase) && e.Access.Contains('W'));
            if (entry != null) _writeQueue.Enqueue((entry, value));
        }

        public void SendCommand(UiCommandPacket cmd)
        {
            EnqueueTagWrite("PsuVoltageSet", cmd.PsuTargetVoltage);
            EnqueueTagWrite("PsuCurrentLimit", cmd.PsuTargetCurrent);
            EnqueueTagWrite("PsuEnabled", cmd.PsuOutputEnable);
            if (_boundState != null)
            {
                EnqueueTagWrite("IsHold", _boundState.IsHold ? 1 : 0);
                EnqueueTagWrite("DO1", _boundState.GetTag("DO1"));
                EnqueueTagWrite("DO2", _boundState.GetTag("DO2"));
                // RampEnd written via TagChanged
                // RampStep written via TagChanged
                EnqueueTagWrite("VahEnable", _boundState.GetTag("VahEnable"));
            }
        }

        private async Task PollLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (!_wire.IsOpen)
                    {
                        if (Mode == ModbusLinkMode.Tcp)
                        {
                            var parts = Endpoint.Split(':');
                            string host = parts.First().Trim();
                            int port = parts.Length > 1 && int.TryParse(parts.Skip(1).First(), out var p) ? p : 1502;
                            _wire.OpenTcp(host, port);
                        }
                        else _wire.OpenRtu(Endpoint.Trim(), BaudRate, SerialParity);
                        LastError = "";
                    }

                    while (_writeQueue.TryDequeue(out var item))
                        WriteSingleEntry(item.Entry, item.Value);

                    var tel = LatestTelemetry;
                    foreach (var reg in _entries)
                    {
                        double val = ReadSingleEntry(reg);
                        ApplyToTelemetry(ref tel, reg.Tag, val);

                        if (_boundState != null)
                        {
                            if (reg.Tag == "PsuEnabled" && _writeQueue.IsEmpty) _boundState.PsuEnabled = val > 0.5;
                            else if ((reg.Tag == "RampEnable" || reg.Tag == "VahEnable") && _writeQueue.IsEmpty) _boundState.Tags[reg.Tag] = val;
                            else if (!reg.Access.Contains('W')) _boundState.Tags[reg.Tag] = val;
                        }
                    }

                    tel.PacketCounter = ++_pktCounter;
                    LatestTelemetry = tel;
                    IsConnected = true;

                    if (_boundState != null)
                    {
                        bool isRamping = _boundState.GetTag("RampEnable", 0, tel) > 0.5;
                        double curTrip = _boundState.GetTag("TripValue", 0, tel);
                        double curReset = _boundState.GetTag("ResetValue", 0, tel);

                        if (curTrip > 0.0001 && curReset > 0.0001 && Math.Abs(curReset - _lastCapturedReset) > 0.0001) { _lastCapturedReset = curReset;

                        } else if (curReset <= 0.0001) _lastCapturedReset = 0;
                    }
                }
                catch (Exception ex)
                {
                    IsConnected = false;
                    LastError = ex.Message;
                    _wire.Close();
                    try { await Task.Delay(500, token); } catch { break; }
                }

                try { await Task.Delay(60, token); } catch { break; }
            }
        }

        private double ReadSingleEntry(ModbusTagEntry reg)
        {
            byte fn = reg.Kind.ToLowerInvariant() switch { "coil" => 0x01, "discrete" => 0x02, "holding" => 0x03, _ => 0x04 };
            ushort count = (ushort)reg.RegisterCount;
            byte[] pdu = new byte[] { fn, (byte)(reg.Addr >> 8), (byte)(reg.Addr & 0xFF), (byte)(count >> 8), (byte)(count & 0xFF) };
            byte[] resp = _wire.ExecutePdu(SlaveId, pdu);

            if (fn is 0x01 or 0x02) return (resp.Skip(2).FirstOrDefault() & 0x01) != 0 ? 1.0 : 0.0;

            if (reg.Type.Equals("float32", StringComparison.OrdinalIgnoreCase) && resp.Length >= 6)
            {
                var data = resp.AsSpan(2, 4);
                if (!SwapFloatWords) return BinaryPrimitives.ReadSingleBigEndian(data);
                Span<byte> swapped = new byte[] { 0, 0, 0, 0 };
                data.Slice(2, 2).CopyTo(swapped.Slice(0, 2));
                data.Slice(0, 2).CopyTo(swapped.Slice(2, 2));
                return BinaryPrimitives.ReadSingleBigEndian(swapped);
            }

            ushort u16 = resp.Length >= 4 ? BinaryPrimitives.ReadUInt16BigEndian(resp.AsSpan(2, 2)) : (ushort)0;
            return reg.Type.Equals("bool", StringComparison.OrdinalIgnoreCase) ? (u16 != 0 ? 1.0 : 0.0) : u16;
        }

        private void WriteSingleEntry(ModbusTagEntry reg, double val)
        {
            if (reg.Kind.Equals("coil", StringComparison.OrdinalIgnoreCase))
            {
                ushort coilVal = val > 0.5 ? (ushort)0xFF00 : (ushort)0x0000;
                _wire.ExecutePdu(SlaveId, new byte[] { 0x05, (byte)(reg.Addr >> 8), (byte)(reg.Addr & 0xFF), (byte)(coilVal >> 8), (byte)(coilVal & 0xFF) });
                return;
            }

            if (reg.Type.Equals("float32", StringComparison.OrdinalIgnoreCase))
            {
                byte[] raw = new byte[] { 0, 0, 0, 0 };
                BinaryPrimitives.WriteSingleBigEndian(raw, (float)val);
                byte[] payload = new byte[] { 0x10, (byte)(reg.Addr >> 8), (byte)(reg.Addr & 0xFF), 0x00, 0x02, 0x04, 0, 0, 0, 0 };
                if (!SwapFloatWords) raw.CopyTo(payload.AsSpan(6, 4));
                else { raw.AsSpan(2, 2).CopyTo(payload.AsSpan(6, 2)); raw.AsSpan(0, 2).CopyTo(payload.AsSpan(8, 2)); }
                _wire.ExecutePdu(SlaveId, payload);
                return;
            }

            ushort u16 = (ushort)Math.Clamp(Math.Round(val), 0, 65535);
            _wire.ExecutePdu(SlaveId, new byte[] { 0x06, (byte)(reg.Addr >> 8), (byte)(reg.Addr & 0xFF), (byte)(u16 >> 8), (byte)(u16 & 0xFF) });
        }

        private static void ApplyToTelemetry(ref BareMetalTelemetry tel, string tag, double val)
        {
            switch (tag.ToLowerInvariant())
            {
                case "voltage": tel.MainTrueRms = tel.PsuActualVoltage = (float)val; break;
                case "current": tel.RefCurrentIout = tel.PsuActualCurrent = (float)val; break;
                case "phaseangle": tel.PhaseUoutIout = (float)val; break;
                case "frequency": tel.Frequency = (float)val; break;
                case "relaytimems": tel.RelayTimeMs = (float)val; break;
                case "relaycontactstate": tel.RelayContactState = (byte)(val > 0.5 ? 1 : 0); break;
            }
        }

        public void Dispose() => Stop();
    }
}
