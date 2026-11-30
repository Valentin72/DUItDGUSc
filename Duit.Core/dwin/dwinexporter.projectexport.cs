using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Duit;

/// <summary>
/// РњРѕСЃС‚-СЂР°СЃС€РёСЂРµРЅРёРµ: РІРѕСЃСЃС‚Р°РЅР°РІР»РёРІР°РµС‚ РЅР°С‚РёРІРЅС‹Р№ РїСЂРѕРµРєС‚ DWIN DGUS II (DWprj.hmi, XML СЃС‚СЂР°РЅРёС†,
/// С„РѕРЅРѕРІС‹Рµ JPEG РёР· 32.icl Рё РєР°СЂС‚Сѓ VP) РЅР°РїСЂСЏРјСѓСЋ РёР· РіРѕС‚РѕРІРѕР№ РїР°РїРєРё DWIN_SET Р±РµР· РїСЂР°РІРєРё DwinExporter.cs.
/// </summary>
public static class DwinProjectExportBridge
{
    public static void BuildFromDwinSet(
        string dwinSetDir,
        string? regsPath = null,
        AppUiConfiguration? uiConfig = null,
        string? outputProjectDir = null)
    {
        if (!Directory.Exists(dwinSetDir))
            throw new DirectoryNotFoundException($"Папка DWIN_SET не найдена: {dwinSetDir}");

        string projectDir = outputProjectDir
            ?? Path.Combine(Directory.GetParent(Path.GetFullPath(dwinSetDir))!.FullName, "DGUS_Project");
        Directory.CreateDirectory(projectDir);

        // 1. Р—Р°РіСЂСѓР¶Р°РµРј РєР°СЂС‚Сѓ СЂРµРіРёСЃС‚СЂРѕРІ РґР»СЏ РѕР±СЂР°С‚РЅРѕРіРѕ РјР°РїРїРёРЅРіР° VP -> Tag
        var regs = !string.IsNullOrEmpty(regsPath) && File.Exists(regsPath)
            ? ModbusRegisterLoader.Load(regsPath)
            : (File.Exists("registers.yaml") ? ModbusRegisterLoader.Load("registers.yaml") : new List<ModbusTagEntry>());

        var vpToTag = new Dictionary<ushort, string>();
        foreach (var r in regs)
        {
            ushort vp = DwinVpMap.ToVp(r.Addr);
            vpToTag[vp] = r.Tag;
        }

        string ResolveTag(ushort vp) =>
            vpToTag.TryGetValue(vp, out var tag)
                ? tag
                : (vp >= DwinVpMap.ScratchVpBase ? $"LocalScratch_0x{vp:X4}" : $"VP_0x{vp:X4}");

        // 2. РР·РІР»РµРєР°РµРј JPEG-СЃР»Р°Р№РґС‹ РёР· 32.icl (T5L1) Рё РѕРїСЂРµРґРµР»СЏРµРј СЂР°Р·СЂРµС€РµРЅРёРµ СЌРєСЂР°РЅР°
        string iclPath = Path.Combine(dwinSetDir, "32.icl");
        var slides = File.Exists(iclPath) ? ExtractSlidesFromIcl(iclPath) : new List<(int W, int H, byte[] Jpeg)>();

        int width = slides.Count > 0 ? slides[0].W : (uiConfig?.ScreenWidth ?? 480);
        int height = slides.Count > 0 ? slides[0].H : (uiConfig?.ScreenHeight ?? 480);

        for (int i = 0; i < slides.Count; i++)
        {
            File.WriteAllBytes(Path.Combine(projectDir, $"{i:D2}_page.jpg"), slides[i].Jpeg);
        }

        // 3. Р Р°Р·Р±РёСЂР°РµРј 14ShowFile.bin (РІРёРґР¶РµС‚С‹ РѕС‚РѕР±СЂР°Р¶РµРЅРёСЏ 0x5A10, 0x5A20)
        var widgets = new List<DwinDgusProjectWriter.DgusWidgetInfo>();
        string showPath = Path.Combine(dwinSetDir, "14ShowFile.bin");
        int pageCountFromShow = 0;

        if (File.Exists(showPath))
        {
            pageCountFromShow = ParseShowFile(showPath, ResolveTag, widgets);
        }

        // 4. Р Р°Р·Р±РёСЂР°РµРј 13TouchFile.bin (С‚Р°С‡-Р·РѕРЅС‹: РїРµСЂРµС…РѕРґ СЃС‚СЂР°РЅРёС†, FE02, FE05)
        string touchPath = Path.Combine(dwinSetDir, "13TouchFile.bin");
        if (File.Exists(touchPath))
        {
            ParseTouchFile(touchPath, ResolveTag, widgets);
        }

        // 5. Р¤РѕСЂРјРёСЂСѓРµРј Р·Р°РіРѕР»РѕРІРєРё СЃС‚СЂР°РЅРёС†
        int totalPages = Math.Max(slides.Count, pageCountFromShow);
        if (totalPages == 0 && widgets.Count > 0)
            totalPages = widgets.Max(w => w.PageId) + 1;
        if (totalPages == 0)
            totalPages = 1;

        var pageTitles = new List<string>(totalPages);
        var orderedNodes = BuildOrderedNodes(uiConfig);

        for (int p = 0; p < totalPages; p++)
        {
            if (p < orderedNodes.Count)
                pageTitles.Add($"{orderedNodes[p].Id} ({orderedNodes[p].Title.Replace("\n", " ")})");
            else
                pageTitles.Add($"Page_{p:D2}");
        }

        string projectName = string.IsNullOrWhiteSpace(uiConfig?.DeviceName) ? "UISeeker_DWIN" : uiConfig.DeviceName;

        // 6. Р“РµРЅРµСЂРёСЂСѓРµРј DWprj.hmi, pages/page_XXX.xml Рё vp_binding_map.csv
        DwinDgusProjectWriter.WriteNativeProject(
            projectRootDir: projectDir,
            projectName: projectName,
            width: width,
            height: height,
            pageTitles: pageTitles,
            widgets: widgets);

        // 7. РљРѕРїРёСЂСѓРµРј DWIN_SET РІРЅСѓС‚СЂСЊ РїСЂРѕРµРєС‚Р° РґР»СЏ РјРіРЅРѕРІРµРЅРЅРѕРіРѕ РѕС‚РєСЂС‹С‚РёСЏ РІ DGUS Tool
        string nestedDwinSet = Path.Combine(projectDir, "DWIN_SET");
        Directory.CreateDirectory(nestedDwinSet);
        foreach (var file in Directory.GetFiles(dwinSetDir))
        {
            File.Copy(file, Path.Combine(nestedDwinSet, Path.GetFileName(file)), overwrite: true);
        }

        Console.WriteLine($"[OK] Нативный проект DGUS II (DWprj.hmi) собран: {projectDir}");
        Console.WriteLine($"     Страниц: {totalPages} | Виджетов: {widgets.Count} | Разрешение: {width}x{height}");
    }

    private static List<(int W, int H, byte[] Jpeg)> ExtractSlidesFromIcl(string iclPath)
    {
        var result = new List<(int W, int H, byte[] Jpeg)>();
        byte[] data = File.ReadAllBytes(iclPath);
        if (data.Length < 20 || Encoding.ASCII.GetString(data, 0, 6) != "DGUS_3")
            return result;

        int pageCount = data[0x0E] + 1;
        for (int p = 0; p < pageCount; p++)
        {
            int offPos = 0x10 + p * 4;
            if (offPos + 4 > data.Length) break;

            int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offPos, 4));
            if (offset <= 0 || offset + 10 > data.Length) continue;

            int w = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
            int h = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset + 2, 2));
            int jpegLen = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset + 6, 4));

            if (jpegLen > 0 && offset + 10 + jpegLen <= data.Length)
            {
                var jpeg = new byte[jpegLen];
                Buffer.BlockCopy(data, offset + 10, jpeg, 0, jpegLen);
                result.Add((w, h, jpeg));
            }
        }
        return result;
    }

    private static int ParseShowFile(
        string showPath,
        Func<ushort, string> resolveTag,
        List<DwinDgusProjectWriter.DgusWidgetInfo> outWidgets)
    {
        byte[] b = File.ReadAllBytes(showPath);
        if (b.Length < 0x14 || b[0] != 0x14 || Encoding.ASCII.GetString(b, 1, 6) != "DGUS_2")
            return 0;

        int pages = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(8, 2));
        for (ushort p = 0; p < pages; p++)
        {
            int hdrPos = 0x10 + p * 4;
            if (hdrPos + 4 > b.Length) break;

            uint entry = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(hdrPos, 4));
            int count = (int)(entry >> 24);
            int offset = (int)(entry & 0x00FFFFFF);

            for (int i = 0; i < count; i++)
            {
                int recPos = offset + i * 32;
                if (recPos + 32 > b.Length) break;

                var rec = b.AsSpan(recPos, 32);
                ushort code = BinaryPrimitives.ReadUInt16BigEndian(rec[..2]);

                if (code == 0x5A04) { ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2)); ushort cx = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2)); ushort cy = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2)); ushort ic = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2)); byte lib = rec[14]; short vmin = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(16, 2)); short vmax = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(18, 2)); short a1 = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(20, 2)); short a2 = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(22, 2)); outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo("Dial", p, Math.Max(0, cx - 50), Math.Max(0, cy - 50), cx + 50, cy + 50, vp, resolveTag(vp), IntDigits: a1, FracDigits: a2, KeyCode: ic, Min: vmin, Max: vmax, Channel: lib)); }
                else if (code == 0x5A06) { ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2)); ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2)); ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2)); byte px = rec[12]; int sz = Math.Max(40, px * 29); outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo("QrCode", p, x, y, x + sz, y + sz, vp, resolveTag(vp), Channel: px)); }
                else if (code == 0x5A13) { ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2)); ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2)); outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo("RtcClock", p, x, y, x + 160, y + 24, 0x0010, "RTC_Clock")); }
                else if (code == 0x5A02) { ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2)); short vMin = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(8, 2)); short vMax = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(10, 2)); ushort x1 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2)); ushort x2 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(14, 2)); ushort iconId = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(16, 2)); ushort y1 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(18, 2)); byte lib = rec[22]; outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(Kind: "Slider", PageId: p, X1: x1, Y1: y1, X2: Math.Max(x1 + 20, x2), Y2: y1 + 24, Vp: vp, TagName: resolveTag(vp), KeyCode: iconId, Min: vMin, Max: vMax, Channel: lib)); } else if (code == 0x5A20) // Real-Time Curve
                {
                    ushort xs = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
                    ushort ys = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
                    ushort xe = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2));
                    ushort ye = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(14, 2));
                    ushort col565 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(20, 2));
                    byte ch = rec[24];

                    outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                        Kind: "Curve",
                        PageId: p,
                        X1: xs, Y1: ys, X2: xe, Y2: ye,
                        Vp: 0x0310,
                        TagName: $"Curve_CH{ch}",
                        ColorHex: Rgb565ToHex(col565),
                        Channel: ch));
                }
                                else if (code == 0x5A03) // Artistic Variable Display (40.icl)
                {
                    ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2));
                    ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
                    ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
                    ushort icon0 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2));
                    byte iconLib = rec[14];
                    byte nInt = rec[16];
                    byte nDot = rec[17];
                    int totalCh = nInt + (nDot > 0 ? nDot + 1 : 0);

                    outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                        Kind: "ArtisticVar",
                        PageId: p,
                        X1: x, Y1: y, X2: x + Math.Max(20, totalCh * 20), Y2: y + 36,
                        Vp: vp,
                        TagName: resolveTag(vp),
                        IntDigits: nInt,
                        FracDigits: nDot,
                        KeyCode: icon0,
                        Channel: iconLib));
                }
				else if (code == 0x5A00) // Variable Icon: len=0x0A, VMin@12 VMax@14 IconMin@16 IconMax@18 Lib@20
				{
					ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2));
					ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
					ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
					short vMin = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(12, 2));
					short vMax = BinaryPrimitives.ReadInt16BigEndian(rec.Slice(14, 2));
					ushort iconMin = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(16, 2));
					ushort iconMax = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(18, 2));
					byte lib = rec[20];
					outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
						Kind: "IconVar", PageId: p,
						X1: x, Y1: y, X2: x + 160, Y2: y + 36,
						Vp: vp, TagName: resolveTag(vp),
						IntDigits: iconMin, FracDigits: iconMax,
						Min: vMin, Max: vMax, Channel: lib));
				}
                else if (code == 0x5A12)
                {
                    ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2));
                    ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
                    ushort col565 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
                    byte fontSize = rec[12];
                    outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                        Kind: "RtcClock", PageId: p, X1: x, Y1: y, X2: x + 160, Y2: y + 24,
                        Vp: 0x0010, TagName: "RTC_Clock", ColorHex: Rgb565ToHex(col565), FontSize: fontSize));
                }
                else if (code == 0x5A31)
                {
                    ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2));
                    ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
                    ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
                    ushort vw = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2));
                    ushort vh = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(14, 2));
                    outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                        Kind: "Video", PageId: p, X1: x, Y1: y, X2: x + vw, Y2: y + vh,
                        Vp: vp, TagName: resolveTag(vp), KeyCode: 42, Channel: rec[17], IntDigits: rec[16]));
                }
                else if (code == 0x5A10) // Data Variable Display
                {
                    ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(6, 2));
                    ushort x = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(8, 2));
                    ushort y = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(10, 2));
                    ushort col565 = BinaryPrimitives.ReadUInt16BigEndian(rec.Slice(12, 2));
                    byte fontSize = rec[15];
                    byte intDigits = rec[17];
                    byte fracDigits = rec[18];

                    outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                        Kind: "DataVar",
                        PageId: p,
                        X1: x, Y1: y, X2: x + (intDigits + fracDigits + 1) * Math.Max(8, (int)fontSize), Y2: y + fontSize * 2,
                        Vp: vp,
                        TagName: resolveTag(vp),
                        ColorHex: Rgb565ToHex(col565),
                        FontSize: fontSize,
                        IntDigits: intDigits,
                        FracDigits: fracDigits));
                }
            }
        }
        return pages;
    }

    private static void ParseTouchFile(
        string touchPath,
        Func<ushort, string> resolveTag,
        List<DwinDgusProjectWriter.DgusWidgetInfo> outWidgets)
    {
        byte[] b = File.ReadAllBytes(touchPath);
        int i = 0;
        while (i + 16 <= b.Length)
        {
            if (b[i] == 0xFF && b[i + 1] == 0xFF)
                break;

            var rec16 = b.AsSpan(i, 16);
            ushort pageId = BinaryPrimitives.ReadUInt16BigEndian(rec16[..2]);
            ushort x1 = BinaryPrimitives.ReadUInt16BigEndian(rec16.Slice(2, 2));
            ushort y1 = BinaryPrimitives.ReadUInt16BigEndian(rec16.Slice(4, 2));
            ushort x2 = BinaryPrimitives.ReadUInt16BigEndian(rec16.Slice(6, 2));
            ushort y2 = BinaryPrimitives.ReadUInt16BigEndian(rec16.Slice(8, 2));

            // 16-Р±Р°Р№С‚РЅР°СЏ Р·Р°РїРёСЃСЊ Basic Touch (РїРµСЂРµС…РѕРґ РЅР° СЃС‚СЂР°РЅРёС†Сѓ)
            // 16-Р±Р°Р№С‚РЅР°СЏ Р·Р°РїРёСЃСЊ Basic Touch (РїРµСЂРµС…РѕРґ РЅР° СЃС‚СЂР°РЅРёС†Сѓ)
            if (rec16[12] == 0xFF && rec16[13] == 0x00 && rec16[14] == 0x00 && rec16[15] == 0x00)
            {
                ushort targetPage = BinaryPrimitives.ReadUInt16BigEndian(rec16.Slice(10, 2));
                outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                    Kind: "TouchPage",
                    PageId: pageId,
                    X1: x1, Y1: y1, X2: x2, Y2: y2,
                    Vp: 0x0084,
                    TagName: $"GotoPage_{targetPage}",
                    TargetPage: targetPage));
                i += 16;
                continue;
            }

            if (i + 32 > b.Length) break;
            var rec32 = b.AsSpan(i, 32);
            ushort tpCode = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(14, 2));
            ushort vp = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(17, 2));

            if (tpCode == 0xFE00)
            {
                outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo("DataInput", pageId, x1, y1, x2, y2, vp, resolveTag(vp), IntDigits: rec32[19], FracDigits: rec32[20], TargetPage: BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(22, 2))));
            }
            else if (tpCode == 0xFE01)
            {
                ushort kc = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(17, 2));
                outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo("KbKey", pageId, x1, y1, x2, y2, 0, $"KbKey_0x{kc:X4}", KeyCode: kc));
            }
            else if (tpCode == 0xFE05) // Return Key Code
            {
                ushort keyCode = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(20, 2));
                outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                    Kind: "TouchKey",
                    PageId: pageId,
                    X1: x1, Y1: y1, X2: x2, Y2: y2,
                    Vp: vp,
                    TagName: resolveTag(vp),
                    KeyCode: keyCode));
            }
            else if (tpCode == 0xFE02) // Incremental Adjustment
            {
                bool up = rec32[20] == 0x01;
                ushort step = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(22, 2));
                ushort min = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(24, 2));
                ushort max = BinaryPrimitives.ReadUInt16BigEndian(rec32.Slice(26, 2));

                outWidgets.Add(new DwinDgusProjectWriter.DgusWidgetInfo(
                    Kind: "TouchInc",
                    PageId: pageId,
                    X1: x1, Y1: y1, X2: x2, Y2: y2,
                    Vp: vp,
                    TagName: resolveTag(vp),
                    IncUp: up,
                    Step: step,
                    Min: min,
                    Max: max));
            }

            i += 32;
        }
    }

    private static List<MenuNodeConfig> BuildOrderedNodes(AppUiConfiguration? cfg)
    {
        if (cfg == null || cfg.Nodes.Count == 0)
            return new List<MenuNodeConfig>();

        var nodes = cfg.Nodes.ToList();
        int initIdx = nodes.FindIndex(n => n.Id == cfg.InitialNodeId);
        if (initIdx > 0)
        {
            var init = nodes[initIdx];
            nodes.RemoveAt(initIdx);
            nodes.Insert(0, init);
        }
        return nodes;
    }

    private static string Rgb565ToHex(ushort c565)
    {
        int r = ((c565 >> 11) & 0x1F) * 255 / 31;
        int g = ((c565 >> 5) & 0x3F) * 255 / 63;
        int b = (c565 & 0x1F) * 255 / 31;
        return $"#{r:X2}{g:X2}{b:X2}";
    }
}

