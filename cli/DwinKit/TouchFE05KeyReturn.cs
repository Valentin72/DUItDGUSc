namespace Duit.DwinKit;

public sealed class TouchFE05KeyReturn : IDgusRec
{
    public ushort Page, Vp, KeyCode;
    public int X1, Y1, X2, Y2;
    public byte VpMode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2);
        Rec.TouchExt(b, 0xFE05);
        Be.W16(b, 17, Vp);
        Be.Set(b, 19, VpMode);
        Be.W16(b, 20, KeyCode);
        return b;
    }

    public static TouchFE05KeyReturn Parse(byte[] b) => new()
    {
        Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4),
        X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8),
        Vp = Be.U16(b, 17), VpMode = Be.At(b, 19), KeyCode = Be.U16(b, 20)
    };

    public bool Same(TouchFE05KeyReturn o) =>
        Page == o.Page && Vp == o.Vp && KeyCode == o.KeyCode && VpMode == o.VpMode &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2;
}