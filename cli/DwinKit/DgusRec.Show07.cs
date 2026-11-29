namespace Duit.DwinKit;

/// <summary>0x5A07 Text Scrolling (бегущая строка T5L, 32 байта).</summary>
public sealed class Show07ScrollText : IDgusRec
{
    public ushort Vp;
    public int X1, Y1, X2, Y2;
    public ushort Color565 = 0xFFFF, TextLen = 64;
    public byte Font0 = 0, FontSize = 16, Speed = 3, Direction = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x07,  0x000D); // was 0x000E
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X1)); Be.W16(b, 10, Be.ClampU(Y1));
        Be.W16(b, 12, Be.ClampU(X2)); Be.W16(b, 14, Be.ClampU(Y2));
        Be.W16(b, 16, Color565);
        Be.Set(b, 18, Font0); Be.Set(b, 19, FontSize);
        Be.Set(b, 20, Speed); Be.Set(b, 21, Direction);
        Be.W16(b, 22, TextLen);
        return b;
    }

    public static Show07ScrollText Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X1 = Be.U16(b, 8), Y1 = Be.U16(b, 10),
        X2 = Be.U16(b, 12), Y2 = Be.U16(b, 14),
        Color565 = Be.U16(b, 16), Font0 = Be.At(b, 18), FontSize = Be.At(b, 19),
        Speed = Be.At(b, 20), Direction = Be.At(b, 21), TextLen = Be.U16(b, 22)
    };

    public bool Same(Show07ScrollText o) =>
        Vp == o.Vp && X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2 &&
        Color565 == o.Color565 && Font0 == o.Font0 && FontSize == o.FontSize &&
        Speed == o.Speed && Direction == o.Direction && TextLen == o.TextLen;
}
