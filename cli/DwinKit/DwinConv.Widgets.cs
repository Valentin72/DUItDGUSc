using Duit;
namespace Duit.DwinKit;

public sealed partial class DwinConv
{
	private readonly Dictionary<byte, (string Path, int W, int H, byte Fps, ushort Vp)> _videoSpecs = new();

    private Rect? GetSoftKeyRect(SoftKeyId key)
    {
        int topY = 8 + TopH + 3;
        int botY = Height - 8 - BotH - 3;
        int sideH = Math.Max(10, (botY - topY) / 5);
        int tabX1 = 8 + SideW + 3;
        int tabX2 = Width - 8 - SideW - 3;
        int tabW = Math.Max(10, (tabX2 - tabX1) / 5);

        return key switch
        {
            SoftKeyId.L1 => new Rect(8, topY + 0 * sideH + 2, 8 + SideW, topY + 1 * sideH - 2),
            SoftKeyId.L2 => new Rect(8, topY + 1 * sideH + 2, 8 + SideW, topY + 2 * sideH - 2),
            SoftKeyId.L3 => new Rect(8, topY + 2 * sideH + 2, 8 + SideW, topY + 3 * sideH - 2),
            SoftKeyId.L4 => new Rect(8, topY + 3 * sideH + 2, 8 + SideW, topY + 4 * sideH - 2),
            SoftKeyId.L5 => new Rect(8, topY + 4 * sideH + 2, 8 + SideW, botY - 2),
            SoftKeyId.R1 => new Rect(Width - 8 - SideW, topY + 0 * sideH + 2, Width - 8, topY + 1 * sideH - 2),
            SoftKeyId.R2 => new Rect(Width - 8 - SideW, topY + 1 * sideH + 2, Width - 8, topY + 2 * sideH - 2),
            SoftKeyId.R3 => new Rect(Width - 8 - SideW, topY + 2 * sideH + 2, Width - 8, topY + 3 * sideH - 2),
            SoftKeyId.R4 => new Rect(Width - 8 - SideW, topY + 3 * sideH + 2, Width - 8, topY + 4 * sideH - 2),
            SoftKeyId.R5 => new Rect(Width - 8 - SideW, topY + 4 * sideH + 2, Width - 8, botY - 2),
            SoftKeyId.Tab1 => new Rect(tabX1 + 0 * tabW + 2, Height - 8 - BotH, tabX1 + 1 * tabW - 2, Height - 8),
            SoftKeyId.Tab2 => new Rect(tabX1 + 1 * tabW + 2, Height - 8 - BotH, tabX1 + 2 * tabW - 2, Height - 8),
            SoftKeyId.Tab3 => new Rect(tabX1 + 2 * tabW + 2, Height - 8 - BotH, tabX1 + 3 * tabW - 2, Height - 8),
            SoftKeyId.Tab4 => new Rect(tabX1 + 3 * tabW + 2, Height - 8 - BotH, tabX1 + 4 * tabW - 2, Height - 8),
            SoftKeyId.Tab5 => new Rect(tabX1 + 4 * tabW + 2, Height - 8 - BotH, tabX2 - 2, Height - 8),
            _ => null
        };
    }

    private void Widgets(MenuNodeConfig node, ushort pid, List<IDgusRec> show, List<IDgusRec> touch, SkiaSharp.SKCanvas cv)
    {
        var body = Body(node);
        int rows = Math.Max(1, node.Layout.Rows), cols = Math.Max(1, node.Layout.Columns);
        int cw = body.W / cols, ch = body.H / rows;
        var zones = node.Layout.Widgets
            .Where(w => w.Parameters.TryGetValue("Zone", out var z) && !string.IsNullOrWhiteSpace(z))
            .GroupBy(w => w.Parameters["Zone"]);
        foreach (var zg in zones)
        {
            string zCol = zg.Select(w => w.Parameters.GetValueOrDefault("ZoneColor", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "#EA580C";
            string polyKeysRaw = zg.Select(w => w.Parameters.GetValueOrDefault("ZonePolyKeys", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
            var rects = zg.Select(w => new Rect(
                body.X1 + w.Col * cw + 2,
                body.Y1 + w.Row * ch + 2,
                body.X1 + (w.Col + w.ColSpan) * cw - 2,
                body.Y1 + (w.Row + w.RowSpan) * ch - 2)).ToList();

            foreach (var keyName in polyKeysRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Enum.TryParse<SoftKeyId>(keyName, true, out var skId))
                {
                    var kr = GetSoftKeyRect(skId);
                    if (kr != null) rects.Add(kr);
                }
            }
            DrawPolyZone(cv, rects, zCol);
        }
        var ordered = node.Layout.Widgets.OrderBy(w => w.WidgetType == "Basic.GroupBox" ? 0 : 1);
        foreach (var w in ordered)
        {
            if (w.Parameters.TryGetValue("PolySpacer", out var sp) && sp == "1")
                continue;

            bool isFree = w.X.HasValue || w.Y.HasValue || node.Layout.Mode.Equals("Free", StringComparison.OrdinalIgnoreCase); double sx = body.W / 730.0, sy = body.H / 472.0; bool inGrp = !isFree && node.Layout.Widgets.Any(g => g.WidgetType == "Basic.GroupBox" && w.Row >= g.Row && w.Row < g.Row + g.RowSpan && w.Col >= g.Col && w.Col < g.Col + g.ColSpan); int x1 = isFree ? Math.Clamp(body.X1 + (int)Math.Round((w.X ?? 0) * sx) + 2, body.X1 + 2, body.X2 - 26) : (body.X1 + w.Col * cw + 4); int y1 = isFree ? Math.Clamp(body.Y1 + (int)Math.Round((w.Y ?? 0) * sy) + 2, body.Y1 + 2, body.Y2 - 22) : (body.Y1 + w.Row * ch + (inGrp && w.WidgetType != "Basic.GroupBox" ? 11 : 3)); int x2 = isFree ? Math.Clamp(x1 + Math.Max(24, (int)Math.Round((w.Width ?? 160) * sx) - 4), x1 + 24, body.X2 - 2) : (x1 + w.ColSpan * cw - 6); int y2 = isFree ? Math.Clamp(y1 + Math.Max(20, (int)Math.Round((w.Height ?? 60) * sy) - 4), y1 + 20, body.Y2 - 2) : (y1 + w.RowSpan * ch - 6);
            string P(string k, string d) => w.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : d;
            if (w.WidgetType == "Basic.GroupBox")
            {
                DrawGroupFrame(cv, x1 - 1, y1 + 2, x2 + 1, y2 + 1, P("Color", "#005A9E"));
                continue;
            }
            if (w.WidgetType == "Basic.Button")
            {
                bool inZ = w.Parameters.ContainsKey("Zone") && !string.IsNullOrWhiteSpace(w.Parameters["Zone"]);
                DrawGridButton(cv, x1 + 4, y1 + 4, x2 - 4, y2 - 4, P("Label", "Кнопка"), inZ ? "ZoneBtn" : P("Style", "Accent"));
                string nav = P("Nav", "");
                if (!string.IsNullOrEmpty(nav))
                    touch.Add(new Touch00PageSwitch { Page = pid, Target = ResolveNav(node, nav), X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 });
                else
                    AddKeyAction(node, pid, new Rect(x1, y1, x2, y2), P("Action", "ToggleMode"), P("Param", ""), touch);
                continue;
            }
            bool inZone = w.Parameters.ContainsKey("Zone") && !string.IsNullOrWhiteSpace(w.Parameters["Zone"]);
            bool noBorder = w.WidgetType == "Basic.Text" && (P("Border", "1") == "0" || P("Transparent", "0") == "1"); if (!inZone && !noBorder) DrawBox(cv, x1, y1, x2, y2, Theme.CardBg, Theme.PrimaryInk, 1.5f);
            string tag = P("Var", "Voltage"), lbl = NiceTitle(tag, P("Label", "")), unit = P("Unit", "");
            var (vp, sc) = Tag(tag, node.Id);
            byte frac = DwinVpMap.FracDigits(sc);
            switch (w.WidgetType)
            {
                                case "Basic.ArtisticVar":
                {
                    DrawWrappedText(cv, (string.IsNullOrEmpty(unit) || lbl.Contains("(")) ? lbl : string.Concat(lbl, ", ", unit), x1 + 3, y1 + 2, x2 - 3, y1 + 22, Theme.PrimaryInk, 9.5f, true);
                    DrawBox(cv, x1 + 8, y1 + 22, x2 - 8, y2 - 6, Theme.ScreenBg, Theme.KeyBorder, 1.5f);
                    byte nInt = byte.TryParse(P("IntDigits", "3"), out var idA) ? (byte)Math.Clamp((int)idA, 1, 8) : (byte)3;
                    byte nDot = byte.TryParse(P("FracDigits", ""), out var fdA) ? (byte)Math.Clamp((int)fdA, 0, 5) : frac;
                    int chars = nInt + nDot + (nDot > 0 ? 1 : 0);
                    var (icon0, cwA, chA) = AllocCustomArtisticDigits(x2 - x1 - 16, y2 - y1 - 28, chars);
                    int artX = x1 + 8 + Math.Max(4, ((x2 - x1 - 16) - chars * cwA) / 2);
                    int artY = y1 + 22 + Math.Max(2, ((y2 - y1 - 28) - chA) / 2);
                    show.Add(new Show03ArtisticVar { Vp = vp, X = artX, Y = artY, Icon0 = icon0, NInt = nInt, NDot = nDot, Lib = 40 });
                    break;
                }                case "Basic.IconVar":
                {
                    DrawWrappedText(cv, lbl, x1 + 3, y1 + 2, x2 - 3, y1 + 22, Theme.PrimaryInk, 9f, true);
                    var stArr = P("States", "OFF, ON, ERR").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    EnsureBaseSprites40();
                    int sw = Math.Max(40, x2 - x1 - 16), sh = Math.Max(22, y2 - y1 - 28);
                    ushort stStart = (ushort)_sprites40.Count;
                    for (int si = 0; si < stArr.Length; si++)
                    {
                        string bgS = si == 0 ? "#1E293B" : (si == 1 ? "#15803D" : "#B91C1C");
                        using var sbmp = new SkiaSharp.SKBitmap(sw, sh);
                        using var scv = new SkiaSharp.SKCanvas(sbmp);
                        scv.Clear(SkiaSharp.SKColor.Parse(bgS));
                        DrawBox(scv, 0, 0, sw - 1, sh - 1, bgS, Theme.PrimaryInk, 1.5f);
                        DrawWrappedText(scv, stArr[si], 2, 0, sw - 2, sh, "#FFFFFF", 9.5f, true);
                        _sprites40.Add((SpriteLib40.Jpeg(sbmp), sw, sh));
                    }
                    if (stArr.Length > 0)
                        show.Add(new Show00VariableIcon { Vp = vp, X = Math.Max(x1 + 8, (x1 + x2) / 2 - 80), Y = (y1 + y2) / 2 - 16, VMin = 0, VMax = (short)(stArr.Length - 1), IconMin = stStart, IconMax = (ushort)(stStart + stArr.Length - 1), Lib = 40 });
                    break;
                }
                case "Basic.SpinBox":
                    DrawSpinFrame(cv, x1, y1, x2, y2, lbl, unit);
                    double st = double.Parse(P("Step", "1"), System.Globalization.CultureInfo.InvariantCulture);
                    double mn = double.Parse(P("Min", "0"), System.Globalization.CultureInfo.InvariantCulture);
                    double mx = double.Parse(P("Max", "1000"), System.Globalization.CultureInfo.InvariantCulture);
                    int bw = Math.Min(32, (x2 - x1) / 4), my = (y1 + y2) / 2;
                    touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, X1 = x1 + 6, Y1 = my - 14, X2 = x1 + 6 + bw, Y2 = my + 18,
                        Up = false, Step = RawU(st, sc), Min = RawS(mn, sc), Max = RawS(mx, sc) });
                    touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, X1 = x2 - 6 - bw, Y1 = my - 14, X2 = x2 - 6, Y2 = my + 18,
                        Up = true, Step = RawU(st, sc), Min = RawS(mn, sc), Max = RawS(mx, sc) });
                    byte sbInt = byte.TryParse(P("IntDigits", "4"), out var sbi) ? (byte)Math.Clamp((int)sbi, 1, 8) : (byte)4; byte sbDot = byte.TryParse(P("FracDigits", ""), out var sbd) ? (byte)Math.Clamp((int)sbd, 0, 5) : frac; show.Add(new Show10DataVar { Vp = vp, X = (x1 + x2) / 2 - (sbInt + sbDot) * 4, Y = my - 8, Color565 = Theme.PrimaryInk565, FontIdx = 12, NInt = sbInt, NDot = sbDot });
                    break;
                case "Basic.Progress":
                    int maxP = int.TryParse(P("Max", "100"), out var mp) ? mp : 100;
                    DrawSliderTrack(cv, x1, y1, x2, y2, lbl, maxP);
                    show.Add(new Show02Slider { Vp = vp, XBegin = x1 + 12, XEnd = x2 - 26, Y = (y1 + y2) / 2 - 6,
                        VBegin = 0, VEnd = RawS(maxP, sc), IconId = 15, Lib = 40 });
                    break;
                case "Basic.Curve":
                    DrawCurveGrid(cv, x1, y1, x2, y2, lbl);
                    show.Add(new Show20Curve { X1 = x1 + 8, Y1 = y1 + 22, X2 = x2 - 8, Y2 = y2 - 8,
                        YCentral = (y1 + 22 + y2 - 8) / 2, Channel = byte.Parse(P("Channel", "0")) });
                    break;
                case "Basic.Gauge":
                    DrawGaugeArc(cv, x1, y1, x2, y2, string.IsNullOrEmpty(unit) ? lbl : string.Concat(lbl, " (", unit, ")"));
                    show.Add(new Show10DataVar { Vp = vp, X = (x1 + x2) / 2 - 26, Y = (y1 + y2) / 2 + 12, Color565 = Theme.PrimaryInk565, FontIdx = 12, NInt = 3, NDot = frac });
                    break;
                case "Basic.Image":
                {
                    string imgPath = P("Path", P("Source", P("ImagePath", "")));
                    if (!string.IsNullOrWhiteSpace(imgPath) && !File.Exists(imgPath))
                    {
                        string fn = Path.GetFileName(imgPath);
                        string[] cands = { Path.Combine(AppContext.BaseDirectory, imgPath), Path.Combine(AppContext.BaseDirectory, "assets", fn), Path.Combine(AppContext.BaseDirectory, "config", fn), Path.Combine(Directory.GetCurrentDirectory(), imgPath), Path.Combine(Directory.GetCurrentDirectory(), "assets", fn) };
                        imgPath = cands.FirstOrDefault(File.Exists) ;
                    }
                    if (!string.IsNullOrWhiteSpace(imgPath) && File.Exists(imgPath))
                    {
                        using var bmp = SkiaSharp.SKBitmap.Decode(imgPath);
                        if (bmp != null && bmp.Width > 0 && bmp.Height > 0)
                        {
                            int rx1 = Math.Max(x1 + 2, body.X1 + 2), ry1 = Math.Max(y1 + 2, body.Y1 + 2);
                            int rx2 = Math.Min(x2 - 2, body.X2 - 2), ry2 = Math.Min(y2 - 2, body.Y2 - 2);
                            float boxW = Math.Max(4, rx2 - rx1), boxH = Math.Max(4, ry2 - ry1);
                            float scale = Math.Min(boxW / bmp.Width, boxH / bmp.Height);
                            float dw = bmp.Width * scale, dh = bmp.Height * scale;
                            float dx = rx1 + (boxW - dw) / 2f, dy = ry1 + (boxH - dh) / 2f;
                            cv.Save();
                            cv.ClipRect(new SkiaSharp.SKRect(rx1, ry1, rx2, ry2));
                            using var paint = new SkiaSharp.SKPaint { IsAntialias = true };
                            cv.DrawBitmap(bmp, new SkiaSharp.SKRect(dx, dy, dx + dw, dy + dh), paint);
                            cv.Restore();
                        }
                    }
                    break;
                }
                case "Basic.Svg":
                    DrawSvg(cv, P("PathData", ""), P("Stroke", Theme.PrimaryInk), x1, y1, x2, y2);
                    break;
                case "Basic.NumInput": { int nw = Math.Min(260, x2 - x1 - 16), nh = Math.Min(56, y2 - y1 - 16); int nx1 = (x1 + x2 - nw) / 2, ny1 = (y1 + y2 - nh) / 2; x1 = nx1; x2 = nx1 + nw; y1 = ny1; y2 = ny1 + nh; } if (true)
                {
                    _hasNumInput = true;
                    DrawSpinFrame(cv, x1, y1, x2, y2, lbl, unit);
                    double niSt = double.Parse(P("Step", "1"), System.Globalization.CultureInfo.InvariantCulture);
                    double niMn = double.Parse(P("Min", "0"), System.Globalization.CultureInfo.InvariantCulture);
                    double niMx = double.Parse(P("Max", "1000"), System.Globalization.CultureInfo.InvariantCulture);
                    int niBw = Math.Min(32, (x2 - x1) / 4), niMy = (y1 + y2) / 2;
                    touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, X1 = x1 + 6, Y1 = niMy - 14, X2 = x1 + 6 + niBw, Y2 = niMy + 18, Up = false, Step = RawU(niSt, sc), Min = RawS(niMn, sc), Max = RawS(niMx, sc) });
                    touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, X1 = x2 - 6 - niBw, Y1 = niMy - 14, X2 = x2 - 6, Y2 = niMy + 18, Up = true, Step = RawU(niSt, sc), Min = RawS(niMn, sc), Max = RawS(niMx, sc) });
                    var (kx1, ky1, kx2, ky2) = GetNumpadRect();
                    int dispX = (x1 + x2) / 2 - 24, dispY = niMy - 8;
                    byte niInt = byte.TryParse(P("IntDigits", "4"), out var nii) ? (byte)Math.Clamp((int)nii, 1, 8) : (byte)4; byte niDot = byte.TryParse(P("FracDigits", ""), out var nid) ? (byte)Math.Clamp((int)nid, 0, 5) : frac; touch.Add(new TouchFE00DataInput { Page = pid, Vp = vp, X1 = x1 + niBw + 10, Y1 = niMy - 14, X2 = x2 - niBw - 10, Y2 = niMy + 18, DispX = dispX, DispY = dispY, KbX1 = kx1, KbY1 = ky1, KbX2 = kx2, KbY2 = ky2, Color565 = Theme.PrimaryInk565, IntDigits = niInt, FracDigits = niDot, VarType = (byte)(niMn < 0 ? 5 : 0), KbPage = (ushort)Nodes.Count });
                    show.Add(new Show10DataVar { Vp = vp, X = dispX, Y = dispY, Color565 = Theme.PrimaryInk565, FontIdx = 12, NInt = niInt, NDot = niDot });
                    break;
                }
                case "Basic.Video":
                {
                    int vx1 = x1 + 4, vy1 = y1 + 4, vw = Math.Max(16, (x2 - x1 - 8) & ~3), vh = Math.Max(16, (y2 - y1 - 8) & ~3);
                    DrawBox(cv, vx1 - 1, vy1 - 1, vx1 + vw + 1, vy1 + vh + 1, Theme.ScreenBg, Theme.PrimaryInk, 1.2f);
                    byte vid = byte.TryParse(P("VideoId", "42"), out var vId) ? vId : (byte)42;
                    byte loop = P("Loop", "1") == "0" ? (byte)0 : (byte)1;
                    byte fps = byte.TryParse(P("Fps", "23"), out var fV) ? (byte)Math.Clamp((int)fV, 1, 30) : (byte)23;
                    string vSrc = P("Path", P("Source", ""));
                    _videoSpecs[vid] = (vSrc, vw, vh, fps, vp);
                    show.Add(new Show0AVideo { Vp = vp, X = vx1, Y = vy1, Width = vw, Height = vh, VideoId = vid, Loop = loop, Fps = fps });
                    break;
                }
				case "Basic.Graphic":
                {
                    int gx1 = x1 + 4, gy1 = y1 + 4, gx2 = x2 - 4, gy2 = y2 - 4;
                    DrawBox(cv, gx1, gy1, gx2, gy2, Theme.ScreenBg, Theme.PrimaryInk, 1.2f);
                    DrawWrappedText(cv, string.Concat("GFX: ", P("Label", lbl)), gx1 + 4, gy1 + 2, gx2 - 4, gy2 - 2, Theme.SecondaryInk, 9.5f, true);
                    byte mode = byte.TryParse(P("Mode", "2"), out var mV) ? (byte)Math.Clamp((int)mV, 1, 4) : (byte)2;
                    ushort col565 = !string.IsNullOrWhiteSpace(P("Color", "")) ? DwinThemePalette.ToRgb565(P("Color", "#00E676")) : Theme.PrimaryInk565;
                    show.Add(new Show21Graphic { Vp = vp, X1 = gx1, Y1 = gy1, X2 = gx2, Y2 = gy2, Color565 = col565, Mode = mode });
                    break;
                }
                case "Basic.ScrollText":
                {
                    int sx1 = x1 + 4, sy1 = y1 + 4, sx2 = x2 - 4, sy2 = y2 - 4;
                    DrawBox(cv, sx1, sy1, sx2, sy2, Theme.CardBg, Theme.PrimaryInk, 1.2f);
                    DrawWrappedText(cv, P("Text", P("Label", "Бегущая строка")), sx1 + 4, sy1 + 2, sx2 - 4, sy2 - 2, Theme.PrimaryInk, 10f, true);
                    byte spd = byte.TryParse(P("Speed", "3"), out var spV) ? (byte)Math.Clamp((int)spV, 1, 10) : (byte)3;
                    byte fSz = (byte)(sy2 - sy1 >= 34 ? 16 : 12);
                    show.Add(new Show07ScrollText { Vp = vp, X1 = sx1 + 2, Y1 = sy1 + 2, X2 = sx2 - 2, Y2 = sy2 - 2, Color565 = Theme.PrimaryInk565, FontSize = fSz, Speed = spd });
                    break;
                }
                case "Basic.DragSlider":
                {
                    int maxSl = int.TryParse(P("Max", "100"), out var msl) ? msl : 100;
                    DrawSliderTrack(cv, x1, y1, x2, y2, lbl, maxSl);
                    show.Add(new Show02Slider { Vp = vp, XBegin = x1 + 12, XEnd = x2 - 26, Y = (y1 + y2) / 2 - 6, VBegin = 0, VEnd = RawS(maxSl, sc), IconId = 15, Lib = 40 });
                    break;
                }
                case "Basic.Clock":
                {
                    int cx = (x1 + x2) / 2 - 76, cy = (y1 + y2) / 2 - 8;
                    show.Add(new Show12RtcClock { X = x1 + 10, Y = (y1 + y2) / 2 - 8, Color565 = Theme.PrimaryInk565, FontSize = 14 });
                    break;
                }
                                case "Basic.QrCode":
                {
                    int sz = Math.Min(x2 - x1 - 12, y2 - y1 - 12);
                    int qx = (x1 + x2 - sz) / 2, qy = (y1 + y2 - sz) / 2;
                    byte pxSz = (byte)Math.Clamp(sz / 29, 2, 12);
                    show.Add(new Show06QrCode { Vp = vp, X = qx, Y = qy, PixelSize = pxSz });
                    break;
                }
                case "Basic.TextVar":
                    DrawWrappedText(cv, P("Text", lbl), x1 + 4, y1 + 4, x2 - 4, y2 - 4, Theme.PrimaryInk, 11f, true);
                    break;
                case "Basic.Animation":
                {
                    string ap = P("Path", P("Source", ""));
                    string fi = Directory.Exists(ap) ? Directory.GetFiles(ap).FirstOrDefault(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) ?? "" : ap;
                    if (!string.IsNullOrWhiteSpace(fi) && File.Exists(fi))
                    {
                        using var bmp = SkiaSharp.SKBitmap.Decode(fi);
                        if (bmp != null && bmp.Width > 0 && bmp.Height > 0)
                        {
                            float abw = Math.Max(4, x2 - x1 - 8), abh = Math.Max(4, y2 - y1 - 8), scImg = Math.Min(abw / bmp.Width, abh / bmp.Height);
                            float dw = bmp.Width * scImg, dh = bmp.Height * scImg;
                            cv.DrawBitmap(bmp, new SkiaSharp.SKRect(x1 + 4 + (abw - dw) / 2f, y1 + 4 + (abh - dh) / 2f, x1 + 4 + (abw + dw) / 2f, y1 + 4 + (abh + dh) / 2f));
                        }
                    }
                    break;
                }
                case "Basic.Text":
                {
                    cv.Save();
                    cv.ClipRect(new SkiaSharp.SKRect(x1 + 2, y1 + 2, x2 - 2, y2 - 2));
                    float fSz = (Width / 760f) * (float.TryParse(P("FontSize", "14"), out var fsT) ? fsT : 14f);
                    bool isLeft = !P("Align", "").Equals("Center", StringComparison.OrdinalIgnoreCase) && P("Text", "").Contains("\n"); DrawWrappedText(cv, P("Text", P("Label", "")), x1 + 6, y1 + 4, x2 - 6, y2 - 4, P("Color", Theme.PrimaryInk), fSz * 0.92f, !isLeft);
                    cv.Restore();
                    break;
                }
				case "Basic.BitIcon":
                {
                    byte bitIdx = byte.TryParse(P("Bit", "0"), out var bi) ? (byte)Math.Clamp((int)bi, 0, 15) : (byte)0;
                    DrawWrappedText(cv, string.Concat(lbl, " [b", bitIdx, "]"), x1 + 3, y1 + 2, x2 - 3, y1 + 22, Theme.PrimaryInk, 9f, true);
                    int bwBit = Math.Min(118, x2 - x1 - 12), bx = (x1 + x2 - bwBit) / 2, by = (y1 + y2) / 2 - 10;
                    DrawBox(cv, bx, by, bx + bwBit, by + 34, "#1E293B", Theme.PrimaryInk);
                    DrawText(cv, string.Concat("BIT ", bitIdx, ": 0/1"), bx + 2, by + 17, bx + bwBit - 2, by + 33, Theme.CardBg, 7.5f, false);
                    show.Add(new Show05BitIcon { Vp = vp, X = (x1 + x2) / 2 - 6, Y = by + 2, Icon0 = 12, Icon1 = 13, BitIndex = bitIdx, Lib = 40 });
                    break;
                }
				case "Basic.Dial":
                {
                    DrawGaugeArc(cv, x1, y1, x2, y2, string.IsNullOrEmpty(unit) ? lbl : string.Concat(lbl, " (", unit, ")"));
                    double dMin = double.Parse(P("Min", "0"), System.Globalization.CultureInfo.InvariantCulture);
                    double dMax = double.Parse(P("Max", "100"), System.Globalization.CultureInfo.InvariantCulture);
                    short aStart = short.TryParse(P("AngleStart", "-135"), out var asV) ? asV : (short)-135;
                    short aEnd = short.TryParse(P("AngleEnd", "135"), out var aeV) ? aeV : (short)135;
                    int cx = (x1 + x2) / 2, cy = y1 + (int)((y2 - y1) * 0.56);
                    show.Add(new Show04DialRotation { Vp = vp, CenterX = cx, CenterY = cy, IconId = 15, VMin = RawS(dMin, sc), VMax = RawS(dMax, sc), AngleStart = aStart, AngleEnd = aEnd, Lib = 40 });
                    break;
                }

                default:
                    if (w.WidgetType == "Basic.TagText")
                    {
                        DrawWrappedText(cv, lbl, x1 + 4, y1 + 3, x2 - 4, y1 + 24, Theme.PrimaryInk, (Width / 580f) * 8.5f, true);
                        string statesRaw = P("States", "");
                        if (!string.IsNullOrWhiteSpace(statesRaw))
                        {
                            var stArr = statesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                            EnsureBaseSprites40();
                            int sw = Math.Max(24, x2 - x1 - 12), sh = Math.Max(20, y2 - y1 - 28);
                            ushort stStart = (ushort)_sprites40.Count;
                            foreach (var stText in stArr)
                            {
                                using var sbmp = new SkiaSharp.SKBitmap(sw, sh);
                                using var scv = new SkiaSharp.SKCanvas(sbmp);
                                scv.Clear(SkiaSharp.SKColor.Parse(Theme.CardBg));
                                DrawWrappedText(scv, stText, 2, 0, sw - 2, sh, "#F8FAFC", (Width / 580f) * 9.5f, true);
                                _sprites40.Add((SpriteLib40.Jpeg(sbmp), sw, sh));
                            }
                            if (stArr.Length > 0)
                            {
                                // sprite drawn by Show00VariableIcon
                                show.Add(new Show00VariableIcon { Vp = vp, X = x1 + 6, Y = y1 + 25, VMin = 0, VMax = (short)(stArr.Length - 1), IconMin = stStart, IconMax = (ushort)(stStart + stArr.Length - 1), Lib = 40 });
                            }
                        }
                        else
                        {
                            string fmtStr = P("Format", ""); byte nDot = fmtStr.StartsWith("F", StringComparison.OrdinalIgnoreCase) && byte.TryParse(fmtStr[1..], out var fd) ? (byte)Math.Clamp((int)fd, 0, 5) : frac; byte nInt = byte.TryParse(P("IntDigits", "3"), out var idig) ? (byte)Math.Clamp((int)idig, 1, 8) : (byte)3; show.Add(new Show10DataVar { Vp = vp, X = Math.Max(x1 + 8, (x1 + x2) / 2 - 34), Y = (y1 + y2) / 2 - 4, Color565 = Theme.PrimaryInk565, FontIdx = 14, NInt = nInt, NDot = nDot });
                            if (!string.IsNullOrEmpty(unit)) DrawText(cv, unit, x2 - 34, y1 + 24, x2 - 4, y2 - 4, "#F8FAFC", (Width / 580f) * 9f, true);
                        }
                    }
                    break;
            }
        }
    }
}
