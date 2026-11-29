namespace Duit.DwinKit;

public sealed class TouchFE02Incremental : IDgusRec
{
    public ushort Page, Vp, Step;
    public short Min, Max;
    public bool Up, Loop;
    public byte KeyMode = 1, VpMode = 0;
    public int X1, Y1, X2, Y2;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2);
        Rec.TouchExt(b, 0xFE02);
        Be.W16(b, 17, Vp);
        Be.Set(b, 19, VpMode);
        Be.Set(b, 20, Up ? (byte)1 : (byte)0);
        Be.Set(b, 21, Loop ? (byte)1 : (byte)0);
        Be.W16(b, 22, Step);
        Be.W16s(b, 24, Min); Be.W16s(b, 26, Max);
        Be.Set(b, 28, KeyMode);
        return b;
    }

    public static TouchFE02Incremental Parse(byte[] b) => new()
    {
        Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4),
        X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8),
        Vp = Be.U16(b, 17), VpMode = Be.At(b, 19),
        Up = Be.At(b, 20) == 1, Loop = Be.At(b, 21) == 1,
        Step = Be.U16(b, 22), Min = Be.I16(b, 24), Max = Be.I16(b, 26),
        KeyMode = Be.At(b, 28)
    };

    public bool Same(TouchFE02Incremental o) =>
        Page == o.Page && Vp == o.Vp && Step == o.Step && Min == o.Min && Max == o.Max &&
        Up == o.Up && Loop == o.Loop && KeyMode == o.KeyMode && VpMode == o.VpMode &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2;
}