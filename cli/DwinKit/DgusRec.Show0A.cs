namespace Duit.DwinKit;

/// <summary>0x5A31 Play Video (аппаратный видеоплеер T5L DGUS II, 32 байта, байт-в-байт DGUS Tool).</summary>
public sealed class Show0AVideo : IDgusRec
{
    public ushort Vp;
    public int X, Y, Width, Height;
    public ushort VideoId = 42, WaeId = 0;
    public byte Loop = 1, Fps = 23;
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, 0x31, 0x0008);
        Be.W16(b, 6, Vp);
        Be.W16(b, 8, Be.ClampU(X)); Be.W16(b, 10, Be.ClampU(Y));
        Be.W16(b, 12, Be.ClampU(Width)); Be.W16(b, 14, Be.ClampU(Height));
        Be.Set(b, 16, Fps); Be.Set(b, 17, Loop);
        Be.W16(b, 18, VideoId);
        Be.W16(b, 20, WaeId);
        return b;
    }

    public static Show0AVideo Parse(byte[] b) => new()
    {
        Vp = Be.U16(b, 6), X = Be.U16(b, 8), Y = Be.U16(b, 10),
        Width = Be.U16(b, 12), Height = Be.U16(b, 14),
        Fps = Be.At(b, 16), Loop = Be.At(b, 17),
        VideoId = Be.U16(b, 18), WaeId = Be.U16(b, 20)
    };

    public bool Same(Show0AVideo o) =>
        Vp == o.Vp && X == o.X && Y == o.Y && Width == o.Width && Height == o.Height &&
        Fps == o.Fps && Loop == o.Loop && VideoId == o.VideoId && WaeId == o.WaeId;
}