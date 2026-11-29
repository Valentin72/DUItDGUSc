using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public enum I2cOpCode : byte
    {
        Ping = 0x01, Flush = 0x02, Nop = 0x03,
        I2cWrite = 0x10, I2cRead = 0x11,
        SetPwm = 0x20, SetRgb = 0x21, SetWave = 0x22,
        SetLeds = 0x23, ClearOvr = 0x24,
        Ack = 0x80, Nack = 0x81, Data = 0x82
    }

    public interface II2cBus : IDisposable
    {
        bool IsConnected { get; }
        string TransportName { get; }
        event Action<string>? Trace;
        Task WriteAsync(byte addr, byte[] data, CancellationToken ct = default);
        Task<byte[]> ReadAsync(byte addr, byte count, CancellationToken ct = default);
        Task<bool> ProbeAsync(byte addr, CancellationToken ct = default);
    }

    public sealed class I2cFrame
    {
        private const byte Sync1 = 0xAA, Sync2 = 0x55;
        public I2cOpCode Op { get; }
        public byte Seq { get; }
        public byte[] Payload { get; }

        public I2cFrame(I2cOpCode op, byte seq, byte[] payload)
        {
            Op = op; Seq = seq; Payload = payload ?? Array.Empty<byte>();
        }

        public byte[] Encode()
        {
            int len = 2 + Payload.Length;
            byte[] buf = new byte[3 + len + 2];
            buf[0] = Sync1; buf[1] = Sync2; buf[2] = (byte)len;
            buf[3] = (byte)Op; buf[4] = Seq;
            if (Payload.Length > 0) Array.Copy(Payload, 0, buf, 5, Payload.Length);

            ushort crc = 0xFFFF;
            crc = Crc16Update(crc, buf[3]);
            for (int i = 0; i < Payload.Length; i++) crc = Crc16Update(crc, Payload[i]);
            buf[5 + Payload.Length] = (byte)(crc & 0xFF);
            buf[5 + Payload.Length + 1] = (byte)(crc >> 8);
            return buf;
        }

        public static I2cFrame Decode(byte[] raw)
        {
            if (raw.Length < 7 || raw[0] != Sync1 || raw[1] != Sync2) throw new InvalidDataException("bad frame");
            byte len = raw[2];
            if (raw.Length < 3 + len + 2) throw new InvalidDataException("truncated");

            ushort crcActual = (ushort)(raw[3 + len] | (raw[3 + len + 1] << 8));
            ushort crcCalc = Crc16Update(0xFFFF, raw[3]);
            int pl = len - 2;
            for (int i = 0; i < pl; i++) crcCalc = Crc16Update(crcCalc, raw[5 + i]);
            if (crcActual != crcCalc) throw new InvalidDataException("CRC mismatch");

            byte[] payload = new byte[pl];
            if (pl > 0) Array.Copy(raw, 5, payload, 0, pl);
            return new I2cFrame((I2cOpCode)raw[3], raw[4], payload);
        }

        private static ushort Crc16Update(ushort crc, byte data)
        {
            crc ^= (ushort)(data << 8);
            for (int i = 0; i < 8; i++)
                crc = (ushort)((crc & 0x7800) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
            return crc;
        }
    }
}

namespace Duit
{
    public sealed class StubI2cBus : II2cBus
    {
        public bool IsConnected => false;
        public string TransportName => "Disabled";
        public event System.Action<string>? Trace;
        public void Open(string p = "", int b = 115200) { Trace?.Invoke("I2C disabled"); }
        public void Close() { }
        public void Dispose() { }
        public System.Threading.Tasks.Task WriteAsync(byte a, byte[] d, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task<byte[]> ReadAsync(byte a, byte c, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.FromResult(System.Array.Empty<byte>());
        public System.Threading.Tasks.Task<bool> ProbeAsync(byte a, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.FromResult(false);
        public System.Threading.Tasks.Task<(bool Ok, byte[] Data)> TryRequestAsync(I2cOpCode op, byte[] p, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.FromResult((false, System.Array.Empty<byte>()));
        public System.Threading.Tasks.Task<byte[]> RequestAsync(I2cOpCode op, byte[] p, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.FromResult(System.Array.Empty<byte>());
        public System.Threading.Tasks.Task SetLedsAsync(ushort m, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task SetPwmAsync(byte d, System.Threading.CancellationToken ct = default) => System.Threading.Tasks.Task.CompletedTask;
    }
}