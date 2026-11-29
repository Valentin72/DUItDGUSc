using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Duit.DwinKit;

public sealed record DwinThemePalette(
    string Name,
    string WinBg, string HeaderBg, string HeaderBorder, string HeaderTitle,
    string ScreenBg, string ScreenBorder,
    string KeyBg, string KeyFg, string KeyBorder,
    string KeyActiveBg, string KeyActiveFg,
    string KeyAccentBg, string KeyAccentFg,
    string CardBg, string PrimaryInk, string SecondaryInk
)
{
    public ushort PrimaryInk565 => ToRgb565(PrimaryInk);
    public ushort SecondaryInk565 => ToRgb565(SecondaryInk);

    public static ushort ToRgb565(string hex)
    {
        var c = SkiaSharp.SKColor.Parse(hex);
        return (ushort)(((c.Red >> 3) << 11) | ((c.Green >> 2) << 5) | (c.Blue >> 3));
    }

    public static readonly DwinThemePalette HighContrast = new(
        "HighContrast", "#F1F5F9", "#FFFFFF", "#0F172A", "#000000",
        "#FFFFFF", "#0F172A", "#F1F5F9", "#0F172A", "#0F172A",
        "#E11D48", "#FFFFFF", "#005A9E", "#FFFFFF", "#FFFFFF", "#0F172A", "#005A9E");

    public static readonly Dictionary<string, DwinThemePalette> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HighContrast"] = HighContrast,
        ["AppaLcd"] = new("AppaLcd", "#789085", "#6D857A", "#2A3B34", "#111916", "#8EA69B", "#2A3B34", "#8EA69B", "#111916", "#2A3B34", "#0A4B8F", "#FFFFFF", "#5B786A", "#111916", "#9AB2A7", "#111916", "#0A4B8F"),
        ["LeCroyAmber"] = new("LeCroyAmber", "#0D0800", "#1A1100", "#7A5200", "#FFD54F", "#140D00", "#FFB000", "#1F1400", "#FFB000", "#7A5200", "#FFB000", "#140D00", "#166534", "#FFFFFF", "#1F1400", "#FFB000", "#FFD54F"),
        ["LumineqEL"] = new("LumineqEL", "#050402", "#0F0C05", "#664400", "#FFCC33", "#080602", "#FFAA00", "#120E04", "#FFAA00", "#664400", "#FFAA00", "#080602", "#CC8800", "#050402", "#120E04", "#FFAA00", "#FFDD66"),
        ["FutabaVfd"] = new("FutabaVfd", "#030B0A", "#071816", "#0E4D45", "#A6FFF0", "#041110", "#00FFD4", "#081E1B", "#00FFD4", "#0E4D45", "#00FFD4", "#041110", "#00B89C", "#030B0A", "#081E1B", "#00FFD4", "#38BDF8"),
        ["TektronixGreen"] = new("TektronixGreen", "#050F0A", "#0A1F14", "#1E5E3A", "#80FFB3", "#07170E", "#00FF66", "#0D2618", "#00FF66", "#1E5E3A", "#00FF66", "#050F0A", "#143D26", "#80FFB3", "#0D2618", "#00FF66", "#80FFB3"),
        ["Dark"] = new("Dark", "#121417", "#1A1F26", "#2C3440", "#F8FAFC", "#181C22", "#2C3440", "#1E242B", "#B0BAC5", "#323B46", "#005A9E", "#FFFFFF", "#243B2C", "#69F0AE", "#13171D", "#00E676", "#4CC2FF"),
        ["WhiteMagenta"] = new("WhiteMagenta", "#E2E8F0", "#F8FAFC", "#CBD5E1", "#0F172A", "#F1F5F9", "#94A3B8", "#FFFFFF", "#1E293B", "#94A3B8", "#D900D9", "#FFFFFF", "#0284C7", "#FFFFFF", "#FFFFFF", "#0F172A", "#D900D9"),
        ["GasPlasma"] = new("GasPlasma", "#0A020A", "#170517", "#6B006B", "#FF99FF", "#100310", "#FF00FF", "#1F071F", "#FF55FF", "#6B006B", "#0000AA", "#FFFFFF", "#B800B8", "#FFFFFF", "#1A061A", "#FF55FF", "#FFFFFF"),
        ["CyberMagenta"] = new("CyberMagenta", "#090D16", "#111827", "#374151", "#F8FAFC", "#0F172A", "#38BDF8", "#1E293B", "#E2E8F0", "#475569", "#FF00FF", "#FFFFFF", "#0284C7", "#FFFFFF", "#162033", "#38BDF8", "#FF00FF")
    };

    public static DwinThemePalette Resolve(string? nameOrJsonPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrJsonPath)) return HighContrast;
        if (File.Exists(nameOrJsonPath))
        {
            try
            {
                var p = JsonSerializer.Deserialize<DwinThemePalette>(File.ReadAllText(nameOrJsonPath));
                if (p != null) return p;
            }
            catch { }
        }
        return BuiltIn.TryGetValue(nameOrJsonPath.Trim(), out var b) ? b : HighContrast;
    }
}