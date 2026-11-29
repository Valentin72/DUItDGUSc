using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Duit;

/// <summary>
/// Обратный декомпилятор: восстанавливает AppUiConfiguration (.json или .yaml)
/// из скомпилированной папки DWIN_SET (14ShowFile.bin + 13TouchFile.bin + 32.icl).
/// </summary>
public static class DwinDecompiler
{
    private sealed record RawShowItem(
        ushort PageId, ushort Code, ushort Vp, int X, int Y,
        int FontSize, int IntDigits, int FracDigits,
        int X2, int Y2, byte Channel);

    private sealed record RawTouchItem(
        ushort PageId, string Kind, int X1, int Y1, int X2, int Y2,
        ushort Vp, ushort TargetPage, ushort KeyCode,
        bool IncUp, bool Loop, ushort Step, ushort Min, ushort Max);

    public static int DecompileToFile(string dwinSetDir, string? regsPath = null, string? outPath = null)
    {
        if (!Directory.Exists(dwinSetDir))
        {
            Console.Error.WriteLine($"Папка DWIN_SET не найдена: {dwinSetDir}");
            return 1;
        }

        // 1. Обратная карта VP -> ModbusTagEntry
        var regs = !string.IsNullOrEmpty(regsPath) && File.Exists(regsPath)
            ? ModbusRegisterLoader.Load(regsPath)
            : (File.Exists("registers.yaml") ? ModbusRegisterLoader.Load("registers.yaml") : new List<ModbusTagEntry>());

        var vpToReg = new Dictionary<ushort, ModbusTagEntry>();
        foreach (var r in regs)
            vpToReg[DwinVpMap.ToVp(r.Addr)] = r;

        string TagName(ushort vp) =>
            vpToReg.TryGetValue(vp, out var r) ? r.Tag : $"VP_0x{vp:X4}";

        int TagScale(ushort vp) =>
            vpToReg.TryGetValue(vp, out var r) ? DwinVpMap.Scale(r) : 1;

        string TagUnit(ushort vp) =>
            vpToReg.TryGetValue(vp, out var r) ? (r.Unit ?? "") : "";

        // 2. Читаем размеры экрана и число слайдов из 32.icl
        var (w, h, iclPages) = ReadIclHeader(Path.Combine(dwinSetDir, "32.icl"));

        // 3. Парсим 14ShowFile.bin и 13TouchFile.bin
        var shows = ReadShowItems(Path.Combine(dwinSetDir, "14ShowFile.bin"), out int showPages);
        var touches = ReadTouchItems(Path.Combine(dwinSetDir, "13TouchFile.bin"));

        int totalPages = Math.Max(1, Math.Max(iclPages, showPages));
        if (touches.Count > 0)
            totalPages = Math.Max(totalPages, touches.Max(t => t.PageId) + 1);

        var cfg = new AppUiConfiguration
        {
            InitialNodeId = "Page_0",
            ScreenWidth = w,
            ScreenHeight = h,
            DeviceName = "DWIN_Decompiled",
            HeaderStatusTemplate = "DWIN DGUS II ({ScreenWidth}x{ScreenHeight})"
        };

        // 4. Собираем узлы меню по страницам
        for (ushort p = 0; p < totalPages; p++)
        {
            var node = BuildPageNode(p, w, h,
                shows.Where(s => s.PageId == p).ToList(),
                touches.Where(t => t.PageId == p).ToList(),
                TagName, TagScale, TagUnit);
            cfg.Nodes.Add(node);
        }

        string target = string.IsNullOrWhiteSpace(outPath) ? "decompiled_dwin.json" : outPath;
        if (target.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || target.EndsWith(".yml", StringComparison.OrdinalIgnoreCase))
        {
            var ySer = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull | DefaultValuesHandling.OmitEmptyCollections)
                .Build();
            File.WriteAllText(target, ySer.Serialize(MenuCompiler.ToYamlDoc(cfg)), Encoding.UTF8);
        }
        else
        {
            var jsonOpts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                Converters = { new JsonStringEnumConverter() }
            };
            File.WriteAllText(target, JsonSerializer.Serialize(cfg, jsonOpts), Encoding.UTF8);
        }

        Console.WriteLine($"[OK] Декомпиляция DWIN_SET -> {target} (страниц: {totalPages}, виджетов: {shows.Count}, тач-зон: {touches.Count})");
        return 0;
    }
    private static MenuNodeConfig BuildPageNode(
        ushort pageId, int w, int h,
        List<RawShowItem> pageShows,
        List<RawTouchItem> pageTouches,
        Func<ushort, string> tagName,
        Func<ushort, int> tagScale,
        Func<ushort, string> tagUnit)
    {
        const int gridRows = 6;
        const int gridCols = 4;

        var node = new MenuNodeConfig
        {
            Id = $"Page_{pageId}",
            Title = $"Экран {pageId}",
            ParentNodeId = pageId == 0 ? null : "Page_0",
            Layout = new ScreenLayoutConfig
            {
                Mode = "Grid",
                Rows = gridRows,
                Columns = gridCols
            }
        };

        // Группируем парные кнопки инкремента (- / +) по одному VP в Basic.SpinBox
        var spinVps = pageTouches
            .Where(t => t.Kind == "Inc")
            .GroupBy(t => t.Vp)
            .Where(g => g.Any(x => !x.IncUp) && g.Any(x => x.IncUp))
            .Select(g => g.Key)
            .ToHashSet();

        foreach (var vp in spinVps)
        {
            var minus = pageTouches.First(t => t.Vp == vp && !t.IncUp);
            var plus = pageTouches.First(t => t.Vp == vp && t.IncUp);
            int scale = Math.Max(1, tagScale(vp));
            string tag = tagName(vp);

            int cx = (minus.X1 + plus.X2) / 2;
            int cy = (minus.Y1 + plus.Y2) / 2;
            int col = Math.Clamp(cx * gridCols / Math.Max(1, w), 0, gridCols - 1);
            int row = Math.Clamp(cy * gridRows / Math.Max(1, h), 0, gridRows - 1);

            node.Layout.Widgets.Add(new WidgetPlacementConfig
            {
                WidgetType = "Basic.SpinBox",
                Row = row,
                Col = col,
                RowSpan = 1,
                ColSpan = 1,
                Parameters = new Dictionary<string, string>
                {
                    ["Label"] = tag,
                    ["Var"] = tag,
                    ["Unit"] = tagUnit(vp),
                    ["Step"] = (plus.Step / (double)scale).ToString(CultureInfo.InvariantCulture),
                    ["Min"] = (plus.Min / (double)scale).ToString(CultureInfo.InvariantCulture),
                    ["Max"] = (plus.Max / (double)scale).ToString(CultureInfo.InvariantCulture)
                }
            });
        }

        // Отображаемые виджеты (кроме тех, что уже поглощены SpinBox)
        foreach (var s in pageShows)
        {
            if (s.Code == 0x5A10 && spinVps.Contains(s.Vp))
                continue;

            int col = Math.Clamp(s.X * gridCols / Math.Max(1, w), 0, gridCols - 1);
            int row = Math.Clamp(s.Y * gridRows / Math.Max(1, h), 0, gridRows - 1);

            if (s.Code == 0x5A20)
            {
                int colSpan = Math.Clamp((s.X2 - s.X) * gridCols / Math.Max(1, w), 1, gridCols - col);
                int rowSpan = Math.Clamp((s.Y2 - s.Y) * gridRows / Math.Max(1, h), 1, gridRows - row);
                node.Layout.Widgets.Add(new WidgetPlacementConfig
                {
                    WidgetType = "Basic.Curve",
                    Row = row,
                    Col = col,
                    RowSpan = rowSpan,
                    ColSpan = colSpan,
                    Parameters = new Dictionary<string, string>
                    {
                        ["Label"] = $"Осциллограф CH{s.Channel}",
                        ["Channel"] = s.Channel.ToString(CultureInfo.InvariantCulture)
                    }
                });
            }
            else if (s.Code == 0x5A10)
            {
                string tag = tagName(s.Vp);
                bool isBig = s.FontSize >= 16;
                var pars = new Dictionary<string, string> { ["Var"] = tag };

                if (isBig)
                {
                    pars["IntDigits"] = s.IntDigits.ToString(CultureInfo.InvariantCulture);
                    pars["FracDigits"] = s.FracDigits.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    pars["Label"] = tag;
                    pars["Unit"] = tagUnit(s.Vp);
                    pars["Format"] = $"F{s.FracDigits}";
                }

                node.Layout.Widgets.Add(new WidgetPlacementConfig
                {
                    WidgetType = isBig ? "Basic.ArtisticVar" : "Basic.TagText",
                    Row = row,
                    Col = col,
                    RowSpan = 1,
                    ColSpan = 1,
                    Parameters = pars
                });
            }
        }

        // Оставшиеся тач-зоны распределяем по софт-кнопкам L1..L5, R1..R5, Tab1..Tab5
        var slotOrder = new[]
        {
            SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5,
            SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4, SoftKeyId.R5,
            SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5
        };

        int slotIdx = 0;
        foreach (var t in pageTouches)
        {
            if (t.Kind == "Inc" && spinVps.Contains(t.Vp)) continue;
            if (slotIdx >= slotOrder.Length) break;

            var sk = new SoftKeyConfig();
            if (t.Kind == "Page")
            {
                sk.Label = $"Экран {t.TargetPage}";
                sk.NavigateTo = $"Page_{t.TargetPage}";
            }
            else if (t.Kind == "Key")
            {
                string tag = tagName(t.Vp);
                int scale = Math.Max(1, tagScale(t.Vp));
                double val = t.KeyCode / (double)scale;
                sk.Label = $"{tag}={val.ToString(CultureInfo.InvariantCulture)}";
                sk.Action = "SetTag";
                sk.Param = $"{tag}={val.ToString(CultureInfo.InvariantCulture)}";
            }
            else if (t.Kind == "Inc")
            {
                string tag = tagName(t.Vp);
                sk.Label = tag;
                if (t.Min == 0 && t.Max == 1 && t.Loop)
                {
                    sk.Action = "ToggleTag";
                    sk.Param = tag;
                }
                else
                {
                    sk.Action = "CycleTag";
                    sk.Param = $"{tag}:{t.Max + 1}";
                }
            }

            node.SoftKeys[slotOrder[slotIdx++]] = sk;
        }

        return node;
    }

    private static (int W, int H, int Pages) ReadIclHeader(string iclPath)
    {
        if (!File.Exists(iclPath)) return (480, 480, 1);
        byte[] data = File.ReadAllBytes(iclPath);
        if (data.Length < 20 || Encoding.ASCII.GetString(data, 0, 6) != "DGUS_3")
            return (480, 480, 1);

        int pages = data[0x0E] + 1;
        int off0 = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(0x10, 4));
        if (off0 > 0 && off0 + 4 <= data.Length)
        {
            int w = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(off0, 2));
            int h = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(off0 + 2, 2));
            return (w > 0 ? w : 480, h > 0 ? h : 480, pages);
        }
        return (480, 480, pages);
    }

    private static List<RawShowItem> ReadShowItems(string showPath, out int pageCount)
    {
        pageCount = 0;
        var list = new List<RawShowItem>();
        if (!File.Exists(showPath)) return list;

        byte[] b = File.ReadAllBytes(showPath);
		if (b.Length < 0x14 || b.AsSpan(0, 1)[0] != 0x14 || Encoding.ASCII.GetString(b, 1, 6) != "DGUS_2")
    return list;
/*
        if (b.Length < 0x14 || b != 0x14 || Encoding.ASCII.GetString(b, 1, 6) != "DGUS_2")
            return list;*/

        pageCount = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(8, 2));
        for (ushort p = 0; p < pageCount; p++)
        {
            int hdrPos = 0x10 + p * 4;
            if (hdrPos + 4 > b.Length) break;

            uint entry = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(hdrPos, 4));
            int count = (int)(entry >> 24);
            int offset = (int)(entry & 0x00FFFFFF);

            for (int i = 0; i < count; i++)
            {
                int pos = offset + i * 32;
                if (pos + 32 > b.Length) break;

                var r = b.AsSpan(pos, 32);
                ushort code = BinaryPrimitives.ReadUInt16BigEndian(r[..2]);
                /*if (code == 0x5A20)
                {
                    list.Add(new RawShowItem(
                        p, code, 0x0310,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(8, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(10, 2)),
                        12, 0, 0,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(12, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(14, 2)),
                        r));
                }*/
				if (code == 0x5A20)
                {
                    list.Add(new RawShowItem(
                        p, code, 0x0310,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(8, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(10, 2)),
                        12, 0, 0,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(12, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(14, 2)),
                        r.Slice(24, 1)[0]));
                }
                else if (code == 0x5A10)
                {
                    list.Add(new RawShowItem(
                        p, code,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(6, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(8, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(10, 2)),
                        r.Slice(15, 1)[0],
                        r.Slice(17, 1)[0],
                        r.Slice(18, 1)[0],
                        0, 0, 0));
                }

                /*else if (code == 0x5A10)
                {
                    list.Add(new RawShowItem(
                        p, code,
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(6, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(8, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(r.Slice(10, 2)),
                        r, r, r,
                        0, 0, 0));
                }*/
            }
        }
        return list;
    }

    private static List<RawTouchItem> ReadTouchItems(string touchPath)
    {
        var list = new List<RawTouchItem>();
        if (!File.Exists(touchPath)) return list;

        byte[] b = File.ReadAllBytes(touchPath);
        int i = 0;
        while (i + 16 <= b.Length)
        {
            if (b[i] == 0xFF && b[i + 1] == 0xFF) break;

            var r16 = b.AsSpan(i, 16);
            ushort page = BinaryPrimitives.ReadUInt16BigEndian(r16[..2]);
            int x1 = BinaryPrimitives.ReadUInt16BigEndian(r16.Slice(2, 2));
            int y1 = BinaryPrimitives.ReadUInt16BigEndian(r16.Slice(4, 2));
            int x2 = BinaryPrimitives.ReadUInt16BigEndian(r16.Slice(6, 2));
            int y2 = BinaryPrimitives.ReadUInt16BigEndian(r16.Slice(8, 2));

            //if (r16[12] == 0xFF && r16[13] == 0x00 && r16[14] == 0x00 && r16[15] == 0x00)
			if (r16.Slice(12, 1)[0] == 0xFF && r16.Slice(13, 1)[0] == 0x00 && r16.Slice(14, 1)[0] == 0x00 && r16.Slice(15, 1)[0] == 0x00)
			{
                ushort target = BinaryPrimitives.ReadUInt16BigEndian(r16.Slice(10, 2));
                list.Add(new RawTouchItem(page, "Page", x1, y1, x2, y2, 0x0084, target, 0, true, false, 0, 0, 0));
                i += 16;
                continue;
            }

            if (i + 32 > b.Length) break;
            var r32 = b.AsSpan(i, 32);
            ushort tpCode = BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(14, 2));
            ushort vp = BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(17, 2));

            if (tpCode == 0xFE05)
            {
                ushort kc = BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(20, 2));
                list.Add(new RawTouchItem(page, "Key", x1, y1, x2, y2, vp, 0, kc, true, false, 0, 0, 0));
            }
            /*else if (tpCode == 0xFE02)
            {
                list.Add(new RawTouchItem(
                    page, "Inc", x1, y1, x2, y2, vp, 0, 0,
                    r32[20] == 0x01,
                    r32[21] == 0x01,
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(22, 2)),
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(24, 2)),
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(26, 2))));
            }*/
            else if (tpCode == 0xFE02)
            {
                list.Add(new RawTouchItem(
                    page, "Inc", x1, y1, x2, y2, vp, 0, 0,
                    r32.Slice(20, 1)[0] == 0x01,
                    r32.Slice(21, 1)[0] == 0x01,
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(22, 2)),
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(24, 2)),
                    BinaryPrimitives.ReadUInt16BigEndian(r32.Slice(26, 2))));
            }

            i += 32;
        }
        return list;
    }
}
