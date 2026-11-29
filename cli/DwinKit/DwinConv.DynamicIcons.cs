using System.Text.RegularExpressions;
using SkiaSharp;

namespace Duit.DwinKit;

public sealed partial class DwinConv
{
    private readonly List<(byte[] Jpg, int W, int H)> _sprites40 = new();
    private bool _sprites40Init;

    private void EnsureBaseSprites40()
    {
        if (_sprites40Init) return;
        _sprites40Init = true;
        _sprites40.Clear();

        string[] chars = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "-" };
        foreach (var ch in chars)
            _sprites40.Add(RenderArtisticGlyph(ch, 22, 38, Theme.ScreenBg, Theme.PrimaryInk));

        var states = new (string T, string Bg, string Fg)[]
        {
            ("РћРўРљР›Р®Р§Р•РќРћ", "#334155", "#FFFFFF"),
            ("Р’РљР›Р®Р§Р•РќРћ",  "#15803D", "#FFFFFF"),
            ("РђР’РђР РРЇ!",   "#DC2626", "#FFFFFF")
        };
        foreach (var (t, bg, fg) in states)
        {
            using var bmp = new SKBitmap(160, 36);
            using var c = new SKCanvas(bmp);
            c.Clear(SKColor.Parse(bg));
            DrawText(c, t, 0, 0, 160, 36, fg, 13f, true);
            _sprites40.Add((SpriteLib40.Jpeg(bmp), 160, 36));
        }

        using (var bmp = new SKBitmap(14, 24))
        using (var c = new SKCanvas(bmp))
        {
            c.Clear(SKColor.Parse("#E11D48"));
            using var pen = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 2f };
            c.DrawRect(1, 1, 12, 22, pen);
            _sprites40.Add((SpriteLib40.Jpeg(bmp), 14, 24));
        }
    }

    private static (byte[] Jpg, int W, int H) RenderArtisticGlyph(string ch, int w, int h, string bgHex, string fgHex)
    {
        using var bmp = new SKBitmap(w, h);
        using var c = new SKCanvas(bmp);
        c.Clear(SKColor.Parse(bgHex));
        using var tf = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold);
        float fontSize = Math.Clamp(h * 0.82f, 14f, 64f);
        using var fnt = new SKFont(tf, fontSize);
        using var pnt = new SKPaint { Color = SKColor.Parse(fgHex), IsAntialias = true };
        c.DrawText(ch, w / 2f, h * 0.78f, SKTextAlign.Center, fnt, pnt);
        return (SpriteLib40.Jpeg(bmp), w, h);
    }

    private (ushort Icon0, int CharW, int CharH) AllocCustomArtisticDigits(int boxW, int boxH, int totalChars)
    {
        EnsureBaseSprites40();
        int availW = Math.Max(40, boxW - 12);
        int availH = Math.Max(22, boxH - 8);
        int cw = Math.Clamp(availW / Math.Max(1, totalChars), 12, 42);
        int ch = Math.Clamp(availH, 22, 68);
        if (cw > (int)(ch * 0.65)) cw = Math.Max(12, (int)(ch * 0.62));

        ushort startIdx = (ushort)_sprites40.Count;
        string[] chars = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "-" };
        foreach (var chStr in chars)
            _sprites40.Add(RenderArtisticGlyph(chStr, cw, ch, Theme.ScreenBg, Theme.PrimaryInk));

        return (startIdx, cw, ch);
    }
    private byte[]? _lastModeKeyZeroJpeg;
    private bool TryEmitDynamicModeKey(
        MenuNodeConfig node, ushort pid, SoftKeyId key, Rect r, SoftKeyConfig sk,
        string baseBg, string baseFg, bool inPolyZone, List<IDgusRec> show, List<IDgusRec> touch)
    {
        string raw = sk.Label ?? "";
        var m = Regex.Match(raw, @"\{([A-Za-z0-9_]+):([^}]+)\}");
        if (!m.Success) return false;

        string tag = m.Groups.OfType<Group>().ElementAt(1).Value.Trim();
        var options = m.Groups.OfType<Group>().ElementAt(2).Value.Split('/')
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .ToArray();
        if (options.Length < 2) return false;

        string prefix = raw.Substring(0, m.Index).Replace("\\n", " ").Replace("\n", " ").Trim();
        string suffix = raw.Substring(m.Index + m.Length).Replace("\\n", " ").Replace("\n", " ").Trim();

        EnsureBaseSprites40();
        int w = Math.Max(24, r.W);
        int h = Math.Max(24, r.H);
        ushort iconStart = (ushort)_sprites40.Count;

        for (int activeIdx = 0; activeIdx < options.Length; activeIdx++)
        {
            using var bmp = new SKBitmap(w, h);
            using var c = new SKCanvas(bmp);
            c.Clear(SKColor.Parse(baseBg));
            DrawBox(c, 0, 0, w - 1, h - 1, baseBg, "#0F172A", 1.8f);

            int curY = 4;
            if (!string.IsNullOrEmpty(prefix))
            {
                DrawWrappedText(c, prefix, 4, curY, w - 4, curY + 18, baseFg, 8.2f, true);
                curY += 17;
            }

            int bodyBottom = string.IsNullOrEmpty(suffix) ? h - 4 : h - 18;
            float fontSize = (Width / 580f) * 8.2f;
            using var tfReg = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;
            using var tfBold = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;
            using var fntReg = new SKFont(tfReg, fontSize);
            using var fntBold = new SKFont(tfBold, fontSize);
            using var pDim = new SKPaint { Color = SKColor.Parse("#94A3B8"), IsAntialias = true };
            using var pAct = new SKPaint { Color = SKColor.Parse(Theme.PrimaryInk), IsAntialias = true };
            var rows = new List<List<(string Txt, float W, bool Act)>>();
            var curRow = new List<(string Txt, float W, bool Act)>();
            float curRowW = 0, maxRowW = w - 10;
            for (int i = 0; i < options.Length; i++) {
                bool isAct = i == activeIdx;
                string opt = options[i];
                string sep = i < options.Length - 1 ? "; " : "";
                float wOpt = (isAct ? fntBold : fntReg).MeasureText(opt);
                float wSep = fntReg.MeasureText(sep);
                if (curRow.Count > 0 && curRowW + wOpt > maxRowW) { rows.Add(curRow); curRow = new(); curRowW = 0; }
                curRow.Add((opt, wOpt, isAct)); curRowW += wOpt;
                if (sep.Length > 0) { curRow.Add((sep, wSep, false)); curRowW += wSep; }
            }
            if (curRow.Count > 0) rows.Add(curRow);
            float lh = fontSize + 2.5f;
            float startY = curY + Math.Max(0, ((bodyBottom - curY) - rows.Count * lh) / 2f) + fontSize * 0.85f;
            for (int rIdx = 0; rIdx < rows.Count; rIdx++) {
                float totW = rows[rIdx].Sum(t => t.W);
                float px = (w - totW) / 2f;
                foreach (var seg in rows[rIdx]) {
                    c.DrawText(seg.Txt, px, startY + rIdx * lh, SKTextAlign.Left, seg.Act ? fntBold : fntReg, seg.Act ? pAct : pDim);
                    px += seg.W;
                }
            }
            if (!string.IsNullOrEmpty(suffix))
                DrawWrappedText(c, suffix, 4, bodyBottom, w - 4, h - 2, baseFg, 7.8f, false);

            var jpgBytes = SpriteLib40.Jpeg(bmp); if (activeIdx == 0) _lastModeKeyZeroJpeg = jpgBytes; _sprites40.Add((jpgBytes, w, h));
        }

        ushort iconEnd = (ushort)(iconStart + options.Length - 1);
        var (vp, _) = Tag(tag, node.Id);
        show.Add(new Show00VariableIcon
        {
            Vp = vp,
            X = r.X1,
            Y = r.Y1,
            VMin = 0,
            VMax = (short)(options.Length - 1),
            IconMin = iconStart,
            IconMax = iconEnd,
            Lib = 40
        });

        touch.Add(new TouchFE02Incremental
        {
            Page = pid,
            Vp = vp,
            Up = true,
            Loop = true,
            Step = 1,
            Min = 0,
            Max = (short)(options.Length - 1),
            X1 = r.X1,
            Y1 = r.Y1,
            X2 = r.X2,
            Y2 = r.Y2
        });
        return true;
    }

    private void WriteDynamicIcl40(string path)
    {
        EnsureBaseSprites40();
        IclFile.Write(path, _sprites40);
    }
}


