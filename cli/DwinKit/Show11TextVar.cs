namespace Duit.DwinKit;

/// <summary>0x5A11 Text Display (строковый индикатор из VP, 32 байта).</summary>
public sealed class Show11TextVar : IDgusRec
{
    public ushort Vp;
    public int X, Y, X1, Y1, X2, Y2;
    public ushort Color565 = 0x07E0, TextLen = 16;
    public byte Font0 = 0, Font1 = 0, FontW = 12, FontH = 24;
    public byte EncodeMode = 0x02, HorDis = 0, VerDis = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x11, 0x000E);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Color565);
        Be.W16(b, 14, Be.ClampU(X1)); Be.W16(b, 16, Be.ClampU(Y1));
        Be.W16(b, 18, Be.ClampU(X2)); Be.W16(b, 20, Be.ClampU(Y2));
        Be.W16(b, 22, TextLen);
        Be.Set(b, 24, Font0); Be.Set(b, 25, Font1);
        Be.Set(b, 26, FontW); Be.Set(b, 27, FontH);
        Be.Set(b, 28, EncodeMode); Be.Set(b, 29, HorDis); Be.Set(b, 30, VerDis);
        return b;
    }

    public static Show11TextVar Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Color565 = Be.U16(b, 12),
        X1 = Be.U16(b, 14), Y1 = Be.U16(b, 16), X2 = Be.U16(b, 18), Y2 = Be.U16(b, 20),
        TextLen = Be.U16(b, 22), Font0 = Be.At(b, 24), Font1 = Be.At(b, 25),
        FontW = Be.At(b, 26), FontH = Be.At(b, 27),
        EncodeMode = Be.At(b, 28), HorDis = Be.At(b, 29), VerDis = Be.At(b, 30)
    };

    public bool Same(Show11TextVar o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && Color565 == o.Color565 &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2 &&
        TextLen == o.TextLen && Font0 == o.Font0 && Font1 == o.Font1 &&
        FontW == o.FontW && FontH == o.FontH && EncodeMode == o.EncodeMode;
}