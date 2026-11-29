using SkiaSharp;
namespace Duit.DwinKit;

public static class SpriteLib40
{
    public static void Write(string path, string digitsDir = "digits_green", bool highContrast = true)
    {
        var items = new List<(byte[] Jpg, int W, int H)>();
        string[] chars = { "0","1","2","3","4","5","6","7","8","9",".","-" };
        foreach (var ch in chars)
        {
            using var bmp = new SKBitmap(22, 38);
            using var c = new SKCanvas(bmp);
            c.Clear(highContrast ? SKColors.White : SKColors.Black);
            using var tf = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold);
            using var fnt = new SKFont(tf, 32f);
            using var pnt = new SKPaint { Color = highContrast ? SKColors.Black : SKColor.Parse(DwinConv.Theme.PrimaryInk), IsAntialias = true };
            c.DrawText(ch, 11f, 30f, SKTextAlign.Center, fnt, pnt);
            items.Add((Jpeg(bmp), 22, 38));
        }
        var states = new (string T, string Bg, string Fg)[]
        {
            ("ОТКЛЮЧЕНО", "#334155", "#FFFFFF"),
            ("ВКЛЮЧЕНО",  "#15803D", "#FFFFFF"),
            ("АВАРИЯ!",   "#DC2626", "#FFFFFF")
        };
        foreach (var (t, bg, fg) in states)
        {
            using var bmp = new SKBitmap(160, 36);
            using var c = new SKCanvas(bmp);
            c.Clear(SKColor.Parse(bg));
            DwinConv.DrawText(c, t, 0, 0, 160, 36, fg, 13f, true);
            items.Add((Jpeg(bmp), 160, 36));
        }
        using (var bmp = new SKBitmap(14, 24))
        using (var c = new SKCanvas(bmp))
        {
            c.Clear(SKColor.Parse("#E11D48"));
            using var pen = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 2f };
            c.DrawRect(1, 1, 12, 22, pen);
            items.Add((Jpeg(bmp), 14, 24));
        }
        IclFile.Write(path, items);
    }

    public static byte[] Jpeg(SKBitmap bmp) => DwinJpegEncoder.Encode(bmp, 92);
}