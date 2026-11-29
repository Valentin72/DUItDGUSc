using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Duit
{
    // Общая карта для DwinExporter и DwinSerialTransport: обе стороны обязаны давать одинаковые VP и масштабы.
    public static class DwinVpMap
    {
        // 0x1000-0x4FFF занимают буферы 8 каналов Real-Time Curve (DGUS II Guide §2.6), поэтому теги живут выше.
        public const ushort UserVpBase = 0x5000;
        public const ushort ScratchVpBase = 0x7800;
        public const ushort CurveCenter = 2048;
        public const ushort CurveHalfSpan = 2000;
        public const int MaxCurvePointsPerFrame = 100;

        public static ushort ToVp(int modbusAddr)
        {
            if (modbusAddr < 0 || modbusAddr >= ScratchVpBase - UserVpBase)
                throw new ArgumentOutOfRangeException(nameof(modbusAddr), $"Modbus-адрес 0x{modbusAddr:X4} не помещается в пользовательскую зону VP DWIN");
            return (ushort)(UserVpBase + modbusAddr);
        }

        public static int Scale(ModbusTagEntry r)
        {
            if (r.DwinScale is int s && s > 0) return s;
            if (!r.Type.Equals("float32", StringComparison.OrdinalIgnoreCase)) return 1;
            return (r.Unit ?? "").Trim() switch
            {
                "В" or "А" or "Гц" => 100,
                "мс" => 1,
                _ => 10
            };
        }

        public static byte FracDigits(int scale) => scale >= 1000 ? (byte)3 : scale >= 100 ? (byte)2 : scale >= 10 ? (byte)1 : (byte)0;

        public static short ToRaw(double value, int scale) =>
            (short)Math.Clamp(Math.Round(value * scale), short.MinValue, short.MaxValue);

        public static ushort CurveSample(double normalized) =>
            (ushort)Math.Clamp(Math.Round(CurveCenter + Math.Clamp(normalized, -1.0, 1.0) * CurveHalfSpan), 0, 4095);

        // 5A A5 <len> 82 0310 5AA5 01 00 <ch> <n> <data...>  (Guide §7.21.3: "5A A5 0B 82 0310 5AA5 0100 0001 03E8")
        public static byte[] CurveFrame(byte channel, IReadOnlyList<ushort> samples)
        {
            int n = Math.Clamp(samples.Count, 1, MaxCurvePointsPerFrame);
            var f = new byte[12 + n * 2];
            f[0] = 0x5A; f[1] = 0xA5; f[2] = (byte)(9 + n * 2); f[3] = 0x82;
            f[4] = 0x03; f[5] = 0x10; f[6] = 0x5A; f[7] = 0xA5;
            f[8] = 0x01; f[9] = 0x00;
            f[10] = channel; f[11] = (byte)n;
            for (int i = 0; i < n; i++)
                BinaryPrimitives.WriteUInt16BigEndian(f.AsSpan(12 + i * 2, 2), i < samples.Count ? samples[i] : CurveCenter);
            return f;
        }
    }
}
