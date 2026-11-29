using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using Duit;

namespace UISeeker.Services
{
    public sealed class DwinSerialMirrorService : IDisposable
    {
        private readonly record struct VpBinding(ushort Vp, bool IsFloat);
        private SerialPort? _port;
        private readonly object _sync = new();
        private readonly Dictionary<ushort, uint> _lastRaw = new();
        private readonly Dictionary<string, VpBinding> _tagMap = new(StringComparer.OrdinalIgnoreCase);
        private int _lastPage = -1;

        public bool IsConnected => _port != null && _port.IsOpen;
        public string PortName { get; private set; } = "";
        public DwinSerialMirrorService() => ReloadTagMap();

        public void ReloadTagMap()
        {
            _tagMap.Clear();
            foreach (var r in ModbusRegisterLoader.Load())
            {
                if (string.IsNullOrWhiteSpace(r.Tag)) continue;
                try { _tagMap[r.Tag.Trim()] = new VpBinding(DwinVpMap.ToVp(r.Addr), (r.Type ?? "").Contains("float", StringComparison.OrdinalIgnoreCase)); } catch { }
            }
                        (string Tag, ushort Vp)[] local = {
                ("Voltage", 0x7800), ("Current", 0x7802), ("Resistance", 0x7804), ("NetState", 0x7806), ("AmpRange", 0x7808),
                ("OhmStatus", 0x780A), ("UmaxLimit", 0x780C), ("ImaxLimit", 0x780E), ("BaudRateIdx", 0x7810), ("Backlight", 0x7812)
            };
            foreach (var (t, v) in local) _tagMap[t] = new VpBinding(v, false);
        }

        public static string[] GetAvailablePorts() => SerialPort.GetPortNames().OrderBy(p => p.Length).ThenBy(p => p).ToArray() is { Length: > 0 } l ? l : new[] { "COM15" };

        public bool Connect(string portName, int baudRate = 115200)
        {
            Disconnect(); ReloadTagMap();
            try
            {
                var sp = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One) { ReadTimeout = 150, WriteTimeout = 150 };
                sp.Open();
                lock (_sync) { _port = sp; PortName = portName; _lastRaw.Clear(); _lastPage = -1; }
                return true;
            }
            catch { return false; }
        }

        public void Disconnect()
        {
            lock (_sync) { try { _port?.Close(); _port?.Dispose(); } catch { } _port = null; PortName = ""; _lastRaw.Clear(); _lastPage = -1; }
        }

        public void SwitchPage(int pageId)
        {
            if (!IsConnected || pageId < 0 || pageId == _lastPage) return;
            _lastPage = pageId;
            SendFrame(new byte[] { 0x01, 0x10, 0x00, 0x84, 0x00, 0x02, 0x04, 0x5A, 0x01, 0x00, (byte)pageId });
        }

        public void SyncVideo(ushort vp, bool play, ushort iclId = 42)
        {
            if (!IsConnected) return;
            SendFrame(new byte[] { 0x01, 0x10, (byte)(vp >> 8), (byte)(vp & 0xFF), 0x00, 0x04, 0x08, 0x5A, play ? (byte)1 : (byte)0, (byte)(iclId >> 8), (byte)(iclId & 0xFF), 0, 0, 0, 0 });
        }

        public void SyncTag(string tag, double value)
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(tag) || !_tagMap.TryGetValue(tag.Trim(), out var b)) return;
            if (b.IsFloat)
            {
                uint bits = BitConverter.SingleToUInt32Bits((float)value);
                if (_lastRaw.TryGetValue(b.Vp, out var prev) && prev == bits) return;
                _lastRaw[b.Vp] = bits;
                SendFrame(new byte[] { 0x01, 0x10, (byte)(b.Vp >> 8), (byte)(b.Vp & 0xFF), 0x00, 0x02, 0x04, (byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)(bits & 0xFF) });
            }
            else
            {
                ushort w = unchecked((ushort)(short)Math.Clamp(Math.Round(value), short.MinValue, ushort.MaxValue));
                if (_lastRaw.TryGetValue(b.Vp, out var prev) && prev == w) return;
                _lastRaw[b.Vp] = w;
                SendFrame(new byte[] { 0x01, 0x10, (byte)(b.Vp >> 8), (byte)(b.Vp & 0xFF), 0x00, 0x01, 0x02, (byte)(w >> 8), (byte)(w & 0xFF) });
            }
        }

        public void SyncAllFromState(InstrumentState state) { if (IsConnected) foreach (var kv in _tagMap) SyncTag(kv.Key, state.GetTag(kv.Key, 0)); }

        private void SendFrame(byte[] payload)
        {
            lock (_sync)
            {
                if (_port == null || !_port.IsOpen) return;
                try
                {
                    ushort crc = 0xFFFF;
                    foreach (byte b in payload) { crc ^= b; for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1); }
                    var pkt = new byte[payload.Length + 2]; Buffer.BlockCopy(payload, 0, pkt, 0, payload.Length);
                    pkt[^2] = (byte)(crc & 0xFF); pkt[^1] = (byte)((crc >> 8) & 0xFF);
                    _port.DiscardInBuffer(); _port.Write(pkt, 0, pkt.Length); System.Threading.Thread.Sleep(6);
                }
                catch { }
            }
        }
        public void Dispose() => Disconnect();
    }
}