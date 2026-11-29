namespace Duit.DwinKit;

public sealed class Show10DataVar : IDgusRec
{
    public ushort Vp; public int X, Y;
    public ushort Color565 = 0x07E0;
    public byte Lib = 0, FontIdx = 12, Mode = 0, NInt = 3, NDot = 2;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x10, 0x000D);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Color565);
        Be.Set(b, 14, Lib); Be.Set(b, 15, FontIdx); Be.Set(b, 16, Mode);
        Be.Set(b, 17, NInt); Be.Set(b, 18, NDot); Be.Set(b, 19, 0);
        return b;
    }

    public static Show10DataVar Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Color565 = Be.U16(b, 12), Lib = Be.At(b, 14), FontIdx = Be.At(b, 15),
        Mode = Be.At(b, 16), NInt = Be.At(b, 17), NDot = Be.At(b, 18)
    };

    public bool Same(Show10DataVar o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && Color565 == o.Color565 &&
        Lib == o.Lib && FontIdx == o.FontIdx && Mode == o.Mode &&
        NInt == o.NInt && NDot == o.NDot;
}