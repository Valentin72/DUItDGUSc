namespace Duit.DwinKit;

public static class File14
{
    public const int TableStart = 0x0010;
    public const int DataStart = 0x4000;

    public static void Write(string path, List<List<IDgusRec>> pages)
    {
        int maxEntries = (DataStart - TableStart) / 4;
        var header = new byte[DataStart];
        Be.Set(header, 0, 0x14);
        System.Text.Encoding.ASCII.GetBytes("DGUS_2").CopyTo(header, 1);
        Be.Set(header, 7, 0x10);
        Be.W16(header, 8, (ushort)pages.Count);
        var body = new List<byte>();
        var offsets = new List<int>();
        foreach (var page in pages)
        {
            offsets.Add(DataStart + body.Count);
            foreach (var rec in page) body.AddRange(rec.ToBytes());
            if (page.Count > 0) for (int i = 0; i < 32; i++) body.Add(0xFF);
        }
        int end = DataStart + body.Count;
        for (int i = 0; i < 32; i++) body.Add(0xFF);
        for (int i = 0; i < maxEntries; i++)
        {
            int count = i < pages.Count ? pages[i].Count : 0;
            int addr = count > 0 ? offsets[i] : end;
            Be.W32(header, TableStart + i * 4, ((uint)count << 24) | ((uint)addr & 0x00FFFFFF));
        }
        using var fs = File.Create(path);
        fs.Write(header, 0, header.Length);
        fs.Write(body.ToArray(), 0, body.Count);
    }

    public static List<(ushort Page, byte[] Rec)> Walk(byte[] b)
    {
        var res = new List<(ushort, byte[])>();
        if (b.Length < 0x14 || Be.At(b, 0) != 0x14) return res;
        int pages = Be.U16(b, 8);
        for (ushort p = 0; p < pages; p++)
        {
            uint e = Be.U32(b, TableStart + p * 4);
            int count = (int)(e >> 24), off = (int)(e & 0x00FFFFFF);
            for (int i = 0; i < count; i++)
            {
                int pos = off + i * 32;
                if (pos + 32 > b.Length) break;
                var rec = new byte[32];
                Array.Copy(b, pos, rec, 0, 32);
                res.Add((p, rec));
            }
        }
        return res;
    }
}