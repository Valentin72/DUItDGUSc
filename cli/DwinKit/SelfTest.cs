namespace Duit.DwinKit;

public static class SelfTest
{
    private static int _fail;
    private static void Check(string name, bool ok, string detail = "")
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}  {detail}");
        if (!ok) _fail++;
    }

    public static int Run()
    {
        // 1. Эталон Variable Icon с реального DGUS Tool (твой hex).
        var icon = new Show00VariableIcon { Vp = 0x5002, X = 15, Y = 231, VMin = 0, VMax = 1, IconMin = 0, IconMax = 1, Lib = 40 };
        string golden = "5A 00 FF FF 00 0A 50 02 00 0F 00 E7 00 00 00 01 00 00 00 01 28 00";
        Check("S00 golden", Be.Hex(icon.ToBytes(), 22) == golden, Be.Hex(icon.ToBytes(), 22));
        Check("S00 roundtrip", icon.Same(Show00VariableIcon.Parse(icon.ToBytes())));

        var art = new Show03ArtisticVar { Vp = 0x5000, X = 100, Y = 60, NInt = 3, NDot = 2, Lib = 40 };
        Check("S03 head", Be.Hex(art.ToBytes(), 6) == "5A 03 FF FF 00 09");
        Check("S03 roundtrip", art.Same(Show03ArtisticVar.Parse(art.ToBytes())));

        var dv = new Show10DataVar { Vp = 0x5000, X = 10, Y = 20, FontIdx = 16, NInt = 3, NDot = 2 };
        Check("S10 head", Be.Hex(dv.ToBytes(), 6) == "5A 10 FF FF 00 0D");
        Check("S10 roundtrip", dv.Same(Show10DataVar.Parse(dv.ToBytes())));

        var cv = new Show20Curve { X1 = 1, Y1 = 2, X2 = 300, Y2 = 200, YCentral = 101 };
        Check("S20 head", Be.Hex(cv.ToBytes(), 6) == "5A 20 FF FF 00 0B");
        Check("S20 roundtrip", cv.Same(Show20Curve.Parse(cv.ToBytes())));

        var sl = new Show02Slider { Vp = 0x5001, VBegin = -30, VEnd = 30, XBegin = 10, XEnd = 200, Y = 50 };
        Check("S02 head", Be.Hex(sl.ToBytes(), 6) == "5A 02 FF FF 00 0C");
        Check("S02 signed", Be.I16(sl.ToBytes(), 8) == -30);
        Check("S02 roundtrip", sl.Same(Show02Slider.Parse(sl.ToBytes())));

        var raw = new ShowRaw { Code = 0x06, LenWords = 0x0D };
        Check("SRaw roundtrip", Be.Hex(ShowRaw.Parse(raw.ToBytes()).ToBytes(), 32) == Be.Hex(raw.ToBytes(), 32));

        var pg = new Touch00PageSwitch { Page = 0, Target = 2, X1 = 1, Y1 = 2, X2 = 30, Y2 = 40 };
        Check("T00 size16", pg.ToBytes().Length == 16 && Be.Hex(pg.ToBytes(), 16).EndsWith("FF 00 00 00"));
        Check("T00 roundtrip", pg.Same(Touch00PageSwitch.Parse(pg.ToBytes())));

        var kc = new TouchFE05KeyReturn { Page = 1, Vp = 0x5002, KeyCode = 1, X1 = 0, Y1 = 0, X2 = 10, Y2 = 10 };
        Check("T05 code", Be.U16(kc.ToBytes(), 14) == 0xFE05 && Be.At(kc.ToBytes(), 16) == 0xFE);
        Check("T05 roundtrip", kc.Same(TouchFE05KeyReturn.Parse(kc.ToBytes())));

        var inc = new TouchFE02Incremental { Page = 1, Vp = 0x5003, Up = true, Step = 10, Min = -30, Max = 30, X1 = 0, Y1 = 0, X2 = 10, Y2 = 10 };
        Check("T02 signed min", Be.I16(inc.ToBytes(), 24) == -30);
        Check("T02 roundtrip", inc.Same(TouchFE02Incremental.Parse(inc.ToBytes())));

        // 2. Файловые контейнеры: запись -> независимый обход.
        string tmp = Path.Combine(Path.GetTempPath(), "dwinkit_selftest");
        Directory.CreateDirectory(tmp);
        var pages = new List<List<IDgusRec>> { new() { icon, art }, new() { dv } };
        File14.Write(Path.Combine(tmp, "14.bin"), pages);
        var walk = File14.Walk(File.ReadAllBytes(Path.Combine(tmp, "14.bin")));
        Check("F14 walk count", walk.Count == 3 && walk[0].Page == 0 && walk[2].Page == 1);
        var tp = new List<List<IDgusRec>> { new() { pg, kc }, new() { inc } };
        File13.Write(Path.Combine(tmp, "13.bin"), tp);
        var w13 = File13.Walk(File.ReadAllBytes(Path.Combine(tmp, "13.bin")));
        Check("F13 walk sizes", w13.Count == 3 && w13[0].Length == 16 && w13[1].Length == 32 && w13[2].Length == 32);

        // 3. ICL: CRC и извлечение JPEG.
        var jpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 0xFF, 0xD9 };
        IclFile.Write(Path.Combine(tmp, "t.icl"), new List<(byte[], int, int)> { (jpg, 22, 38), (jpg, 160, 36) });
        var icl = File.ReadAllBytes(Path.Combine(tmp, "t.icl"));
        Check("ICL crc", IclFile.CrcOk(icl));
        var back = IclFile.Read(icl);
        Check("ICL items", back.Count == 2 && back[0].W == 22 && back[1].H == 36 && back[0].Jpg.Length == jpg.Length);
        Check("CFG", CfgT5L.LooksOk(CfgT5L.Default));

        Console.WriteLine(_fail == 0 ? "[SELFTEST OK] все проверки пройдены" : $"[SELFTEST FAIL] {_fail} проверок упало");
        return _fail == 0 ? 0 : 2;
    }
}