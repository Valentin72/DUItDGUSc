namespace Duit.DwinKit;

public sealed class Show02Slider : IDgusRec
{
    public ushort Vp;
    public short VBegin, VEnd;
    public int XBegin, XEnd, Y;
    public ushort IconId = 15;
    public byte Lib = 40, Mode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x02, 0x000C);
        Be.W16(b, 6, Vp);
        Be.W16s(b, 8, VBegin); Be.W16s(b, 10, VEnd);
        Be.W16(b, 12, Be.ClampU(XBegin)); Be.W16(b, 14, Be.ClampU(XEnd));
        Be.W16(b, 16, IconId); Be.W16(b, 18, Be.ClampU(Y));
        Be.Set(b, 20, 0); Be.Set(b, 21, Mode); Be.Set(b, 22, Lib);
        Be.Set(b, 23, 0); Be.Set(b, 24, 0); Be.Set(b, 25, 1);
        return b;
    }

    public static Show02Slider Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), VBegin = Be.I16(b, 8), VEnd = Be.I16(b, 10),
        XBegin = Be.U16(b, 12), XEnd = Be.U16(b, 14),
        IconId = Be.U16(b, 16), Y = Be.U16(b, 18),
        Mode = Be.At(b, 21), Lib = Be.At(b, 22)
    };

    public bool Same(Show02Slider o) =>
        Vp == o.Vp && VBegin == o.VBegin && VEnd == o.VEnd &&
        XBegin == o.XBegin && XEnd == o.XEnd && Y == o.Y &&
        IconId == o.IconId && Lib == o.Lib && Mode == o.Mode;
}