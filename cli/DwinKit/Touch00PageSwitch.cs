namespace Duit.DwinKit;

public sealed class Touch00PageSwitch : IDgusRec
{
    public ushort Page, Target;
    public int X1, Y1, X2, Y2;
    public int Size => 16;

    public byte[] ToBytes()
    {
        var b = new byte[16];
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2);
        Rec.TouchTail16(b, Target);
        return b;
    }

    public static Touch00PageSwitch Parse(byte[] b) => new()
    {
        Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4),
        X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8), Target = Be.U16(b, 10)
    };

    public bool Same(Touch00PageSwitch o) =>
        Page == o.Page && Target == o.Target &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2;
}