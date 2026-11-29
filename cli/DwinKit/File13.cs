namespace Duit.DwinKit;

public static class File13
{
    public static void Write(string path, List<List<IDgusRec>> pages)
    {
        using var fs = File.Create(path);
        foreach (var page in pages)
            foreach (var rec in page)
            {
                var b = rec.ToBytes();
                fs.Write(b, 0, b.Length);
            }
        fs.Write(new byte[] { 0xFF, 0xFF }, 0, 2);
    }

    /// <summary>Независимый обход файла для проверки: возвращает сырые записи по страницам.</summary>
    public static List<byte[]> Walk(byte[] b)
    {
        var list = new List<byte[]>();
        int i = 0;
        while (i + 16 <= b.Length)
        {
            if (Be.At(b, i) == 0xFF && Be.At(b, i + 1) == 0xFF) break;
            bool is16 = Be.At(b, i + 12) == 0xFF && Be.At(b, i + 13) == 0 &&
                        Be.At(b, i + 14) == 0 && Be.At(b, i + 15) == 0;
            int size = is16 ? 16 : 32;
            if (i + size > b.Length) break;
            var rec = new byte[size];
            Array.Copy(b, i, rec, 0, size);
            list.Add(rec);
            i += size;
        }
        return list;
    }
}