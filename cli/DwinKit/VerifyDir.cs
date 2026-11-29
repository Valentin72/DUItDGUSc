namespace Duit.DwinKit;

public static class VerifyDir
{
    private static int _fail;
    private static void Check(string n, bool ok, string d = "")
    { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {n}  {d}"); if (!ok) _fail++; }

    public static int Run(string dir)
    {
        _fail = 0;
        string p14 = Path.Combine(dir, "14ShowFile.bin");
        string p13 = Path.Combine(dir, "13TouchFile.bin");
        string p32 = Path.Combine(dir, "32.icl");
        string p40 = Path.Combine(dir, "40.icl");
        string cfg = Path.Combine(dir, "T5LCFG.CFG");
        Check("files exist", File.Exists(p14) && File.Exists(p13) && File.Exists(p32) && File.Exists(cfg));
        if (_fail > 0) return 2;

        var b14 = File.ReadAllBytes(p14);
        Check("14 magic", Be.At(b14, 0) == 0x14 && System.Text.Encoding.ASCII.GetString(b14, 1, 6) == "DGUS_2");
        var walk = File14.Walk(b14);
        bool lenOk = walk.All(w => Be.At(w.Rec, 0) == 0x5A && Be.U16(w.Rec, 4) * 2 <= 26);
        Check("14 records len", lenOk, $"записей {walk.Count}");
        bool offOk = true;
        int pages = Be.U16(b14, 8);
        for (int p = 0; p < pages; p++)
        {
            uint e = Be.U32(b14, 0x10 + p * 4);
            int cnt = (int)(e >> 24), off = (int)(e & 0xFFFFFF);
            if (cnt > 0 && off < 0x4000) offOk = false;
            if (cnt > 255) offOk = false;
        }
        Check("14 table offsets", offOk);

        var b13 = File.ReadAllBytes(p13);
        var w13 = File13.Walk(b13);
        bool term = Be.At(b13, b13.Length - 2) == 0xFF && Be.At(b13, b13.Length - 1) == 0xFF;
        Check("13 terminator", term);
        Check("13 tp codes", w13.All(r => r.Length == 16 ||
            Be.U16(r, 14) == 0xFE05 || Be.U16(r, 14) == 0xFE02 || Be.At(r, 16) == 0xFE), $"тачей {w13.Count}");

        var b32 = File.ReadAllBytes(p32);
        Check("32 crc", IclFile.CrcOk(b32));
        var slides = IclFile.Read(b32);
        Check("32 jpeg soi", slides.Count > 0 && slides.All(s => s.Jpg.Length > 2 && Be.At(s.Jpg, 0) == 0xFF && Be.At(s.Jpg, 1) == 0xD8));
        if (File.Exists(p40))
        {
            var b40 = File.ReadAllBytes(p40);
            var spr = IclFile.Read(b40);
            Check("40 crc", IclFile.CrcOk(b40));
            Check("40 count>=15", spr.Count >= 15, $"спрайтов {spr.Count}");
        }
        Check("cfg", CfgT5L.LooksOk(File.ReadAllBytes(cfg)));
        Console.WriteLine(_fail == 0 ? "[VERIFY OK]" : $"[VERIFY FAIL] {_fail}");
        return _fail == 0 ? 0 : 2;
    }
}