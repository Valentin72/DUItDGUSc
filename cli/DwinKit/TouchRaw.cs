namespace Duit.DwinKit;

/// <summary>Универсальная touch-запись 16/32/48 байт: голова + сырой хвост.
/// Для FE00/FE01/FE03/FE04/FE06... пока layout не снят с эталона.</summary>
public sealed class TouchRaw : IDgusRec
{
    public ushort Page;
    public int X1, Y1, X2, Y2;
    public byte[] Tail = new byte[22]; // байты 10..31 (для 16B: первые 6)
    public int Size { get; set; } = 32;

    public byte[] ToBytes()
    {
        var b = new byte[Size];
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2);
        for (int i = 0; i < Size - 10; i++) Be.Set(b, 10 + i, Be.At(Tail, i));
        return b;
    }

    public static TouchRaw Parse(byte[] b)
    {
        var r = new TouchRaw
        {
            Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4),
            X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8), Size = b.Length
        };
        for (int i = 0; i < b.Length - 10; i++) Be.Set(r.Tail, i, Be.At(b, 10 + i));
        return r;
    }
}