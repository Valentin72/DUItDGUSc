using System.Buffers.Binary;
namespace Duit.DwinKit;

public static class Be
{
    public static byte At(byte[] b, int o) => b[o];
    public static void Set(byte[] b, int o, byte v) => b[o] = v;
    public static ushort U16(byte[] b, int o) => BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(o, 2));
    public static short I16(byte[] b, int o) => BinaryPrimitives.ReadInt16BigEndian(b.AsSpan(o, 2));
    public static uint U32(byte[] b, int o) => BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(o, 4));
    public static void W16(byte[] b, int o, ushort v) => BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(o, 2), v);
    public static void W16s(byte[] b, int o, short v) => BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(o, 2), v);
    public static void W32(byte[] b, int o, uint v) => BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(o, 4), v);
    public static byte[] New32() => new byte[32];
    public static int Align4(int n) => (n + 3) & ~3;
    public static ushort ClampU(int v) => (ushort)Math.Clamp(v, 0, 65535);
    public static short ClampS(int v) => (short)Math.Clamp(v, short.MinValue, short.MaxValue);

    public static ushort Crc16(byte[] b, int from, int to)
    {
        ushort c = 0xFFFF;
        for (int i = from; i < to; i++)
        {
            c ^= At(b, i);
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? (ushort)((c >> 1) ^ 0xA001) : (ushort)(c >> 1);
        }
        return c;
    }

    public static ushort Rgb565(byte r, byte g, byte bl) =>
        (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (bl >> 3));

    public static string Hex(byte[] b, int n) =>
        BitConverter.ToString(b, 0, Math.Min(n, b.Length)).Replace("-", " ");
}