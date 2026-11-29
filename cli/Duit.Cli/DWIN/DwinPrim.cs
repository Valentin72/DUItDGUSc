using System;

namespace UISeeker.Dwin;

public readonly record struct DRect(int X1, int Y1, int X2, int Y2);

public interface IDwinPrim
{
    string Name { get; }
    ushort Code { get; }
    bool Golden { get; }
    byte[] ToBytes();
}

public static class DW
{
    public static void W16(byte[] b, int o, ushort v)
    {
        b[o] = (byte)(v >> 8);
        b[o + 1] = (byte)v;
    }
    public static void I16(byte[] b, int o, short v) => W16(b, o, (ushort)v);
    public static void W8(byte[] b, int o, byte v) => b[o] = v;
    public static ushort R16(byte[] b, int o) => (ushort)((b[o] << 8) | b[o + 1]);
    public static short R16s(byte[] b, int o) => (short)R16(b, o);
    public static byte[] ShowRec(ushort code, ushort lenWords)
    {
        var b = new byte[32];
        W16(b, 0, code);
        W16(b, 2, 0xFFFF);
        W16(b, 4, lenWords);
        return b;
    }
    public static byte[] Touch32(ushort page, DRect r, ushort tpCode)
    {
        var b = new byte[32];
        W16(b, 0, page);
        W16(b, 2, (ushort)Math.Max(0, r.X1));
        W16(b, 4, (ushort)Math.Max(0, r.Y1));
        W16(b, 6, (ushort)Math.Max(0, r.X2));
        W16(b, 8, (ushort)Math.Max(0, r.Y2));
        W16(b, 10, 0xFF00);
        W16(b, 12, 0xFF00);
        W16(b, 14, tpCode);
        W8(b, 16, 0xFE);
        return b;
    }
    public static byte[] Touch16(ushort page, DRect r, ushort target)
    {
        var b = new byte[16];
        W16(b, 0, page);
        W16(b, 2, (ushort)Math.Max(0, r.X1));
        W16(b, 4, (ushort)Math.Max(0, r.Y1));
        W16(b, 6, (ushort)Math.Max(0, r.X2));
        W16(b, 8, (ushort)Math.Max(0, r.Y2));
        W16(b, 10, target);
        W16(b, 12, 0xFF00);
        W16(b, 14, 0x0000);
        return b;
    }
    public static ushort Rgb565(string hex)
    {
        var c = SkiaSharp.SKColor.Parse(hex);
        return (ushort)(((c.Red >> 3) << 11) | ((c.Green >> 2) << 5) | (c.Blue >> 3));
    }
}

public abstract class DwinShow : IDwinPrim
{
    public abstract string Name { get; }
    public abstract ushort Code { get; }
    public virtual bool Golden => false;
    protected ushort LenWords;
    public ushort Vp;
    public int X;
    public int Y;
    public virtual byte[] ToBytes()
    {
        var b = DW.ShowRec(Code, LenWords);
        DW.W16(b, 6, Vp);
        DW.W16(b, 8, (ushort)Math.Max(0, X));
        DW.W16(b, 10, (ushort)Math.Max(0, Y));
        Fill(b);
        return b;
    }
    protected abstract void Fill(byte[] b);
}

public abstract class DwinTouch : IDwinPrim
{
    public abstract string Name { get; }
    public abstract ushort Code { get; }
    public virtual bool Golden => false;
    public ushort Page;
    public DRect R;
    public abstract byte[] ToBytes();
}
