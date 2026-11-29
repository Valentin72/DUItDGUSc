namespace Duit.DwinKit;

/// <summary>0x5A21 Basic Graphic (динамические примитивы из VP, 32 байта).</summary>
public sealed class Show21Graphic : IDgusRec
{
    public ushort Vp;
    public int X1, Y1, X2, Y2;
    public ushort Color565 = 0x07E0;
    public byte Mode = 1; // 1=Line, 2=Rect, 3=FillRect, 4=Circle
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x21, 0x000B);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X1)); Be.W16(b, 10, Be.ClampU(Y1));
        Be.W16(b, 12, Be.ClampU(X2)); Be.W16(b, 14, Be.ClampU(Y2));
        Be.W16(b, 16, Color565); Be.Set(b, 18, Mode);
        return b;
    }

    public static Show21Graphic Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X1 = Be.U16(b, 8), Y1 = Be.U16(b, 10),
        X2 = Be.U16(b, 12), Y2 = Be.U16(b, 14),
        Color565 = Be.U16(b, 16), Mode = Be.At(b, 18)
    };

    public bool Same(Show21Graphic o) =>
        Vp == o.Vp && X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2 &&
        Color565 == o.Color565 && Mode == o.Mode;
}

/// <summary>0x5A05 Bit Variable Icon (битовый индикатор 0..15 из слова VP, 32 байта).</summary>
public sealed class Show05BitIcon : IDgusRec
{
    public ushort Vp, Icon0 = 12, Icon1 = 13;
    public int X, Y;
    public byte BitIndex = 0, Lib = 40, Mode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x05, 0x000A);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Icon0); Be.W16(b, 14, Icon1);
        Be.Set(b, 16, BitIndex); Be.Set(b, 17, Lib); Be.Set(b, 18, Mode);
        return b;
    }

    public static Show05BitIcon Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Icon0 = Be.U16(b, 12), Icon1 = Be.U16(b, 14),
        BitIndex = Be.At(b, 16), Lib = Be.At(b, 17), Mode = Be.At(b, 18)
    };

    public bool Same(Show05BitIcon o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && Icon0 == o.Icon0 &&
        Icon1 == o.Icon1 && BitIndex == o.BitIndex && Lib == o.Lib && Mode == o.Mode;
}
