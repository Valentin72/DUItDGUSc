using SkiaSharp;
namespace Duit.DwinKit;

public sealed partial class DwinConv
{
    public static string NiceTitle(string tag, string fallback) =>
        !string.IsNullOrWhiteSpace(fallback) && fallback != tag ? fallback : tag switch
        {
            "PsuEnabled" => "Состояние выхода",
            "RelayContactState" => "Состояние контакта",
            "Voltage" => "Напряжение U",
            "Current" => "Ток I",
            "Frequency" => "Частота f",
            "PhaseAngle" => "Угол фазы φ",
            _ => tag
        };

    public static void DrawWrappedText(SKCanvas c, string text, int x1, int y1, int x2, int y2, string hex, float size, bool bold)
    {
        using var tf = SKTypeface.FromFamilyName("Arial", bold ? SKFontStyle.Bold : SKFontStyle.Normal);
        using var fnt = new SKFont(tf, size);
        using var p = new SKPaint { Color = SKColor.Parse(hex), IsAntialias = true };
        float maxW = Math.Max(20f, x2 - x1 - 6f);
        var lines = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            string cur = "";
            foreach (var word in raw.Replace("/", "/ ").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string cand = string.IsNullOrEmpty(cur) ? word : $"{cur} {word}";
                if (fnt.MeasureText(cand) <= maxW || string.IsNullOrEmpty(cur)) cur = cand;
                else { lines.Add(cur); cur = word; }
            }
            if (!string.IsNullOrEmpty(cur)) lines.Add(cur);
        }
        float lh = size + 2f, y = y1 + ((y2 - y1) - lines.Count * lh) / 2f + size * 0.85f;
        foreach (var ln in lines.Select(s => s.Replace("\u25C0", "<").Replace("\u23F4", "<").Replace("◀", "<").Replace("⏴", "<"))) { c.DrawText(ln, (x1 + x2) / 2f, y, SKTextAlign.Center, fnt, p); y += lh; }
    }

    public static void DrawPolyZone(SKCanvas c, IEnumerable<Rect> cells, string accentHex)
    {
        var list = cells.ToList();
        if (list.Count == 0) return;
        using var union = new SKPath();
        foreach (var r in list)
        {
            using var cellPath = new SKPath();
            cellPath.AddRect(new SKRect(r.X1 - 3, r.Y1 - 3, r.X2 + 3, r.Y2 + 3));
            union.Op(cellPath, SKPathOp.Union, union);
        }
        var col = SKColor.Parse(accentHex);
        using var fill = new SKPaint { Color = col.WithAlpha(235), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var stroke = new SKPaint { Color = SKColor.Parse(Theme.PrimaryInk), Style = SKPaintStyle.Stroke, StrokeWidth = 2.5f, StrokeJoin = SKStrokeJoin.Round, PathEffect = SKPathEffect.CreateCorner(8f), IsAntialias = true };
        c.DrawPath(union, fill);
        c.DrawPath(union, stroke);
    }

    public static void DrawGroupFrame(SKCanvas c, int x1, int y1, int x2, int y2, string accentHex) =>
        DrawBox(c, x1, y1, x2, y2, Theme.CardBg, accentHex, 3f);

    public static void DrawGroupBadge(SKCanvas c, int x1, int y1, int x2, string title, string accentHex)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        int tw = Math.Min(x2 - x1 - 14, Math.Max(90, title.Length * 7 + 18));
        DrawBox(c, x1 + 8, y1 - 6, x1 + 8 + tw, y1 + 11, accentHex, accentHex, 1f);
        DrawText(c, title, x1 + 8, y1 - 6, x1 + 8 + tw, y1 + 11, Theme.CardBg, 8f, true);
    }

    public static void DrawGridButton(SKCanvas c, int x1, int y1, int x2, int y2, string label, string style)
    {
        var (bg, fg) = style == "ZoneBtn" ? (Theme.CardBg, Theme.PrimaryInk) : style == "Active" ? (Theme.KeyActiveBg, Theme.KeyActiveFg)
            : style == "Accent" ? (Theme.KeyAccentBg, Theme.KeyAccentFg)
            : style == "Danger" ? ("#DC2626", Theme.CardBg)
            : (Theme.KeyBg, Theme.KeyFg);
        DrawBox(c, x1, y1, x2, y2, bg, Theme.KeyBorder, 2f);
        DrawWrappedText(c, label.Replace("\\n", " "), x1 + 4, y1 + 2, x2 - 4, y2 - 2, fg, 10f, true);
    }

    public static void DrawSliderTrack(SKCanvas c, int x1, int y1, int x2, int y2, string label, int max)
    {
        DrawWrappedText(c, $"{label} (0..{max})", x1 + 4, y1 + 2, x2 - 4, y1 + 22, Theme.PrimaryInk, 8.5f, true);
        int my = (y1 + y2) / 2 + 6;
        DrawBox(c, x1 + 10, my - 5, x2 - 10, my + 5, "#CBD5E1", "#64748B");
    }

    public static void DrawSvg(SKCanvas c, string pathData, string stroke, int x1, int y1, int x2, int y2)
    {
        if (string.IsNullOrWhiteSpace(pathData)) return;
        using var skp = SKPath.ParseSvgPathData(pathData);
        if (skp == null || skp.Bounds.IsEmpty) return;
        var b = skp.Bounds; float pad = 8f;
        float sc = Math.Min((x2 - x1 - pad * 2) / Math.Max(1f, b.Width), (y2 - y1 - pad * 2) / Math.Max(1f, b.Height));
        var m = SKMatrix.Concat(SKMatrix.CreateScale(sc, sc), SKMatrix.CreateTranslation(-b.MidX, -b.MidY));
        skp.Transform(SKMatrix.Concat(SKMatrix.CreateTranslation((x1 + x2) / 2f, (y1 + y2) / 2f), m));
        using var p = new SKPaint { Color = SKColor.Parse(stroke), Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, IsAntialias = true };
        c.DrawPath(skp, p);
    }

    public static void DrawGaugeArc(SKCanvas c, int x1, int y1, int x2, int y2, string title)
    {
        DrawWrappedText(c, title, x1 + 3, y1 + 2, x2 - 3, y1 + 20, Theme.PrimaryInk, 9f, true);
        float cx = (x1 + x2) / 2f, cy = y1 + (y2 - y1) * 0.56f, rad = Math.Max(22f, Math.Min(x2 - x1, y2 - y1) * 0.35f);
        var rc = new SKRect(cx - rad, cy - rad, cx + rad, cy + rad);
        using var pt = new SKPaint { Color = SKColor.Parse("#CBD5E1"), Style = SKPaintStyle.Stroke, StrokeWidth = 7f, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        using var pv = new SKPaint { Color = SKColor.Parse("#FF3B30"), Style = SKPaintStyle.Stroke, StrokeWidth = 7f, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        c.DrawArc(rc, 135f, 270f, false, pt); c.DrawArc(rc, 135f, 180f, false, pv);
        int by = (int)(cy + rad * 0.22f);
        DrawBox(c, (int)cx - 34, by, (int)cx + 34, by + 24, Theme.CardBg, Theme.PrimaryInk);
    }

    public static void DrawCurveGrid(SKCanvas c, int x1, int y1, int x2, int y2, string label)
    {
        DrawWrappedText(c, label, x1 + 4, y1 + 2, x2 - 4, y1 + 20, Theme.PrimaryInk, 9f, true);
        int gx1 = x1 + 6, gy1 = y1 + 20, gx2 = x2 - 6, gy2 = y2 - 6;
        DrawBox(c, gx1, gy1, gx2, gy2, Theme.PrimaryInk, Theme.PrimaryInk);
        using var pg = new SKPaint { Color = SKColor.Parse("#1E293B"), Style = SKPaintStyle.Stroke, StrokeWidth = 1f };
        for (int i = 1; i < 4; i++)
        {
            c.DrawLine(gx1 + (gx2 - gx1) * i / 4f, gy1 + 2, gx1 + (gx2 - gx1) * i / 4f, gy2 - 2, pg);
            c.DrawLine(gx1 + 2, gy1 + (gy2 - gy1) * i / 4f, gx2 - 2, gy1 + (gy2 - gy1) * i / 4f, pg);
        }
    }

    public static void DrawSpinFrame(SKCanvas c, int x1, int y1, int x2, int y2, string label, string unit)
    {
        DrawWrappedText(c, string.IsNullOrEmpty(unit) ? label : $"{label}, {unit}", x1 + 3, y1 + 2, x2 - 3, y1 + 22, Theme.PrimaryInk, 8.5f, true);
        int bw = Math.Min(32, (x2 - x1) / 4), my = (y1 + y2) / 2;
        DrawBox(c, x1 + 6, my - 14, x1 + 6 + bw, my + 18, "#E2E8F0", Theme.PrimaryInk);
        DrawText(c, "-", x1 + 6, my - 14, x1 + 6 + bw, my + 18, Theme.PrimaryInk, 14f, true);
        DrawBox(c, x2 - 6 - bw, my - 14, x2 - 6, my + 18, "#E2E8F0", Theme.PrimaryInk);
        DrawText(c, "+", x2 - 6 - bw, my - 14, x2 - 6, my + 18, Theme.PrimaryInk, 14f, true);
        DrawBox(c, x1 + bw + 10, my - 14, x2 - bw - 10, my + 18, Theme.CardBg, Theme.PrimaryInk);
    }
}


