using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Duit;
using SkiaSharp;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

public static class DwinExporter
{
    private record RectI(int X1, int Y1, int X2, int Y2)
    {
        public int W => X2 - X1;
        public int H => Y2 - Y1;
    }

    public static int Export(string menuPath, string? regsPath, string outDir, int width = 480, int height = 480)
    {
        AppUiConfiguration cfg;
        if (menuPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            var jsonOpts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
            cfg = System.Text.Json.JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(menuPath), jsonOpts)!;
        }
        else
        {
            var yDes = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            cfg = MenuCompiler.ToAppConfig(yDes.Deserialize<YamlMenuDoc>(File.ReadAllText(menuPath)));
        }

        // Автоматическая декомпозиция сложных приборных виджетов в базовые DWIN-примитивы
        cfg = DwinWidgetDecomposer.ConvertToBasicWidgets(cfg);

        var regs = !string.IsNullOrEmpty(regsPath) && File.Exists(regsPath)
            ? ModbusRegisterLoader.Load(regsPath)
            : ModbusRegisterLoader.Load("registers.yaml");
        var regByTag = new Dictionary<string, ModbusTagEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in regs) regByTag[r.Tag] = r;
        var scratchVp = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();
        (ushort Vp, int Scale, ModbusTagEntry? Reg) Tag(string tag, string where)
        {
            if (regByTag.TryGetValue(tag, out var reg)) return (DwinVpMap.ToVp(reg.Addr), DwinVpMap.Scale(reg), reg);
            if (!scratchVp.TryGetValue(tag, out var vp))
            {
                vp = (ushort)(DwinVpMap.ScratchVpBase + scratchVp.Count * 2);
                scratchVp[tag] = vp;
                warnings.Add($"[WARN] {where}: тег '{tag}' отсутствует в registers.yaml — VP 0x{vp:X4} только локальный, по RS-485 не обновляется");
            }
            return (vp, 1, null);
        }

        var nodes = cfg.Nodes.ToList();
        int initIdx = nodes.FindIndex(n => n.Id == cfg.InitialNodeId);
        if (initIdx > 0)
        {
            var first = nodes[initIdx];
            nodes.RemoveAt(initIdx);
            nodes.Insert(0, first);
        }
        var pageIndexMap = nodes.Select((n, idx) => (n.Id, idx)).ToDictionary(x => x.Id, x => (ushort)x.idx);

        Directory.CreateDirectory(outDir);

        var jpgPages = new List<byte[]>();
        int curvePages = 0;
        var allPagesTouch = new List<List<byte[]>>();
        var allPagesShow = new List<List<byte[]>>();

        int pad = 10;
        bool small = width <= 500;
        int sideW = small ? 84 : 130;
        int topH = small ? 28 : 50;
        int botH = small ? 34 : 48;
        int bodyY1 = pad + topH + 3;
        int bodyY2 = height - pad - botH - 3;
        int bodyX1 = pad + sideW + 3;
        int bodyX2 = width - pad - sideW - 3;

        var rootNodes = nodes.Where(n => string.IsNullOrEmpty(n.ParentNodeId)).Take(5).ToList();

        for (int pIdx = 0; pIdx < nodes.Count; pIdx++)
        {
            var node = nodes[pIdx];
            ushort pageId = (ushort)pIdx;
            var pageShow = new List<byte[]>();
            var pageTouch = new List<byte[]>();

            using var bmp = new SKBitmap(width, height);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(SKColor.Parse("#D8E0E8"));

            DrawBox(canvas, new RectI(pad, pad, width - pad, pad + topH), "#FFFFFF", "#94A3B8");
            string cleanTitle = node.Title.Replace("\\n", " ").Replace("\n", " ");
            DrawText(canvas, cleanTitle, new RectI(pad + 6, pad + 1, width - pad - 6, pad + topH - 1), "#0F172A", small ? 10.5f : 15f, true, SKTextAlign.Left);

            var keyRects = BuildKeyRects(width, height, sideW, topH, botH, pad);
            var tabKeys = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };

            foreach (var kv in keyRects)
            {
                var keyId = kv.Key;
                var r = kv.Value;

                int tabIdx = Array.IndexOf(tabKeys, keyId);
                if (tabIdx >= 0 && !node.SoftKeys.ContainsKey(keyId) && tabIdx < rootNodes.Count)
                {
                    var targetRoot = rootNodes[tabIdx];
                    bool isCurrent = targetRoot.Id == node.Id || targetRoot.Id == node.ParentNodeId;
                    DrawBox(canvas, r, isCurrent ? "#D946EF" : "#FFFFFF", "#94A3B8");
                    string shortName = targetRoot.Title.Length > 10 ? targetRoot.Title.Substring(0, 9) + "." : targetRoot.Title;
                    DrawText(canvas, shortName, new RectI(r.X1 + 2, r.Y1 + 2, r.X2 - 2, r.Y2 - 2), isCurrent ? "#FFFFFF" : "#1E293B", small ? 7.2f : 10f, true, SKTextAlign.Center);
                    pageTouch.Add(BuildPageSwitchTouch(pageId, r, pageIndexMap[targetRoot.Id]));
                    continue;
                }

                if (!node.SoftKeys.TryGetValue(keyId, out var sk) || string.IsNullOrWhiteSpace(sk.Label))
                {
                    DrawBox(canvas, r, "#CBD5E1", "#94A3B8");
                    continue;
                }

                bool isAccent = sk.Style?.Equals("Accent", StringComparison.OrdinalIgnoreCase) == true;
                bool isActive = sk.Style?.Equals("Active", StringComparison.OrdinalIgnoreCase) == true;
                string bg = isAccent ? "#22C55E" : (isActive ? "#D946EF" : "#FFFFFF");
                string fg = (isAccent || isActive) ? "#FFFFFF" : "#0F172A";

                DrawBox(canvas, r, bg, "#64748B");
                float kFont = tabIdx >= 0 ? (small ? 7.2f : 10f) : (small ? 8.2f : 11f);
                string cleanLabel = CleanSoftKeyLabel(sk.Label);
                DrawText(canvas, cleanLabel, new RectI(r.X1 + 2, r.Y1 + 2, r.X2 - 2, r.Y2 - 2), fg, kFont, true, SKTextAlign.Center);

                if (!string.IsNullOrWhiteSpace(sk.NavigateTo))
                {
                    ushort targetPage = ResolveTargetPage(node, sk.NavigateTo, nodes, pageIndexMap);
                    pageTouch.Add(BuildPageSwitchTouch(pageId, r, targetPage));
                }
                else if ((sk.Action?.Equals("StepI", StringComparison.OrdinalIgnoreCase) == true || sk.Action?.Equals("StepU", StringComparison.OrdinalIgnoreCase) == true) && double.TryParse(sk.Param, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double stepVal))
                {
                    bool isI = sk.Action.Equals("StepI", StringComparison.OrdinalIgnoreCase);
                    var st = Tag(isI ? "PsuCurrentLimit" : "PsuVoltageSet", node.Id);
                    pageTouch.Add(BuildIncrementalTouch(pageId, r, st.Vp, stepVal >= 0, RawU(Math.Abs(stepVal), st.Scale), 0, RawU(isI ? 50 : 250, st.Scale), false));
                }
                else if (sk.Action?.Equals("TogglePsu", StringComparison.OrdinalIgnoreCase) == true)
                {
                    pageTouch.Add(BuildIncrementalTouch(pageId, r, Tag("PsuEnabled", node.Id).Vp, true, 1, 0, 1, true));
                }
                else if (sk.Action?.Equals("CycleAcDc", StringComparison.OrdinalIgnoreCase) == true)
                {
                    pageTouch.Add(BuildIncrementalTouch(pageId, r, Tag("IsDc", node.Id).Vp, true, 1, 0, 1, true));
                }
                else if (sk.Action?.Equals("SetTag", StringComparison.OrdinalIgnoreCase) == true && !string.IsNullOrWhiteSpace(sk.Param))
                {
                    var parts = sk.Param.Split('=', 2);
                    if (parts.Length == 2 && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                    {
                        var st = Tag(parts[0].Trim(), node.Id);
                        if (st.Reg != null && !st.Reg.Access.Contains('W', StringComparison.OrdinalIgnoreCase))
                            warnings.Add($"[WARN] {node.Id}/{keyId}: SetTag на тег только для чтения '{st.Reg.Tag}' — транспорт вернёт фактическое значение");
                        pageTouch.Add(BuildReturnKeyCodeTouch(pageId, r, st.Vp, (ushort)DwinVpMap.ToRaw(val, st.Scale)));
                    }
                }
            }

            int rows = Math.Max(1, node.Layout.Rows);
            int cols = Math.Max(1, node.Layout.Columns);
            int cellW = (bodyX2 - bodyX1) / cols;
            int cellH = (bodyY2 - bodyY1) / rows;

            foreach (var w in node.Layout.Widgets)
            {
                int wx1 = bodyX1 + w.Col * cellW + 2;
                int wy1 = bodyY1 + w.Row * cellH + 2;
                int wx2 = wx1 + w.ColSpan * cellW - 4;
                int wy2 = wy1 + w.RowSpan * cellH - 4;
                var wRect = new RectI(wx1, wy1, wx2, wy2);

                DrawBox(canvas, wRect, "#F8FAFC", "#94A3B8");

                if (w.WidgetType == "Basic.Image")
                {
                    w.Parameters.TryGetValue("Path", out var imgRel);
                    string? imgPath = ResolveAssetPath(menuPath, imgRel?.Trim());
                    if (!string.IsNullOrEmpty(imgPath))
                    {
                        using var imgBmp = SKBitmap.Decode(imgPath);
                        if (imgBmp != null)
                        {
                            float scale = Math.Min((float)(wRect.W - 10) / imgBmp.Width, (float)(wRect.H - 10) / imgBmp.Height);
                            float dw = imgBmp.Width * scale, dh = imgBmp.Height * scale;
                            canvas.DrawBitmap(imgBmp, new SKRect(wx1 + (wRect.W - dw) / 2f, wy1 + (wRect.H - dh) / 2f, wx1 + (wRect.W + dw) / 2f, wy1 + (wRect.H + dh) / 2f));
                        }
                    }
                    else
                    {
                        DrawText(canvas, $"Нет файла:\n{imgRel}", wRect, "#64748B", 9f, false, SKTextAlign.Center);
                    }
                }
                else if (w.WidgetType == "Basic.IconVar")
                {
                    w.Parameters.TryGetValue("Var", out var varName);
                    w.Parameters.TryGetValue("States", out var statesStr);
                    string tag = string.IsNullOrWhiteSpace(varName) ? "PsuEnabled" : varName;
                    ushort vp = Tag(tag, node.Id).Vp;
                    var labels = (string.IsNullOrWhiteSpace(statesStr) ? "ОТКЛЮЧЕНО,ВКЛЮЧЕНО,АВАРИЯ" : statesStr).Split(',');

                    string niceIconLbl = tag == "RelayContactState" ? "Состояние контакта" : tag == "PsuEnabled" ? "Состояние выхода" : tag; DrawText(canvas, niceIconLbl, new RectI(wx1 + 4, wy1 + 3, wx2 - 4, wy1 + 20), "#475569", 9f, true, SKTextAlign.Center);
                    int halfW = Math.Min(62, (wRect.W - 12) / 2); int ix = (wx1 + wx2) / 2 - halfW;
                    int iy = (wy1 + wy2) / 2 - 14;
                    DrawBox(canvas, new RectI(ix - 2, iy - 2, ix + halfW * 2 + 2, iy + 38), "#1E293B", "#38BDF8"); DrawText(canvas, "0:ОТКЛ  1:ВКЛ", new RectI(ix, iy + 18, ix + halfW * 2, iy + 36), "#94A3B8", 8f, false, SKTextAlign.Center); pageShow.Add(BuildFittedDataVar(vp, ix, iy, ix + halfW * 2, iy + 20, "#00E676", 12, 1, 0)); pageShow.Add(BuildVarIconShow(vp, (wx1 + wx2) / 2 - 70, iy + 1, 0, 2, 12, 14, 40));
                    
                    
                }
                else if (w.WidgetType == "Basic.Progress")
                {
                    w.Parameters.TryGetValue("Label", out var lbl);
                    w.Parameters.TryGetValue("Var", out var varName);
                    w.Parameters.TryGetValue("Max", out var maxStr);
                    string tag = string.IsNullOrWhiteSpace(varName) ? "TestProgress" : varName;
                    var st = Tag(tag, node.Id);
short maxV = short.TryParse(maxStr, out var mv) ? mv : (short)100;
int midY = (wy1 + wy2) / 2;
DrawText(canvas, $"{(string.IsNullOrWhiteSpace(lbl) ? "Прогресс" : lbl)} (0..{maxV})", new RectI(wx1 + 6, midY - 30, wx2 - 6, midY - 8), "#0F172A", small ? 9.5f : 11.5f, true, SKTextAlign.Center);
int sx1 = wx1 + 14, sx2 = wx2 - 14;
DrawBox(canvas, new RectI(sx1, midY - 4, sx2, midY + 20), "#CBD5E1", "#475569");
pageShow.Add(BuildFittedDataVar(st.Vp, sx1 + 2, midY - 4, sx2 - 2, midY + 20, "#0284C7", 12, 3, DwinVpMap.FracDigits(st.Scale)));
}
else if (w.WidgetType == "Basic.Svg") { string pd = w.Parameters.GetValueOrDefault("PathData", ""); string stroke = w.Parameters.GetValueOrDefault("Stroke", "#38BDF8"); using var skp = SKPath.ParseSvgPathData(pd); if (skp != null && !skp.Bounds.IsEmpty) { var bnd = skp.Bounds; float svgPad = 6f; float sc = Math.Min((wx2 - wx1 - svgPad * 2) / Math.Max(1f, bnd.Width), (wy2 - wy1 - svgPad * 2) / Math.Max(1f, bnd.Height)); var m = SKMatrix.CreateTranslation(-bnd.MidX, -bnd.MidY); m = SKMatrix.Concat(SKMatrix.CreateScale(sc, sc), m); m = SKMatrix.Concat(SKMatrix.CreateTranslation((wx1 + wx2) / 2f, (wy1 + wy2) / 2f), m); skp.Transform(m); using var paint = new SKPaint { Color = SKColor.Parse(stroke), Style = SKPaintStyle.Stroke, StrokeWidth = 2.2f, IsAntialias = true }; canvas.DrawPath(skp, paint); } continue; } else if (w.WidgetType == "Basic.Gauge")
                {
                    w.Parameters.TryGetValue("Var", out var varName);
                    w.Parameters.TryGetValue("Unit", out var unit);
                    string tag = string.IsNullOrWhiteSpace(varName) ? "Voltage" : varName;
                    var st = Tag(tag, node.Id);

                    DrawText(canvas, $"{tag} ({(string.IsNullOrEmpty(unit) ? "В" : unit)})", new RectI(wx1 + 4, wy1 + 2, wx2 - 4, wy1 + 18), "#0F172A", small ? 8.5f : 10.5f, true, SKTextAlign.Center);
                    float cx = (wx1 + wx2) / 2f;
                    float cy = wy1 + wRect.H * 0.56f;
                    float rad = Math.Max(26f, Math.Min(wRect.W, wRect.H) * 0.36f);
                    var arcRect = new SKRect(cx - rad, cy - rad, cx + rad, cy + rad);
                    using (var pTrack = new SKPaint { Color = SKColor.Parse("#CBD5E1"), Style = SKPaintStyle.Stroke, StrokeWidth = 8f, StrokeCap = SKStrokeCap.Round, IsAntialias = true })
                        canvas.DrawArc(arcRect, 135f, 270f, false, pTrack);
                    using (var pVal = new SKPaint { Color = SKColor.Parse("#0284C7"), Style = SKPaintStyle.Stroke, StrokeWidth = 8f, StrokeCap = SKStrokeCap.Round, IsAntialias = true })
                        canvas.DrawArc(arcRect, 135f, 180f, false, pVal);
                    using (var pTick = new SKPaint { Color = SKColor.Parse("#475569"), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true })
                    {
                        for (int tk = 0; tk <= 10; tk++)
                        {
                            double ang = (135.0 + tk * 27.0) * Math.PI / 180.0;
                            float r1 = rad - 6f, r2 = rad + 6f;
                            canvas.DrawLine(cx + (float)(r1 * Math.Cos(ang)), cy + (float)(r1 * Math.Sin(ang)), cx + (float)(r2 * Math.Cos(ang)), cy + (float)(r2 * Math.Sin(ang)), pTick);
                        }
                    }
                    int boxW = Math.Min(86, wRect.W - 16);
                    int boxY = (int)(cy + rad * 0.22f);
                    DrawBox(canvas, new RectI((int)cx - boxW / 2, boxY, (int)cx + boxW / 2, boxY + 28), "#0F172A", "#38BDF8");
                    pageShow.Add(BuildFittedDataVar(st.Vp, (int)cx - boxW / 2 + 2, boxY + 1, (int)cx + boxW / 2 - 2, boxY + 27, "#00E676", 12, 3, DwinVpMap.FracDigits(st.Scale)));
                }
                else if (w.WidgetType == "Basic.TagText")
{
w.Parameters.TryGetValue("Label", out var lbl);
w.Parameters.TryGetValue("Var", out var varName);
w.Parameters.TryGetValue("Unit", out var unit);
w.Parameters.TryGetValue("States", out var states);
w.Parameters.TryGetValue("Format", out var fmt);
DrawText(canvas, lbl ?? varName ?? "", new RectI(wx1 + 3, wy1 + 3, wx2 - 3, wy1 + 24), "#475569", small ? 8f : 10f, false, SKTextAlign.Center);
if (!string.IsNullOrEmpty(states))
{
DrawText(canvas, states.Split(',').FirstOrDefault()?.Trim() ?? "", new RectI(wx1 + 3, wy1 + 26, wx2 - 3, wy2 - 3), "#0F172A", small ? 9f : 11f, true, SKTextAlign.Center);
}
else if (!string.IsNullOrEmpty(varName))
{
var st = Tag(varName, node.Id);
byte frac = DwinVpMap.FracDigits(st.Scale);
int valRight = string.IsNullOrEmpty(unit) ? wx2 - 3 : wx2 - 24; pageShow.Add(BuildFittedDataVar(st.Vp, wx1 + 3, wy1 + 24, valRight, wy2 - 3, "#0284C7", 16, 3, frac));
if (!string.IsNullOrEmpty(unit))
DrawText(canvas, unit, new RectI(wx2 - 22, wy1 + 24, wx2 - 3, wy2 - 3), "#475569", 8.5f, false, SKTextAlign.Left);
}
}
else if (w.WidgetType == "Basic.ArtisticVar")
{
w.Parameters.TryGetValue("Var", out var varName);
w.Parameters.TryGetValue("IntDigits", out var intStr);
w.Parameters.TryGetValue("FracDigits", out var fracStr);
string tag = !string.IsNullOrEmpty(varName) ? varName : "Voltage";
byte nInt = byte.TryParse(intStr, out var iv) ? iv : (byte)3;
byte nFrac = byte.TryParse(fracStr, out var fv) ? fv : (byte)2;
var st = Tag(tag, node.Id);
nFrac = DwinVpMap.FracDigits(st.Scale);
DrawBox(canvas, new RectI(wx1 + 4, wy1 + 4, wx2 - 4, wy1 + 24), "#E2E8F0", "#94A3B8");
string niceArtLbl = tag == "Voltage" ? "Напряжение U, В" : tag == "Current" ? "Ток I, А" : tag == "Frequency" ? "Частота, Гц" : tag; DrawText(canvas, niceArtLbl, new RectI(wx1 + 6, wy1 + 4, wx2 - 6, wy1 + 24), "#0F172A", small ? 9f : 11f, true, SKTextAlign.Center);
int boxY = (wy1 + wy2) / 2 - 20;
DrawBox(canvas, new RectI(wx1 + 10, boxY, wx2 - 10, boxY + 44), "#000000", "#38BDF8");
int totalChars = nInt + (nFrac > 0 ? nFrac + 1 : 0);
int startX = Math.Max(wx1 + 14, (wx1 + wx2) / 2 - (totalChars * 20) / 2);
pageShow.Add(BuildArtisticVarShow(st.Vp, startX, boxY + 3, 0, 40, nInt, nFrac));
}
else if (w.WidgetType == "Basic.SpinBox")
{
w.Parameters.TryGetValue("Label", out var lbl);
w.Parameters.TryGetValue("Var", out var varName);
w.Parameters.TryGetValue("Unit", out var unit);
var st = Tag(string.IsNullOrEmpty(varName) ? "PsuVoltageSet" : varName, node.Id);
double spStep = ParamD(w, "Step", 1), spMin = ParamD(w, "Min", 0), spMax = ParamD(w, "Max", 1000);
string baseLbl = string.IsNullOrEmpty(lbl) ? "Уставка" : lbl; string fullLbl = baseLbl.Contains("(") ? baseLbl : $"{baseLbl} ({(string.IsNullOrEmpty(unit) ? "В" : unit)})"; DrawText(canvas, fullLbl, new RectI(wx1, wy1 + 6, wx2, wy1 + 26), "#0F172A", small ? 9.5f : 11f, true, SKTextAlign.Center);
int btnW = Math.Min(38, wRect.W / 4);
int midY = (wy1 + wy2) / 2;
var rMinus = new RectI(wx1 + 8, midY - 16, wx1 + 8 + btnW, midY + 20);
var rPlus = new RectI(wx2 - 8 - btnW, midY - 16, wx2 - 8, midY + 20);
DrawBox(canvas, rMinus, "#1E293B", "#475569");
DrawText(canvas, "−", rMinus, "#FFFFFF", 16, true, SKTextAlign.Center);
DrawBox(canvas, rPlus, "#1E293B", "#475569");
DrawText(canvas, "+", rPlus, "#FFFFFF", 16, true, SKTextAlign.Center);
pageTouch.Add(BuildIncrementalTouch(pageId, rMinus, st.Vp, false, RawU(spStep, st.Scale), RawU(spMin, st.Scale), RawU(spMax, st.Scale), false));
pageTouch.Add(BuildIncrementalTouch(pageId, rPlus, st.Vp, true, RawU(spStep, st.Scale), RawU(spMin, st.Scale), RawU(spMax, st.Scale), false));
DrawBox(canvas, new RectI(rMinus.X2 + 6, midY - 16, rPlus.X1 - 6, midY + 20), "#0F172A", "#475569");
byte spFrac = DwinVpMap.FracDigits(st.Scale);
pageShow.Add(BuildFittedDataVar(st.Vp, rMinus.X2 + 8, midY - 15, rPlus.X1 - 8, midY + 19, "#FFD166", 16, (byte)(spFrac > 0 ? 3 : 4), spFrac));
}
else if (w.WidgetType == "Basic.Curve")
                {
                    int gx1 = wx1 + 6, gy1 = wy1 + 20, gx2 = wx2 - 6, gy2 = wy2 - 6;
                    int midY = (gy1 + gy2) / 2;
                    DrawText(canvas, w.Parameters.TryGetValue("Label", out var curveLbl) && !string.IsNullOrWhiteSpace(curveLbl) ? curveLbl : "ОСЦИЛЛОГРАФ U(t) — CH0", new RectI(wx1 + 4, wy1 + 2, wx2 - 4, wy1 + 18), "#0F172A", 9f, true, SKTextAlign.Center);
                    DrawBox(canvas, new RectI(gx1, gy1, gx2, gy2), "#090D16", "#38BDF8");
                    using (var pGrid = new SKPaint { Color = SKColor.Parse("#1E293B"), Style = SKPaintStyle.Stroke, StrokeWidth = 1f })
                    {
                        for (int gx = gx1 + 24; gx < gx2; gx += 24) canvas.DrawLine(gx, gy1 + 2, gx, gy2 - 2, pGrid);
                        for (int gy = gy1 + 20; gy < gy2; gy += 20) canvas.DrawLine(gx1 + 2, gy, gx2 - 2, gy, pGrid);
                    }
                    using (var pAxis = new SKPaint { Color = SKColor.Parse("#475569"), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f })
                        canvas.DrawLine(gx1 + 2, midY, gx2 - 2, midY, pAxis);
                    pageShow.Add(BuildCurveShow(gx1 + 2, gy1 + 2, gx2 - 2, gy2 - 2, midY, 0x07E0, 0));
                    curvePages++;
                }
                else if (w.WidgetType == "Basic.Svg")
{
    string pd = w.Parameters.GetValueOrDefault("PathData", "");
    string stroke = w.Parameters.GetValueOrDefault("Stroke", "#38BDF8"); if (string.IsNullOrEmpty(stroke)) stroke = "#38BDF8";
    using var skp = SKPath.ParseSvgPathData(pd);
    if (skp != null && !skp.Bounds.IsEmpty)
    {
        var bnd = skp.Bounds;
        float svgPad = 6f;
        float sx = (wx2 - wx1 - svgPad * 2) / Math.Max(1f, bnd.Width);
        float sy = (wy2 - wy1 - svgPad * 2) / Math.Max(1f, bnd.Height);
        float sc = Math.Min(sx, sy);
        var m = SKMatrix.CreateTranslation(-bnd.MidX, -bnd.MidY);
        m = SKMatrix.Concat(SKMatrix.CreateScale(sc, sc), m);
        m = SKMatrix.Concat(SKMatrix.CreateTranslation((wx1 + wx2) / 2f, (wy1 + wy2) / 2f), m);
        skp.Transform(m);
        using var paint = new SKPaint { Color = SKColor.Parse(stroke), Style = SKPaintStyle.Stroke, StrokeWidth = 2.2f, IsAntialias = true };
        canvas.DrawPath(skp, paint);
    }
    continue;
}else if (w.WidgetType == "Basic.Text")
{
w.Parameters.TryGetValue("Text", out var txt);
DrawText(canvas, txt ?? "", wRect, "#0F172A", small ? 9.5f : 12f, false, SKTextAlign.Center);
}
else if (w.WidgetType != "Basic.Box")
{
warnings.Add($"[WARN] {node.Id}: виджет '{w.WidgetType}' не имеет DWIN-примитива — нарисована пустая рамка");
}
}
allPagesShow.Add(pageShow);
allPagesTouch.Add(pageTouch);
jpgPages.Add(EncodeGdiJpeg(bmp));
}
WriteIclArchive(Path.Combine(outDir, "32.icl"), jpgPages.Select(j => (j, width, height)).ToList());
string ref40 = Path.Combine("cli", "UISeeker.Cli", "Templates", "40.icl"); if (File.Exists(ref40)) File.Copy(ref40, Path.Combine(outDir, "40.icl"), true); else WriteSpriteIcl34(Path.Combine(outDir, "40.icl"));
WriteTouchFileDgus2(Path.Combine(outDir, "13TouchFile.bin"), allPagesTouch);
WriteShowFileDgus2(Path.Combine(outDir, "14ShowFile.bin"), allPagesShow);
WriteT5LCfg(Path.Combine(outDir, "T5LCFG.CFG"));
DwinFontHzkWriter.Write(Path.Combine(outDir, "0_DWIN_ASC.HZK"));
int totalTouch = allPagesTouch.Sum(x => x.Count);
int totalShow = allPagesShow.Sum(x => x.Count);
warnings.Distinct().ToList().ForEach(Console.WriteLine);
Console.WriteLine($"[OK] Экспорт DWIN DGUS II ({width}x{height}) завершен!");
Console.WriteLine($"     Страниц в 32.icl: {jpgPages.Count} | Тач-зон: {totalTouch} | Виджетов: {totalShow} | Осциллограмм: {curvePages}");
return 0;
}
private static void CopyAscFontIfFound(string outDir)
{
    string[] roots = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
    foreach (var r in roots)
    {
        var dir = new DirectoryInfo(r);
        while (dir != null)
        {
            string f = Path.Combine(dir.FullName, "ReleaseBuild", "DWIN_SET", "0_DWIN_ASC.HZK");
            if (File.Exists(f)) { File.Copy(f, Path.Combine(outDir, "0_DWIN_ASC.HZK"), true); return; }
            dir = dir.Parent;
        }
    }
}
private static byte[] EncodeGdiJpeg(SKBitmap skBmp) => DwinJpegEncoder.Encode(skBmp, 88);
private static void WriteSpriteIcl34(string path)
{
var sprites = new List<(byte[] Jpg, int W, int H)>();
// 0..11: Крупные цифры 0..9, '.', '-' (22x38 px) для Artistic Variable (0x5A03)
string[] chars = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "-" };
foreach (var ch in chars)
{
using var bmp = new SKBitmap(22, 38);
using var c = new SKCanvas(bmp);
c.Clear(SKColors.Black);
using var tf = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold);
using var fnt = new SKFont(tf, 30f);
using var pnt = new SKPaint { Color = SKColor.Parse("#00E676"), IsAntialias = true };
c.DrawText(ch, 11f, 30f, SKTextAlign.Center, fnt, pnt);
sprites.Add((EncodeGdiJpeg(bmp), 22, 38));
}
// 12..14: Плашки состояний (160x36 px) для Variable Icon (0x5A01)
var states = new (string Text, string Bg, string Fg)[]
{
("ОТКЛЮЧЕНО", "#334155", "#E2E8F0"),
("ВКЛЮЧЕНО",  "#15803D", "#FFFFFF"),
("АВАРИЯ!",   "#B91C1C", "#FFFFFF")
};
foreach (var st in states)
{
using var bmp = new SKBitmap(160, 36);
using var c = new SKCanvas(bmp);
c.Clear(SKColor.Parse(st.Bg));
DrawText(c, st.Text, new RectI(0, 0, 160, 36), st.Fg, 13f, true, SKTextAlign.Center);
sprites.Add((EncodeGdiJpeg(bmp), 160, 36));
}
// 15: Каретка/бегунок (14x24 px) для Slider Display (0x5A02)
using (var bmp = new SKBitmap(14, 24))
using (var c = new SKCanvas(bmp))
{
c.Clear(SKColor.Parse("#0284C7"));
using var border = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Stroke, StrokeWidth = 2f };
c.DrawRect(1, 1, 12, 22, border);
sprites.Add((EncodeGdiJpeg(bmp), 14, 24));
}
WriteIclArchive(path, sprites);
}
private static void WriteIclArchive(string path, List<(byte[] Jpg, int W, int H)> items)
{
int headerSize = 16 + items.Count * 4;
int dataLen = items.Sum(it => Align4(10 + it.Jpg.Length));
int totalSize = headerSize + dataLen;
byte[] fileBuf = Alloc(totalSize);
Encoding.ASCII.GetBytes("DGUS_3").CopyTo(fileBuf, 0);
BinaryPrimitives.WriteUInt32BigEndian(fileBuf.AsSpan(8, 4), (uint)(totalSize - 8));
Set(fileBuf, 12, 0x04); Set(fileBuf, 13, 0x00);
Set(fileBuf, 14, (byte)Math.Max(0, items.Count - 1)); Set(fileBuf, 15, 0x00);
int curOffset = headerSize;
for (int i = 0; i < items.Count; i++)
{
BinaryPrimitives.WriteUInt32BigEndian(fileBuf.AsSpan(16 + i * 4, 4), (uint)curOffset);
var (jpg, w, h) = items.Skip(i).First();
BinaryPrimitives.WriteUInt16BigEndian(fileBuf.AsSpan(curOffset, 2), (ushort)w);
BinaryPrimitives.WriteUInt16BigEndian(fileBuf.AsSpan(curOffset + 2, 2), (ushort)h);
Set(fileBuf, curOffset + 4, 0x02); Set(fileBuf, curOffset + 5, 0x72);
BinaryPrimitives.WriteUInt32BigEndian(fileBuf.AsSpan(curOffset + 6, 4), (uint)jpg.Length);
jpg.CopyTo(fileBuf, curOffset + 10);
curOffset += Align4(10 + jpg.Length);
}
ushort crc = 0xFFFF;
for (int i = 8; i < fileBuf.Length; i++)
{
crc ^= fileBuf.Skip(i).First();
for (int b = 0; b < 8; b++)
crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1);
}
BinaryPrimitives.WriteUInt16LittleEndian(fileBuf.AsSpan(6, 2), crc);
File.WriteAllBytes(path, fileBuf);
}
private static string CleanSoftKeyLabel(string raw)
{
string text = raw.Replace("\\n", "\n").Replace("\\N", "\n");
text = Regex.Replace(text, @"{[^:}]+:([^/}]+)[^}]*}", "$1");
text = Regex.Replace(text, @"{[^}]+}", "");
return text.Trim();
}
private static string? ResolveAssetPath(string menuPath, string? relPath)
{
if (string.IsNullOrWhiteSpace(relPath)) return null;
if (File.Exists(relPath)) return relPath;
string? dir = Path.GetDirectoryName(Path.GetFullPath(menuPath));
string[] candidates = {
Path.Combine(dir ?? "", relPath),
Path.Combine("ReleaseBuild", relPath),
Path.Combine("config", relPath),
Path.Combine("assets", relPath)
};
return candidates.FirstOrDefault(File.Exists);
}
private static Dictionary<SoftKeyId, RectI> BuildKeyRects(int w, int h, int sideW, int topH, int botH, int pad = 10)
{
var map = new Dictionary<SoftKeyId, RectI>();
int innerTop = pad + topH;
int innerBot = h - pad - botH;
int midH = (innerBot - innerTop) / 5;
var lKeys = new[] { SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5 };
var rKeys = new[] { SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4, SoftKeyId.R5 };
for (int i = 0; i < 5; i++)
{
int y1 = innerTop + i * midH + 2;
int y2 = y1 + midH - 4;
map[lKeys.Skip(i).First()] = new RectI(pad + 2, y1, pad + sideW - 2, y2);
map[rKeys.Skip(i).First()] = new RectI(w - pad - sideW + 2, y1, w - pad - 2, y2);
}
var tKeys = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };
int tabW = (w - (pad + sideW) * 2) / 5;
for (int i = 0; i < 5; i++)
{
int x1 = pad + sideW + i * tabW + 2;
int x2 = x1 + tabW - 4;
map[tKeys.Skip(i).First()] = new RectI(x1, innerBot + 2, x2, h - pad - 2);
}
return map;
}
private static ushort ResolveTargetPage(MenuNodeConfig cur, string nav, List<MenuNodeConfig> all, Dictionary<string, ushort> map)
{
if (nav == "BACK")
return (!string.IsNullOrEmpty(cur.ParentNodeId) && map.TryGetValue(cur.ParentNodeId, out var p)) ? p : (ushort)0;
if (nav == "NEXT" || nav == "PREV")
{
int idx = all.IndexOf(cur);
int next = nav == "NEXT" ? (idx + 1) % all.Count : (idx - 1 + all.Count) % all.Count;
return (ushort)next;
}
return map.TryGetValue(nav, out var t) ? t : (ushort)0;
}
private static byte[] Alloc(int size) => Enumerable.Repeat((byte)0, size).ToArray();
private static void Set(byte[] buf, int offset, byte val) => buf.SetValue(val, offset);
private static byte[] BuildPageSwitchTouch(ushort pageId, RectI r, ushort targetPage)
{
byte[] b = Alloc(16);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(0, 2), pageId);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(2, 2), (ushort)r.X1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(4, 2), (ushort)r.Y1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), (ushort)r.X2);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)r.Y2);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(10, 2), targetPage);
Set(b, 12, 0xFF); Set(b, 13, 0x00);
Set(b, 14, 0x00); Set(b, 15, 0x00);
return b;
}
/*private static byte[] BuildReturnKeyCodeTouch(ushort pageId, RectI r, ushort vp, ushort keyCode)
{
byte[] b = Alloc(32);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(0, 2), pageId);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(2, 2), (ushort)r.X1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(4, 2), (ushort)r.Y1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), (ushort)r.X2);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)r.Y2);
Set(b, 10, 0xFF); Set(b, 11, 0x00);
Set(b, 12, 0xFF); Set(b, 13, 0x00);
Set(b, 14, 0xFD); Set(b, 15, 0x00);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(16, 2), vp);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(18, 2), keyCode);
Set(b, 20, 0x01);
return b;
}*/
    private static byte[] BuildReturnKeyCodeTouch(ushort pageId, RectI r, ushort vp, ushort keyCode)
    {
        byte[] b = Alloc(32);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(0, 2), pageId);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(2, 2), (ushort)r.X1);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(4, 2), (ushort)r.Y1);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), (ushort)r.X2);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)r.Y2);
        Set(b, 10, 0xFF); Set(b, 11, 0x00);
        Set(b, 12, 0xFF); Set(b, 13, 0x00);
        Set(b, 14, 0xFE); Set(b, 15, 0x05); // Tp_Code = 65029 (0xFE05)
        Set(b, 16, 0xFE);                   // ConstByte = 254 (0xFE)
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(17, 2), vp);
        Set(b, 19, 0x00);                   // VP_Mode = 0
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(20, 2), keyCode);
        return b;
    }

private static ushort RawU(double value, int scale) => (ushort)Math.Clamp(Math.Round(value * scale), 0, short.MaxValue);
private static double ParamD(WidgetPlacementConfig w, string key, double def) =>
    w.Parameters.TryGetValue(key, out var s) && double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : def;
// Incremental Adjustment, DGUS II Guide §6.4.1: 0x14 Adj_Mode, 0x15 Return_Mode, 0x16 Step, 0x18 Min, 0x1A Max (BE), 0x1C Key_Mode
private static byte[] BuildIncrementalTouch(ushort pageId, RectI r, ushort vp, bool up, ushort step, ushort min, ushort max, bool loop)
{
byte[] b = Alloc(32);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(0, 2), pageId);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(2, 2), (ushort)r.X1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(4, 2), (ushort)r.Y1);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), (ushort)r.X2);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)r.Y2);
Set(b, 10, 0xFF); Set(b, 11, 0x00);
Set(b, 12, 0xFF); Set(b, 13, 0x00);
Set(b, 14, 0xFE); Set(b, 15, 0x02);
Set(b, 16, 0xFE);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(17, 2), vp);
Set(b, 19, 0x00);
Set(b, 20, up ? (byte)0x01 : (byte)0x00);
Set(b, 21, loop ? (byte)0x01 : (byte)0x00);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(22, 2), step);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(24, 2), min);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(26, 2), max);
Set(b, 28, 0x01);
return b;
}
// 0x5A10: Data Variable Display (0_DWIN_ASC.HZK)
    // Real-Time Curve, DGUS II Guide §7.21.1; данные приходят в канал через VP 0x0310 (DwinVpMap.CurveFrame)
    private static byte[] BuildCurveShow(int x1, int y1, int x2, int y2, int yCentral, ushort color565, byte channel)
    {
        byte[] b = Alloc(32);
        Set(b, 0, 0x5A); Set(b, 1, 0x20);
        Set(b, 2, 0xFF); Set(b, 3, 0xFF);
        Set(b, 4, 0x00); Set(b, 5, 0x0B);
        Set(b, 6, 0x00);
        Set(b, 7, 0x00);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)Math.Max(0, x1));
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(10, 2), (ushort)Math.Max(0, y1));
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(12, 2), (ushort)Math.Max(0, x2));
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(14, 2), (ushort)Math.Max(0, y2));
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(16, 2), (ushort)Math.Max(0, yCentral));
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(18, 2), DwinVpMap.CurveCenter);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(20, 2), color565);
        int halfH = Math.Max(4, (y2 - y1) / 2 - 2);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(22, 2), (ushort)Math.Clamp(halfH * 256 / DwinVpMap.CurveHalfSpan, 1, 0x7FFF));
        Set(b, 24, channel);
        Set(b, 25, (byte)Math.Clamp((x2 - x1) / 128, 1, 255));
        Set(b, 26, 0x01);
        return b;
    }

    private static byte[] BuildFittedDataVar(ushort vp, int x1, int y1, int x2, int y2, string hexColor, byte maxFont, byte intDigits, byte fracDigits)
{
    int availW = Math.Max(16, x2 - x1);
    int availH = Math.Max(16, y2 - y1);
    int chars = intDigits + (fracDigits > 0 ? fracDigits + 1 : 0) + 1;
    byte[] sizes = { 24, 20, 16, 14, 12, 10, 8 };
    byte chosen = 8;
    foreach (byte s in sizes)
    {
        if (s <= maxFont && chars * s <= availW && s * 2 <= availH) { chosen = s; break; }
    }
    int px = x1 + Math.Max(0, (availW - chars * chosen) / 2);
    int py = y1 + Math.Max(0, (availH - chosen * 2) / 2);
    return BuildDataVarShow(vp, px, py, hexColor, chosen, intDigits, fracDigits);
}
private static byte[] BuildDataVarShow(ushort vp, int x, int y, string hexColor, byte fontSize, byte intDigits, byte fracDigits)
{
byte[] b = Alloc(32);
Set(b, 0, 0x5A); Set(b, 1, 0x10);
Set(b, 2, 0xFF); Set(b, 3, 0xFF);
Set(b, 4, 0x00); Set(b, 5, 0x0D);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), vp);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)Math.Max(0, x));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(10, 2), (ushort)Math.Max(0, y));
var c = SKColor.Parse(hexColor);
ushort rgb565 = (ushort)(((c.Red >> 3) << 11) | ((c.Green >> 2) << 5) | (c.Blue >> 3));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(12, 2), rgb565);
Set(b, 14, 0x00);
Set(b, 15, fontSize);
Set(b, 16, 0x00);
Set(b, 17, intDigits);
Set(b, 18, fracDigits);
Set(b, 19, 0x00);
return b;
}
// 0x5A03: Artistic Variables (спрайты цифр из 34.icl)
private static byte[] BuildArtisticVarShow(ushort vp, int x, int y, ushort icon0, byte iconLib, byte nInt, byte nDot)
{
byte[] b = Alloc(32);
Set(b, 0, 0x5A); Set(b, 1, 0x03);
Set(b, 2, 0xFF); Set(b, 3, 0xFF);
Set(b, 4, 0x00); Set(b, 5, 0x09);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), vp);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)Math.Max(0, x));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(10, 2), (ushort)Math.Max(0, y));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(12, 2), icon0);
Set(b, 14, iconLib);
Set(b, 15, 0x00);
Set(b, 16, nInt);
Set(b, 17, nDot);
Set(b, 18, 0x00);
Set(b, 19, 0x00);
return b;
}
// 0x5A01: Variable Icon (спрайты состояний из 34.icl)
private static byte[] BuildVarIconShow(ushort vp, int x, int y, short vMin, short vMax, ushort iconStart, ushort iconEnd, byte iconLib)
{
byte[] b = Alloc(32);
Set(b, 0, 0x5A); Set(b, 1, 0x06);
Set(b, 2, 0xFF); Set(b, 3, 0xFF);
Set(b, 4, 0x00); Set(b, 5, 0x0D);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), vp);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(8, 2), (ushort)Math.Max(0, x));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(10, 2), (ushort)Math.Max(0, y));
BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(14, 2), vMax);
BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(16, 2), vMin);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(18, 2), iconEnd);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(20, 2), iconStart);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(22, 2), iconEnd);
Set(b, 24, iconLib);
Set(b, 25, 0x00);
Set(b, 26, 0x01);
return b;
}
// 0x5A02: Slider Display (ползунок шкалы из 34.icl)
private static byte[] BuildSliderShow(ushort vp, short vBegin, short vEnd, int xBegin, int xEnd, int y, ushort iconId, byte iconLib)
{
byte[] b = Alloc(32);
Set(b, 0, 0x5A); Set(b, 1, 0x02);
Set(b, 2, 0xFF); Set(b, 3, 0xFF);
Set(b, 4, 0x00); Set(b, 5, 0x0C);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(6, 2), vp);
BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(8, 2), vBegin);
BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(10, 2), vEnd);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(12, 2), (ushort)Math.Max(0, xBegin));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(14, 2), (ushort)Math.Max(0, xEnd));
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(16, 2), iconId);
BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(18, 2), (ushort)Math.Max(0, y));
Set(b, 20, 0x00);
Set(b, 21, 0x00);
Set(b, 22, iconLib);
Set(b, 23, 0x00);
Set(b, 24, 0x00);
Set(b, 25, 0x01);
return b;
}
private static void WriteTouchFileDgus2(string path, List<List<byte[]>> pagesTouch)
{
using var fs = File.Create(path);
for (int p = 0; p < pagesTouch.Count; p++)
{
foreach (var rec in pagesTouch.Skip(p).First()) fs.Write(rec, 0, rec.Length);
}
fs.Write(new byte[] { 0xFF, 0xFF }, 0, 2);
}
private static void WriteShowFileDgus2(string path, List<List<byte[]>> pagesWidgets)
{
const int tableStart = 0x0010;
const int dataStart = 0x4000;
const int maxTableEntries = (dataStart - tableStart) / 4;
byte[] header = Alloc(dataStart);
Set(header, 0, 0x14);
Encoding.ASCII.GetBytes("DGUS_2").CopyTo(header, 1);
Set(header, 7, 0x10);
BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(8, 2), (ushort)pagesWidgets.Count);
var bodyBytes = new List<byte>();
var pageOffsets = new List<int>();
for (int p = 0; p < pagesWidgets.Count; p++)
{
var list = pagesWidgets.Skip(p).First();
pageOffsets.Add(dataStart + bodyBytes.Count);
foreach (var w in list) bodyBytes.AddRange(w);
if (list.Count > 0)
{
for (int i = 0; i < 32; i++) bodyBytes.Add(0xFF);
}
}
int endOffset = dataStart + bodyBytes.Count;
for (int i = 0; i < 32; i++) bodyBytes.Add(0xFF);
for (int i = 0; i < maxTableEntries; i++)
{
int count = i < pagesWidgets.Count ? pagesWidgets.Skip(i).First().Count : 0;
int addr = count > 0 ? pageOffsets.Skip(i).First() : endOffset;
uint entry = ((uint)count << 24) | ((uint)addr & 0x00FFFFFF);
BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(tableStart + i * 4, 4), entry);
}
using var fs = File.Create(path);
fs.Write(header, 0, header.Length);
fs.Write(bodyBytes.ToArray(), 0, bodyBytes.Count);
}
private static int Align4(int value) => (value + 3) & ~3;
private static void WriteT5LCfg(string path)
{
byte[] cfg = new byte[]
{
0x54, 0x35, 0x4C, 0x43, 0x31, 0x34, 0x00, 0x10,
0x20, 0x28, 0x00, 0x1C, 0x64, 0x32, 0x01, 0xF4,
0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
0x00, 0x00, 0x14, 0x00, 0x00, 0x00, 0xFE, 0x00,
0x6E, 0x0B, 0xB8, 0x00, 0xF0, 0x0A
};
File.WriteAllBytes(path, cfg);
}
private static void DrawBox(SKCanvas c, RectI r, string fillHex, string borderHex)
{
using var fill = new SKPaint { Color = SKColor.Parse(fillHex), Style = SKPaintStyle.Fill };
using var stroke = new SKPaint { Color = SKColor.Parse(borderHex), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
var rect = new SKRect(r.X1, r.Y1, r.X2, r.Y2);
c.DrawRoundRect(rect, 4, 4, fill);
c.DrawRoundRect(rect, 4, 4, stroke);
}
private static void DrawText(SKCanvas c, string text, RectI r, string hex, float size, bool bold, SKTextAlign align)
{
using var typeface = SKTypeface.FromFamilyName("Arial", bold ? SKFontStyle.Bold : SKFontStyle.Normal);
using var font = new SKFont(typeface, size);
using var paint = new SKPaint { Color = SKColor.Parse(hex), IsAntialias = true };
float maxW = Math.Max(10f, r.W - 4f);
var wrapped = new List<string>();
foreach (var rawLine in text.Split('\n'))
{
var words = rawLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
if (words.Length == 0) { wrapped.Add(""); continue; }
string cur = words.First();
for (int i = 1; i < words.Length; i++)
{
string test = cur + " " + words.Skip(i).First();
if (font.MeasureText(test) <= maxW) cur = test;
else { wrapped.Add(cur); cur = words.Skip(i).First(); }
}
wrapped.Add(cur);
}
float lineH = size + 2.2f;
float startY = r.Y1 + (r.H - wrapped.Count * lineH) / 2f + size * 0.85f;
float x = align == SKTextAlign.Center ? (r.X1 + r.X2) / 2f : (r.X1 + 5);
foreach (var line in wrapped)
{
c.DrawText(line, x, startY, align, font, paint);
startY += lineH;
}
}
}




















