namespace Duit.DwinKit;

/// <summary>Независимый round-trip аудит всех расширенных примитивов DwinKit.</summary>
public static class AllPrimitivesAudit
{
    public static (int Passed, int Failed) RunAll()
    {
        int ok = 0, bad = 0;
        void Chk(bool cond) { if (cond) ok++; else bad++; }

        var s11 = new Show11TextVar { Vp = 0x5200, X = 12, Y = 40, X1 = 10, Y1 = 38, X2 = 180, Y2 = 70, TextLen = 24 };
        Chk(s11.Same(Show11TextVar.Parse(s11.ToBytes())));

        var s21 = new Show21Graphic { Vp = 0x5300, X1 = 20, Y1 = 30, X2 = 140, Y2 = 110, Color565 = 0x07E0, Mode = 1 };
        Chk(s21.Same(Show21Graphic.Parse(s21.ToBytes())));

        var s05 = new Show05BitIcon { Vp = 0x5010, X = 30, Y = 50, Icon0 = 12, Icon1 = 13, BitIndex = 3, Lib = 40 };
        Chk(s05.Same(Show05BitIcon.Parse(s05.ToBytes())));

        var s04 = new Show04DialRotation { Vp = 0x5020, CenterX = 240, CenterY = 240, VMin = -50, VMax = 50 };
        Chk(s04.Same(Show04DialRotation.Parse(s04.ToBytes())));

        var s06 = new Show06QrCode { Vp = 0x5400, X = 300, Y = 80, PixelSize = 4 };
        Chk(s06.Same(Show06QrCode.Parse(s06.ToBytes())));

        var s12 = new Show12RtcClock { X = 350, Y = 14, Color565 = 0xFFFF, FontSize = 14 };
        Chk(s12.Same(Show12RtcClock.Parse(s12.ToBytes())));

        var t00 = new TouchFE00DataInput { Page = 1, Vp = 0x5000, KbPage = 14, X1 = 10, Y1 = 20, X2 = 90, Y2 = 55 };
        Chk(t00.Same(TouchFE00DataInput.Parse(t00.ToBytes())));

        var t03 = new TouchFE03Slider { Page = 2, Vp = 0x5004, VBegin = -100, VEnd = 100, X1 = 15, Y1 = 80, X2 = 220, Y2 = 110 };
        Chk(t03.Same(TouchFE03Slider.Parse(t03.ToBytes())));

        var s0a = new Show0AVideo { Vp = 0x5500, X = 40, Y = 60, Width = 320, Height = 240, VideoId = 1, Loop = 1 };
        Chk(s0a.Same(Show0AVideo.Parse(s0a.ToBytes())));

        var s07 = new Show07ScrollText { Vp = 0x5600, X1 = 10, Y1 = 20, X2 = 300, Y2 = 52, Color565 = 0xFFE0, FontSize = 16, Speed = 4, TextLen = 64 };
        Chk(s07.Same(Show07ScrollText.Parse(s07.ToBytes())));

        return (ok, bad);
    }
}
