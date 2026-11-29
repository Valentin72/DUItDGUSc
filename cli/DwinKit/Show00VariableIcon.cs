namespace Duit.DwinKit;

public sealed class Show00VariableIcon : IDgusRec
{
    public ushort Vp; public int X, Y;
    public short VMin, VMax;
    public ushort IconMin, IconMax;
    public byte Lib = 40, Mode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x00, 0x000A);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16s(b, 12, VMin); Be.W16s(b, 14, VMax);
        Be.W16(b, 16, IconMin); Be.W16(b, 18, IconMax);
        Be.Set(b, 20, Lib); Be.Set(b, 21, Mode);
        return b;
    }

    public static Show00VariableIcon Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        VMin = Be.I16(b, 12), VMax = Be.I16(b, 14),
        IconMin = Be.U16(b, 16), IconMax = Be.U16(b, 18),
        Lib = Be.At(b, 20), Mode = Be.At(b, 21)
    };

    public bool Same(Show00VariableIcon o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && VMin == o.VMin && VMax == o.VMax &&
        IconMin == o.IconMin && IconMax == o.IconMax && Lib == o.Lib && Mode == o.Mode;
}