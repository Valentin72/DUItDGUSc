namespace Duit.DwinKit;

public sealed class Show03ArtisticVar : IDgusRec
{
    public ushort Vp; public int X, Y;
    public ushort Icon0 = 0;
    public byte Lib = 40, NInt = 3, NDot = 2, Align = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x03, 0x0009);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Icon0);
        Be.Set(b, 14, Lib); Be.Set(b, 15, 0);
        Be.Set(b, 16, NInt); Be.Set(b, 17, NDot);
        Be.Set(b, 18, Align); Be.Set(b, 19, 0);
        return b;
    }

    public static Show03ArtisticVar Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Icon0 = Be.U16(b, 12), Lib = Be.At(b, 14),
        NInt = Be.At(b, 16), NDot = Be.At(b, 17), Align = Be.At(b, 18)
    };

    public bool Same(Show03ArtisticVar o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && Icon0 == o.Icon0 &&
        Lib == o.Lib && NInt == o.NInt && NDot == o.NDot && Align == o.Align;
}