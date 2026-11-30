using SkiaSharp;
namespace Duit.DwinKit;

public sealed partial class DwinConv
{
    public void Run(string outDir, bool native)
    {
        Directory.CreateDirectory(outDir);
        for (int p = 0; p < Nodes.Count; p++)
        {
            var node = Nodes[p]; ushort pid = (ushort)p;
            var show = new List<IDgusRec>(); var touch = new List<IDgusRec>();
            using var bmp = new SKBitmap(Width, Height);
            using var cv = new SKCanvas(bmp);
            cv.Clear(SKColor.Parse(Theme.WinBg));
            var bodyR = Body(node);
            DrawBox(cv, bodyR.X1 - 2, bodyR.Y1 - 2, bodyR.X2 + 2, bodyR.Y2 + 2, Theme.ScreenBg, Theme.ScreenBorder, 1.8f);
            DrawBox(cv, 8, 8, Width - 8, 8 + TopH, Theme.HeaderBg, Theme.HeaderBorder, 2f);
            DrawText(cv, node.Title.Replace("\n", " "), 220, 8, Width - 180, 8 + TopH, Theme.HeaderTitle, Small ? 11f : 14.5f, true, left: false);
            DrawText(cv, DateTime.Now.ToString("dd.MM.yyyy  HH:mm"), Width - 180, 8, Width - 14, 8 + TopH, Theme.PrimaryInk, Small ? 9f : 11.5f, false, left: false);
            Widgets(node, pid, show, touch, cv);
            Keys(node, pid, show, touch, cv);
            Show.Add(show); Touch.Add(touch); Jpegs.Add(SpriteLib40.Jpeg(bmp));
        }
        if (_hasNumInput) AppendNumpadPage();
        IclFile.Write(Path.Combine(outDir, "32.icl"), Jpegs.Select(j => (j, Width, Height)).ToList());
        WriteDynamicIcl40(Path.Combine(outDir, "40.icl"));
		foreach (var kv in _videoSpecs)
        {
            VideoIclWriter.BuildFromSource(Path.Combine(outDir, $"{kv.Key}.icl"), kv.Value.Path, kv.Value.W, kv.Value.H, kv.Value.Fps);
            string cfg22 = Path.Combine(outDir, "22_Config.bin");
            if (File.Exists(cfg22))
            {
                var mem = File.ReadAllBytes(cfg22);
                int off = kv.Value.Vp * 2;
                if (off + 6 <= mem.Length)
                {
                    mem[off] = 0x5A; mem[off + 1] = 0x01;
                    Be.W16(mem, off + 2, kv.Key);
                    mem[off + 4] = 0x00; mem[off + 5] = 0x00;
                    File.WriteAllBytes(cfg22, mem);
                }
            }
        }

        File13.Write(Path.Combine(outDir, "13TouchFile.bin"), Touch);
        File14.Write(Path.Combine(outDir, "14ShowFile.bin"), Show);
        CfgT5L.Write(Path.Combine(outDir, "T5LCFG.CFG"));
        DwinFontHzkWriter.Write(Path.Combine(outDir, "0_DWIN_ASC.HZK"));
        foreach (var w in Warn.Distinct()) Console.WriteLine(w);
        Console.WriteLine($"[OK] DwinKit ({Theme.Name}): страниц {Nodes.Count}, show {Show.Sum(x => x.Count)}, touch {Touch.Sum(x => x.Count)}");
        if (native) DwinProjectExportBridge.BuildFromDwinSet(outDir, null, Cfg);
    }

    private void CopyFont(string outDir)
    {
        foreach (var root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var d = new DirectoryInfo(root);
            while (d != null)
            {
                string f = Path.Combine(d.FullName, "ReleaseBuild", "DWIN_SET", "0_DWIN_ASC.HZK");
                if (File.Exists(f)) { File.Copy(f, Path.Combine(outDir, "0_DWIN_ASC.HZK"), true); return; }
                d = d.Parent;
            }
        }
    }

    public IEnumerable<(Duit.SoftKeyId Key, Rect R)> KeyRects(MenuNodeConfig? node = null)
    {
        int top = 8 + TopH, bot = Height - 8 - BotH, mh = (bot - top) / 5;
        var l = new[] { Duit.SoftKeyId.L1, Duit.SoftKeyId.L2, Duit.SoftKeyId.L3, Duit.SoftKeyId.L4, Duit.SoftKeyId.L5 };
        var r = new[] { Duit.SoftKeyId.R1, Duit.SoftKeyId.R2, Duit.SoftKeyId.R3, Duit.SoftKeyId.R4, Duit.SoftKeyId.R5 };
        for (int i = 0; i < 5; i++)
        {
            int y1 = top + i * mh + 2, y2 = y1 + mh - 4;
            yield return (l.ElementAt(i), new Rect(10, y1, 8 + SideW - 2, y2));
            yield return (r.ElementAt(i), new Rect(Width - 8 - SideW + 2, y1, Width - 10, y2));
        }
        var b = node != null ? Body(node) : Body();
        var t = new[] { Duit.SoftKeyId.Tab1, Duit.SoftKeyId.Tab2, Duit.SoftKeyId.Tab3, Duit.SoftKeyId.Tab4, Duit.SoftKeyId.Tab5 };
        int tw = (b.X2 - b.X1) / 5;
        for (int i = 0; i < 5; i++)
            yield return (t.ElementAt(i), new Rect(b.X1 + i * tw + 2, bot + 2, b.X1 + (i + 1) * tw - 2, Height - 10));
    }

    public static void DrawBox(SKCanvas c, int x1, int y1, int x2, int y2, string fill, string border, float strokeW = 1.8f)
    {
        using var f = new SKPaint { Color = SKColor.Parse(fill), Style = SKPaintStyle.Fill };
        using var s = new SKPaint { Color = SKColor.Parse(border), Style = SKPaintStyle.Stroke, StrokeWidth = strokeW, IsAntialias = true };
        var rr = new SKRect(x1, y1, x2, y2);
        c.DrawRoundRect(rr, 5, 5, f); c.DrawRoundRect(rr, 5, 5, s);
    }

    public static void DrawText(SKCanvas c, string text, int x1, int y1, int x2, int y2,
        string hex, float size, bool bold, bool left = false, bool right = false)
    {
        using var tf = SKTypeface.FromFamilyName("Arial", bold ? SKFontStyle.Bold : SKFontStyle.Normal);
        using var fnt = new SKFont(tf, size);
        using var p = new SKPaint { Color = SKColor.Parse(hex), IsAntialias = true };
        var lines = text.Split('\n');
        float lh = size + 2.2f, y = y1 + ((y2 - y1) - lines.Length * lh) / 2f + size * 0.85f;
        float x = left ? x1 + 6 : right ? x2 - 6 : (x1 + x2) / 2f;
        foreach (var ln in lines)
        { c.DrawText(ln.Replace("\u25C0", "<").Replace("\u25B6", ">").Replace("◀", "<").Replace("\u25B6", ">").Replace("▶", ">"), x, y, left ? SKTextAlign.Left : right ? SKTextAlign.Right : SKTextAlign.Center, fnt, p); y += lh; }
    }

    private bool _hasNumInput;
    private (int X1, int Y1, int X2, int Y2) GetNumpadRect()
    {
        int w = Math.Min(360, Width - 40), h = Math.Min(280, Height - 40);
        return ((Width - w) / 2, (Height - h) / 2, (Width + w) / 2, (Height + h) / 2);
    }
    private void AppendNumpadPage()
    {
        ushort pid = (ushort)Nodes.Count;
        var touch = new List<IDgusRec>();
        using var bmp = new SKBitmap(Width, Height);
        using var cv = new SKCanvas(bmp);
        cv.Clear(SKColor.Parse(Theme.WinBg));
        var (kx1, ky1, kx2, ky2) = GetNumpadRect();
        DrawBox(cv, kx1, ky1 - 68, kx2, ky1 - 10, Theme.CardBg, Theme.PrimaryInk, 2.5f);
        DrawBox(cv, kx1, ky1, kx2, ky2, Theme.CardBg, Theme.PrimaryInk, 2.5f);
        var keys = new (string L, ushort C, string S)[,] {
            { ("7",0x37,"Key"),("8",0x38,"Key"),("9",0x39,"Key"),("<-",0x08,"Accent") },
            { ("4",0x34,"Key"),("5",0x35,"Key"),("6",0x36,"Key"),("ESC",0xF0,"Danger") },
            { ("1",0x31,"Key"),("2",0x32,"Key"),("3",0x33,"Key"),("C",0xF2,"Accent") },
            { ("-",0x2D,"Key"),("0",0x30,"Key"),(".",0x2E,"Key"),("OK",0xF1,"Active") }
        };
        int pad = 10, gap = 8, cw = (kx2 - kx1 - 36) / 4, ch = (ky2 - ky1 - 36) / 4;
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++) {
                var (l, code, s) = keys[r, c];
                int bx1 = kx1 + pad + c * (cw + gap), by1 = ky1 + pad + r * (ch + gap);
                DrawBox(cv, bx1, by1, bx1 + cw, by1 + ch, s == "Active" ? Theme.KeyAccentBg : s == "Danger" ? "#DC2626" : s == "Accent" ? Theme.CardBg : Theme.KeyBg, Theme.KeyBorder, 2f); DrawText(cv, l, bx1, by1, bx1 + cw, by1 + ch, s == "Active" ? Theme.KeyAccentFg : s == "Danger" ? "#FFFFFF" : Theme.PrimaryInk, 18f, true);
                touch.Add(new TouchFE01KeyboardKey { Page = pid, KeyCode = code, X1 = bx1, Y1 = by1, X2 = bx1 + cw, Y2 = by1 + ch });
            }
        Show.Add(new List<IDgusRec>()); Touch.Add(touch); Jpegs.Add(SpriteLib40.Jpeg(bmp));
    }
}