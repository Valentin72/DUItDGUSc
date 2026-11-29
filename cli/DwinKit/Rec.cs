namespace Duit.DwinKit;

public interface IDgusRec
{
    int Size { get; }
    byte[] ToBytes();
}

public static class Rec
{
    public static void ShowHead(byte[] b, byte code, ushort lenWords, ushort sp = 0xFFFF)
    {
        Be.Set(b, 0, 0x5A); Be.Set(b, 1, code);
        Be.W16(b, 2, sp); Be.W16(b, 4, lenWords);
    }

    public static void TouchHead(byte[] b, ushort page, int x1, int y1, int x2, int y2)
    {
        Be.W16(b, 0, page);
        Be.W16(b, 2, Be.ClampU(x1)); Be.W16(b, 4, Be.ClampU(y1));
        Be.W16(b, 6, Be.ClampU(x2)); Be.W16(b, 8, Be.ClampU(y2));
    }

    public static void TouchTail16(byte[] b, ushort target)
    {
        Be.W16(b, 10, target);
        Be.Set(b, 12, 0xFF); Be.Set(b, 13, 0);
        Be.Set(b, 14, 0); Be.Set(b, 15, 0);
    }

    public static void TouchExt(byte[] b, ushort tpCode)
    {
        Be.Set(b, 10, 0xFF); Be.Set(b, 11, 0);
        Be.Set(b, 12, 0xFF); Be.Set(b, 13, 0);
        Be.W16(b, 14, tpCode);
        Be.Set(b, 16, 0xFE);
    }
}