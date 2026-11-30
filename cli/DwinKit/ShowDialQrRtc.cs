namespace Duit.DwinKit;

/// <summary>0x5A04 Icon Rotation / Dial (стрелочный прибор, 32 байта).</summary>
public sealed class Show04DialRotation : IDgusRec
{
    public ushort Vp, IconId = 15;
    public int CenterX, CenterY;
    public short VMin = 0, VMax = 100, AngleStart = -135, AngleEnd = 135;
    public byte Lib = 40, Mode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x04, 0x000C);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(CenterX)); Be.W16(b, 10, Be.ClampU(CenterY));
        Be.W16(b, 12, IconId); Be.Set(b, 14, Lib); Be.Set(b, 15, Mode);
        Be.W16s(b, 16, VMin); Be.W16s(b, 18, VMax);
        Be.W16s(b, 20, AngleStart); Be.W16s(b, 22, AngleEnd);
        return b;
    }

    public static Show04DialRotation Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), CenterX = Be.U16(b, 8), CenterY = Be.U16(b, 10),
        IconId = Be.U16(b, 12), Lib = Be.At(b, 14), Mode = Be.At(b, 15),
        VMin = Be.I16(b, 16), VMax = Be.I16(b, 18),
        AngleStart = Be.I16(b, 20), AngleEnd = Be.I16(b, 22)
    };

    public bool Same(Show04DialRotation o) =>
        Vp == o.Vp && CenterX == o.CenterX && CenterY == o.CenterY &&
        IconId == o.IconId && Lib == o.Lib && VMin == o.VMin && VMax == o.VMax &&
        AngleStart == o.AngleStart && AngleEnd == o.AngleEnd;
}

/// <summary>0x5A06 QR Code (динамический QR из строки VP, 32 байта).</summary>
public sealed class Show06QrCode : IDgusRec
{
    public ushort Vp;
    public int X, Y;
    public byte PixelSize = 4, Mode = 0;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x06, 0x0009);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.Set(b, 12, PixelSize); Be.Set(b, 13, Mode);
        return b;
    }

    public static Show06QrCode Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        PixelSize = Be.At(b, 12), Mode = Be.At(b, 13)
    };

    public bool Same(Show06QrCode o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && PixelSize == o.PixelSize && Mode == o.Mode;
}

/// <summary>0x5A12 RTC Clock Display (часы/дата T5L, 32 байта).</summary>
public sealed class Show12RtcClock : IDgusRec
{
    public int X, Y;
    public ushort Color565 = 0xFFFF;
    public byte Font0 = 0, FontSize = 16;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x13, 0x000D); Be.W16(b, 6, 0x0010);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Color565); Be.Set(b, 14, Font0); Be.Set(b, 15, FontSize); var fmt = System.Text.Encoding.ASCII.GetBytes("Y-M-D H:M:S"); Array.Copy(fmt, 0, b, 16, Math.Min(fmt.Length, 15));
        return b;
    }

    public static Show12RtcClock Parse(byte[] b) => new()
    {
        X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Color565 = Be.U16(b, 12), Font0 = Be.At(b, 14), FontSize = Be.At(b, 15)
    };

    public bool Same(Show12RtcClock o) =>
        X == o.X && Y == o.Y && Color565 == o.Color565 && Font0 == o.Font0 && FontSize == o.FontSize;
}
