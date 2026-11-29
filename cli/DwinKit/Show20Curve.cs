namespace Duit.DwinKit;

public sealed class Show20Curve : IDgusRec
{
    public int X1, Y1, X2, Y2, YCentral;
    public ushort VdCentral = 2048, Color565 = 0x07E0, MulY = 256;
    public byte Channel = 0, DisHor = 2, PixelScale = 1;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x20, 0x000B);
        Be.Set(b, 6, 0); Be.Set(b, 7, 0);
        Be.W16(b, 8, Be.ClampU(X1)); Be.W16(b, 10, Be.ClampU(Y1));
        Be.W16(b, 12, Be.ClampU(X2)); Be.W16(b, 14, Be.ClampU(Y2));
        Be.W16(b, 16, Be.ClampU(YCentral)); Be.W16(b, 18, VdCentral);
        Be.W16(b, 20, Color565); Be.W16(b, 22, MulY);
        Be.Set(b, 24, Channel); Be.Set(b, 25, DisHor); Be.Set(b, 26, PixelScale);
        return b;
    }

    public static Show20Curve Parse(byte[] b) => new()
    {
        X1 = Be.U16(b, 8), Y1 = Be.U16(b, 10), X2 = Be.U16(b, 12), Y2 = Be.U16(b, 14),
        YCentral = Be.U16(b, 16), VdCentral = Be.U16(b, 18),
        Color565 = Be.U16(b, 20), MulY = Be.U16(b, 22),
        Channel = Be.At(b, 24), DisHor = Be.At(b, 25), PixelScale = Be.At(b, 26)
    };

    public bool Same(Show20Curve o) =>
        X1 == o.X1 && Y1 == o.Y1 && X2 == o.X2 && Y2 == o.Y2 &&
        YCentral == o.YCentral && VdCentral == o.VdCentral && Color565 == o.Color565 &&
        MulY == o.MulY && Channel == o.Channel && DisHor == o.DisHor && PixelScale == o.PixelScale;
}