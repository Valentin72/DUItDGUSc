namespace Duit.DwinKit;

public static class IclFile
{
    public static void Write(string path, List<(byte[] Jpg, int W, int H)> items)
    {
        int headerSize = 16 + items.Count * 4;
        int dataLen = items.Sum(it => Align4(10 + it.Jpg.Length));
        var buf = new byte[headerSize + dataLen];
        System.Text.Encoding.ASCII.GetBytes("DGUS_3").CopyTo(buf, 0);
        Be.W32(buf, 8, (uint)(buf.Length - 8));
        Be.Set(buf, 12, 0x04); Be.Set(buf, 13, 0x00);
        Be.Set(buf, 14, (byte)Math.Max(0, items.Count - 1)); Be.Set(buf, 15, 0x00);
        int cur = headerSize;
        for (int i = 0; i < items.Count; i++)
        {
            Be.W32(buf, 16 + i * 4, (uint)cur);
            var (jpg, w, h) = items[i];
            Be.W16(buf, cur, Be.ClampU(w)); Be.W16(buf, cur + 2, Be.ClampU(h));
            Be.Set(buf, cur + 4, 0x02); Be.Set(buf, cur + 5, 0x72);
            Be.W32(buf, cur + 6, (uint)jpg.Length);
            jpg.CopyTo(buf, cur + 10);
            cur += Align4(10 + jpg.Length);
        }
        ushort crc = Be.Crc16(buf, 8, buf.Length);
        buf[6] = (byte)(crc & 0xFF); buf[7] = (byte)(crc >> 8);
        File.WriteAllBytes(path, buf);
    }

    public static List<(int W, int H, byte[] Jpg)> Read(byte[] b)
    {
        var res = new List<(int, int, byte[])>();
        if (b.Length < 20) return res;
        int count = Be.At(b, 14) + 1;
        for (int i = 0; i < count; i++)
        {
            int off = (int)Be.U32(b, 16 + i * 4);
            if (off <= 0 || off + 10 > b.Length) continue;
            int w = Be.U16(b, off), h = Be.U16(b, off + 2);
            int len = (int)Be.U32(b, off + 6);
            if (len <= 0 || off + 10 + len > b.Length) continue;
            var jpg = new byte[len];
            Array.Copy(b, off + 10, jpg, 0, len);
            res.Add((w, h, jpg));
        }
        return res;
    }

    public static bool CrcOk(byte[] b)
    {
        ushort stored = (ushort)(Be.At(b, 6) | (Be.At(b, 7) << 8));
        return stored == Be.Crc16(b, 8, b.Length);
    }

    private static int Align4(int n) => (n + 3) & ~3;
}