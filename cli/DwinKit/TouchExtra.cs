namespace Duit.DwinKit;

public sealed class TouchFE00DataInput : IDgusRec
{
    public ushort Page, Vp, KbPage = 14;
    public int X1, Y1, X2, Y2, DispX, DispY, KbX1, KbY1, KbX2, KbY2;
    public ushort Color565 = 0x07E0;
    public byte IntDigits = 4, FracDigits = 2, VarType = 0;
    public int Size => 32;
    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2); Rec.TouchExt(b, 0xFE00);
        Be.W16(b, 17, Vp); Be.Set(b, 19, IntDigits); Be.Set(b, 20, FracDigits); Be.Set(b, 21, VarType);
        Be.W16(b, 22, KbPage);
        return b;
    }
    public static TouchFE00DataInput Parse(byte[] b) => new()
    {
        Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4), X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8),
        Vp = Be.U16(b, 17), IntDigits = Be.At(b, 19), FracDigits = Be.At(b, 20), VarType = Be.At(b, 21), KbPage = Be.U16(b, 22)
    };
    public bool Same(TouchFE00DataInput o) =>
        Page == o.Page && Vp == o.Vp && KbPage == o.KbPage && IntDigits == o.IntDigits && FracDigits == o.FracDigits &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2;
}

public sealed class TouchFE01KeyboardKey : IDgusRec
{
    public ushort Page, KeyCode;
    public int X1, Y1, X2, Y2;
    public int Size => 32;
    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2); Rec.TouchExt(b, 0xFE01);
        Be.W16(b, 17, KeyCode);
        return b;
    }
}

public sealed class TouchFE03Slider : IDgusRec
{
    public ushort Page, Vp;
    public int X1, Y1, X2, Y2;
    public short VBegin = 0, VEnd = 100;
    public byte Mode = 0;
    public int Size => 32;
    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.TouchHead(b, Page, X1, Y1, X2, Y2); Rec.TouchExt(b, 0xFE03);
        Be.W16(b, 17, Vp); Be.Set(b, 19, Mode); Be.W16s(b, 20, VBegin); Be.W16s(b, 22, VEnd);
        return b;
    }
    public static TouchFE03Slider Parse(byte[] b) => new()
    {
        Page = Be.U16(b, 0), X1 = Be.U16(b, 2), Y1 = Be.U16(b, 4), X2 = Be.U16(b, 6), Y2 = Be.U16(b, 8),
        Vp = Be.U16(b, 17), Mode = Be.At(b, 19), VBegin = Be.I16(b, 20), VEnd = Be.I16(b, 22)
    };
    public bool Same(TouchFE03Slider o) =>
        Page == o.Page && Vp == o.Vp && Mode == o.Mode && VBegin == o.VBegin && VEnd == o.VEnd &&
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2;
}