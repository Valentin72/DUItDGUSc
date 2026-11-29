using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace UISeeker
{
    // 1. Просто добавляйте сюда имена новых тем
    public enum UiSkin 
{ 
    AppaLcd, LeCroyAmber, LumineqEL, FutabaVfd, TektronixGreen, Dark,
    WhiteMagenta, GasPlasma, CyberMagenta, HighContrast 
}


    public record SkinPalette(
        bool IsLightTheme,
        string WinBg, string HeaderBg, string HeaderBorder, string HeaderLogo, string HeaderTitle,
        string ScreenBg, string ScreenBorder,
        string KeyBg, string KeyFg, string KeyBorder,
        string KeyActiveBg, string KeyActiveFg, string KeyActiveBorder,
        string KeyAccentBg, string KeyAccentFg, string KeyAccentBorder,
        string KeyDesignBg, string KeyDesignFg, string KeyDesignBorder,
        string CardBg, string PrimaryInk, string SecondaryInk
    );

    public static class ThemeManager
    {
        //private static readonly string PrefFile = Path.Combine(AppContext.BaseDirectory, "theme.json");
        private static readonly string PrefFile = Path.Combine(AppContext.BaseDirectory, "config", "theme.json");
		public static UiSkin CurrentSkin { get; private set; } = UiSkin.AppaLcd;
        public static event Action<UiSkin>? SkinChanged;
		public static string CurrentThemeName { get; private set; } = "AppaLcd";
        public static string WorkbenchThemeName { get; private set; } = "Dark";
        private static readonly string CustomThemesFile = Path.Combine(AppContext.BaseDirectory, "config", "custom_themes.json");
        private static readonly string WbPrefFile = Path.Combine(AppContext.BaseDirectory, "config", "wb_theme.txt");
        public static Dictionary<string, SkinPalette> CustomSkins { get; } = LoadCustomThemes();
        public static SkinPalette CurrentPalette => GetPalette(CurrentThemeName);
        // 2. Здесь настраиваются цвета всех тем
        public static readonly Dictionary<UiSkin, SkinPalette> Skins = new()
        {
            [UiSkin.AppaLcd] = new(
                IsLightTheme: true,
                WinBg: "#789085", HeaderBg: "#6D857A", HeaderBorder: "#2A3B34", HeaderLogo: "#0A4B8F", HeaderTitle: "#111916",
                ScreenBg: "#8EA69B", ScreenBorder: "#2A3B34",
                KeyBg: "#8EA69B", KeyFg: "#111916", KeyBorder: "#2A3B34",
                KeyActiveBg: "#0A4B8F", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#073566",
                KeyAccentBg: "#5B786A", KeyAccentFg: "#111916", KeyAccentBorder: "#1E3A2F",
                KeyDesignBg: "#789085", KeyDesignFg: "#111916", KeyDesignBorder: "#2A3B34",
                CardBg: "#9AB2A7", PrimaryInk: "#111916", SecondaryInk: "#0A4B8F"
            ),
            [UiSkin.LeCroyAmber] = new(
    IsLightTheme: false,
    WinBg: "#0D0800", HeaderBg: "#1A1100", HeaderBorder: "#7A5200", HeaderLogo: "#FFB000", HeaderTitle: "#FFD54F",
    ScreenBg: "#140D00", ScreenBorder: "#FFB000",
    KeyBg: "#1F1400", KeyFg: "#FFB000", KeyBorder: "#7A5200",
    KeyActiveBg: "#FFB000", KeyActiveFg: "#140D00", KeyActiveBorder: "#FFD54F",
    KeyAccentBg: "#166534", KeyAccentFg: "#FFFFFF", KeyAccentBorder: "#14532D",
//KeyAccentBg: "#D97706", KeyAccentFg: "#0D0800", KeyAccentBorder: "#FFB000", // Яркий янтарный акцент
    KeyDesignBg: "#291B00", KeyDesignFg: "#FFB000", KeyDesignBorder: "#7A5200",
    CardBg: "#1F1400", PrimaryInk: "#FFB000", SecondaryInk: "#FFD54F"
),
[UiSkin.LumineqEL] = new(
    IsLightTheme: false,
    WinBg: "#050402", HeaderBg: "#0F0C05", HeaderBorder: "#664400", HeaderLogo: "#FFAA00", HeaderTitle: "#FFCC33",
    ScreenBg: "#080602", ScreenBorder: "#FFAA00",
    KeyBg: "#120E04", KeyFg: "#FFAA00", KeyBorder: "#664400",
    KeyActiveBg: "#FFAA00", KeyActiveFg: "#080602", KeyActiveBorder: "#FFDD66",
    KeyAccentBg: "#CC8800", KeyAccentFg: "#050402", KeyAccentBorder: "#FFCC33", // Яркий золотой акцент
    KeyDesignBg: "#1C1506", KeyDesignFg: "#FFAA00", KeyDesignBorder: "#664400",
    CardBg: "#120E04", PrimaryInk: "#FFAA00", SecondaryInk: "#FFDD66"
),
[UiSkin.FutabaVfd] = new(
    IsLightTheme: false,
    WinBg: "#030B0A", HeaderBg: "#071816", HeaderBorder: "#0E4D45", HeaderLogo: "#00FFD4", HeaderTitle: "#A6FFF0",
    ScreenBg: "#041110", ScreenBorder: "#00FFD4",
    KeyBg: "#081E1B", KeyFg: "#00FFD4", KeyBorder: "#0E4D45",
    KeyActiveBg: "#00FFD4", KeyActiveFg: "#041110", KeyActiveBorder: "#A6FFF0",
    KeyAccentBg: "#00B89C", KeyAccentFg: "#030B0A", KeyAccentBorder: "#00FFD4", // Яркий бирюзовый акцент вместо синего!
    KeyDesignBg: "#0B2925", KeyDesignFg: "#00FFD4", KeyDesignBorder: "#0E4D45",
    CardBg: "#081E1B", PrimaryInk: "#00FFD4", SecondaryInk: "#38BDF8"
),

            [UiSkin.TektronixGreen] = new(
                IsLightTheme: false,
                WinBg: "#050F0A", HeaderBg: "#0A1F14", HeaderBorder: "#1E5E3A", HeaderLogo: "#00FF66", HeaderTitle: "#80FFB3",
                ScreenBg: "#07170E", ScreenBorder: "#00FF66",
                KeyBg: "#0D2618", KeyFg: "#00FF66", KeyBorder: "#1E5E3A",
                KeyActiveBg: "#00FF66", KeyActiveFg: "#050F0A", KeyActiveBorder: "#80FFB3",
                KeyAccentBg: "#143D26", KeyAccentFg: "#80FFB3", KeyAccentBorder: "#00FF66",
                KeyDesignBg: "#10301E", KeyDesignFg: "#00FF66", KeyDesignBorder: "#1E5E3A",
                CardBg: "#0D2618", PrimaryInk: "#00FF66", SecondaryInk: "#80FFB3"
            ),
            [UiSkin.Dark] = new(
                IsLightTheme: false,
                WinBg: "#121417", HeaderBg: "#1A1F26", HeaderBorder: "#2C3440", HeaderLogo: "#4CC2FF", HeaderTitle: "#F8FAFC",
                ScreenBg: "#181C22", ScreenBorder: "#2C3440",
                KeyBg: "#1E242B", KeyFg: "#B0BAC5", KeyBorder: "#323B46",
                KeyActiveBg: "#005A9E", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#2B88D8",
                KeyAccentBg: "#243B2C", KeyAccentFg: "#69F0AE", KeyAccentBorder: "#2E7D32",
                KeyDesignBg: "#26323F", KeyDesignFg: "#E2E8F0", KeyDesignBorder: "#64748B",
                CardBg: "#13171D", PrimaryInk: "#00E676", SecondaryInk: "#4CC2FF"
            ),
			[UiSkin.WhiteMagenta] = new(
    IsLightTheme: true,
    WinBg: "#E2E8F0", HeaderBg: "#F8FAFC", HeaderBorder: "#CBD5E1", HeaderLogo: "#D900D9", HeaderTitle: "#0F172A",
    ScreenBg: "#F1F5F9", ScreenBorder: "#94A3B8",
    KeyBg: "#FFFFFF", KeyFg: "#1E293B", KeyBorder: "#94A3B8",
    KeyActiveBg: "#D900D9", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#86198F",
    KeyAccentBg: "#0284C7", KeyAccentFg: "#FFFFFF", KeyAccentBorder: "#0369A1",
    KeyDesignBg: "#E2E8F0", KeyDesignFg: "#0F172A", KeyDesignBorder: "#64748B",
    CardBg: "#FFFFFF", PrimaryInk: "#0F172A", SecondaryInk: "#D900D9"
),
[UiSkin.GasPlasma] = new(
    IsLightTheme: false,
    WinBg: "#0A020A", HeaderBg: "#170517", HeaderBorder: "#6B006B", HeaderLogo: "#FF00FF", HeaderTitle: "#FF99FF",
    ScreenBg: "#100310", ScreenBorder: "#FF00FF",
    KeyBg: "#1F071F", KeyFg: "#FF55FF", KeyBorder: "#6B006B",
    KeyActiveBg: "#0000AA", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#000000",
//KeyActiveBg: "#FF00FF", KeyActiveFg: "#0A020A", KeyActiveBorder: "#FFFFFF",
    KeyAccentBg: "#B800B8", KeyAccentFg: "#FFFFFF", KeyAccentBorder: "#FF77FF",
    KeyDesignBg: "#290A29", KeyDesignFg: "#FF77FF", KeyDesignBorder: "#6B006B",
    CardBg: "#1A061A", PrimaryInk: "#FF55FF", SecondaryInk: "#FFFFFF"
),
[UiSkin.CyberMagenta] = new(
    IsLightTheme: false,
    WinBg: "#090D16", HeaderBg: "#111827", HeaderBorder: "#374151", HeaderLogo: "#FF00FF", HeaderTitle: "#F8FAFC",
    ScreenBg: "#0F172A", ScreenBorder: "#38BDF8",
    KeyBg: "#1E293B", KeyFg: "#E2E8F0", KeyBorder: "#475569",
    KeyActiveBg: "#FF00FF", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#F0ABFC",
    KeyAccentBg: "#0284C7", KeyAccentFg: "#FFFFFF", KeyAccentBorder: "#38BDF8",
    KeyDesignBg: "#1E293B", KeyDesignFg: "#38BDF8", KeyDesignBorder: "#475569",
    CardBg: "#162033", PrimaryInk: "#38BDF8", SecondaryInk: "#FF00FF"
),
[UiSkin.HighContrast] = new(
    IsLightTheme: true,
    WinBg: "#F1F5F9", HeaderBg: "#FFFFFF", HeaderBorder: "#000000", HeaderLogo: "#FF00FF", HeaderTitle: "#000000",
    ScreenBg: "#FFFFFF", ScreenBorder: "#000000",
    KeyBg: "#FFFFFF", KeyFg: "#000000", KeyBorder: "#000000",
    KeyActiveBg: "#FF00FF", KeyActiveFg: "#FFFFFF", KeyActiveBorder: "#000000",
    KeyAccentBg: "#000000", KeyAccentFg: "#FFFFFF", KeyAccentBorder: "#FF00FF",
    KeyDesignBg: "#E2E8F0", KeyDesignFg: "#000000", KeyDesignBorder: "#000000",
    CardBg: "#FFFFFF", PrimaryInk: "#000000", SecondaryInk: "#D900D9"
),

        };

        public static UiSkin LoadSaved()
        {
            try
            {
                if (File.Exists(PrefFile) && Enum.TryParse<UiSkin>(File.ReadAllText(PrefFile).Trim(), true, out var saved))
                    return saved;
            }
            catch { }
            return UiSkin.AppaLcd;
        }

        public static void Apply(UiSkin skin)
        {
			Directory.CreateDirectory(Path.GetDirectoryName(PrefFile)!);
            CurrentSkin = skin;
            var app = Application.Current;
            if (app == null || !Skins.TryGetValue(skin, out var p)) return;

            // Per-window RequestedThemeVariant applied individually
            void Set(string k, string hex) => app.Resources[k] = SolidColorBrush.Parse(hex);
            app.Resources["KeyFgColor"] = Color.Parse(p.KeyFg);
            app.Resources["KeyActiveFgColor"] = Color.Parse(p.KeyActiveFg);
            app.Resources["KeyAccentFgColor"] = Color.Parse(p.KeyAccentFg);

            Set("WinBgBrush", p.WinBg); Set("HeaderBgBrush", p.HeaderBg); Set("HeaderBorderBrush", p.HeaderBorder);
            Set("HeaderLogoBrush", p.HeaderLogo); Set("HeaderTitleBrush", p.HeaderTitle);
            Set("ScreenBgBrush", p.ScreenBg); Set("ScreenBorderBrush", p.ScreenBorder);
            Set("KeyBgBrush", p.KeyBg); Set("KeyFgBrush", p.KeyFg); Set("KeyBorderBrush", p.KeyBorder);
            Set("KeyActiveBgBrush", p.KeyActiveBg); Set("KeyActiveFgBrush", p.KeyActiveFg); Set("KeyActiveBorderBrush", p.KeyActiveBorder);
            Set("KeyAccentBgBrush", p.KeyAccentBg); Set("KeyAccentFgBrush", p.KeyAccentFg); Set("KeyAccentBorderBrush", p.KeyAccentBorder);
            Set("KeyDesignBgBrush", p.KeyDesignBg); Set("KeyDesignFgBrush", p.KeyDesignFg); Set("KeyDesignBorderBrush", p.KeyDesignBorder);
            Set("UiBgCard", p.CardBg);
            Set("UiBgSurface", p.HeaderBg);
            Set("UiBorderFocus", p.KeyActiveBorder);
            Set("UiBorderSubtle", p.KeyBorder);
            Set("UiAccent", p.KeyActiveBg);
            Set("UiAccentText", p.SecondaryInk);
            Set("UiTextPrimary", p.PrimaryInk);
            Set("UiTextSecondary", p.SecondaryInk);
            Set("UiLcdBg", p.ScreenBg);
            Set("UiLcdValue", p.PrimaryInk);
            Set("UiWarning", p.SecondaryInk);
            Set("UiDanger", "#B91C1C");
            Set("UiSoftKeyDangerBg", "#991B1B");
            Set("UiSoftKeyAccentBg", p.KeyAccentBg);
            app.Resources["UiCornerRadius"] = new CornerRadius(6);

            try { File.WriteAllText(PrefFile, skin.ToString()); } catch { }
            SkinChanged?.Invoke(skin);
        }

        // Автоматическая перекраска всех виджетов внутри экрана
        public static void ApplyToTree(Visual root)
        {
            if (CurrentThemeName.Equals("Dark", StringComparison.OrdinalIgnoreCase)) return; var p = CurrentPalette;

            foreach (var v in root.GetVisualDescendants())
            {
                if (v is Border b && b.Background is SolidColorBrush bg)
                {
                    uint c = bg.Color.ToUInt32() & 0x00FFFFFF;
                    if (c is 0x0B0F12 or 0x0B0F14 or 0x11161D or 0x13171D or 0x161E27 or 0x1A222D or 0x182128 or 0x1E2833 or 0x1E293B or 0x192636 or 0x203042 or 0x24364A)
                        b.Background = SolidColorBrush.Parse(p.CardBg);

                    if (b.BorderBrush is SolidColorBrush bb)
                    {
                        uint bc = bb.Color.ToUInt32() & 0x00FFFFFF;
                        if (bc is 0x2B394A or 0x2C3440 or 0x37474F or 0x262E38 or 0x323B46)
                            b.BorderBrush = SolidColorBrush.Parse(p.KeyBorder);
                    }
                }
                else if (v is TextBlock tb && tb.Parent is not Button && tb.Foreground is SolidColorBrush fg)
                {
                    uint fc = fg.Color.ToUInt32() & 0x00FFFFFF;
                    if (fc is 0xFFFFFF or 0xE0E6ED or 0xE2E8F0 or 0xCBD5E1 or 0xB0BAC5 or 0x94A3B8 or 0x90A4AE or 0x80CBC4)
    tb.Foreground = SolidColorBrush.Parse(p.PrimaryInk);
                    else if (fc is 0x00E676 or 0x69F0AE)
                        tb.Foreground = SolidColorBrush.Parse(p.PrimaryInk);
                    else if (fc is 0x4CC2FF or 0x38BDF8 or 0xFFD166 or 0xFF8A65)
                        tb.Foreground = SolidColorBrush.Parse(p.SecondaryInk);
                }
            }
        }
        public static void ApplyToEditor(Avalonia.Visual root)
        {
            bool isDark = CurrentSkin != UiSkin.AppaLcd;
            foreach (var v in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root))
            {
                if (v is Avalonia.Controls.Border b && b.Background is SolidColorBrush bg)
                {
                    uint c = bg.Color.ToUInt32() & 0x00FFFFFF;
                    if (isDark)
                    {
                        if (c == 0x8EA69B) b.Background = SolidColorBrush.Parse("#181C22");
                        else if (c is 0x789085 or 0x9AB2A7 or 0xA3B9AF) b.Background = SolidColorBrush.Parse("#222831");
                    }
                    else
                    {
                        if (c == 0x181C22) b.Background = SolidColorBrush.Parse("#8EA69B");
                        else if (c == 0x222831) b.Background = SolidColorBrush.Parse("#789085");
                    }
                }
                else if (v is Avalonia.Controls.Canvas cv && cv.Background is SolidColorBrush cbg)
                {
                    uint cc = cbg.Color.ToUInt32() & 0x00FFFFFF;
                    if (isDark && cc == 0x8EA69B) cv.Background = SolidColorBrush.Parse("#14181E");
                    else if (!isDark && cc == 0x14181E) cv.Background = SolidColorBrush.Parse("#8EA69B");
                }
                else if (v is Avalonia.Controls.TextBlock tb && tb.Foreground is SolidColorBrush fg)
                {
                    uint fc = fg.Color.ToUInt32() & 0x00FFFFFF;
                    if (isDark && fc is 0x111916 or 0x000000) tb.Foreground = SolidColorBrush.Parse("#E2E8F0");
                    else if (!isDark && fc == 0xE2E8F0) tb.Foreground = SolidColorBrush.Parse("#111916");
                }
            }
        }

                public static Dictionary<string, SkinPalette> LoadCustomThemes()
        {
            try
            {
                if (File.Exists(CustomThemesFile))
                {
                    var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, SkinPalette>>(File.ReadAllText(CustomThemesFile));
                    if (d != null) return d;
                }
            }
            catch { }
            return new Dictionary<string, SkinPalette>(StringComparer.OrdinalIgnoreCase);
        }

        public static List<string> GetAllThemeNames() =>
            Enum.GetNames<UiSkin>().Concat(CustomSkins.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        public static SkinPalette GetPalette(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (CustomSkins.TryGetValue(name, out var cp)) return cp;
                if (Enum.TryParse<UiSkin>(name, true, out var sk) && Skins.TryGetValue(sk, out var bp)) return bp;
            }
            return Skins[UiSkin.AppaLcd];
        }

        public static void SaveCustomTheme(string name, SkinPalette palette)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CustomThemesFile)!);
            CustomSkins[name] = palette;
            var opts = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(CustomThemesFile, System.Text.Json.JsonSerializer.Serialize(CustomSkins, opts));
        }

        public static bool DeleteCustomTheme(string name)
        {
            if (!CustomSkins.Remove(name)) return false;
            var opts = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(CustomThemesFile, System.Text.Json.JsonSerializer.Serialize(CustomSkins, opts));
            return true;
        }

        public static string LoadSavedDeviceThemeName()
        {
            try { if (File.Exists(PrefFile)) { var s = File.ReadAllText(PrefFile).Trim(); if (!string.IsNullOrEmpty(s)) return s; } } catch { }
            return UiSkin.AppaLcd.ToString();
        }

        public static string LoadSavedWorkbenchThemeName()
        {
            try { if (File.Exists(WbPrefFile)) { var s = File.ReadAllText(WbPrefFile).Trim(); if (!string.IsNullOrEmpty(s)) return s; } } catch { }
            return UiSkin.Dark.ToString();
        }

        public static void ApplyToDevice(string name, Window? deviceWin = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefFile)!);
            CurrentThemeName = name;
            if (Enum.TryParse<UiSkin>(name, true, out var sk)) CurrentSkin = sk;
            var p = GetPalette(name);
            var app = Application.Current;
            if (app != null)
            {
                void Set(string k, string hex) => app.Resources[k] = SolidColorBrush.Parse(hex);
                app.Resources["KeyFgColor"] = Color.Parse(p.KeyFg);
                app.Resources["KeyActiveFgColor"] = Color.Parse(p.KeyActiveFg);
                app.Resources["KeyAccentFgColor"] = Color.Parse(p.KeyAccentFg);
                Set("WinBgBrush", p.WinBg); Set("HeaderBgBrush", p.HeaderBg); Set("HeaderBorderBrush", p.HeaderBorder);
                Set("HeaderLogoBrush", p.HeaderLogo); Set("HeaderTitleBrush", p.HeaderTitle);
                Set("ScreenBgBrush", p.ScreenBg); Set("ScreenBorderBrush", p.ScreenBorder);
                Set("KeyBgBrush", p.KeyBg); Set("KeyFgBrush", p.KeyFg); Set("KeyBorderBrush", p.KeyBorder);
                Set("KeyActiveBgBrush", p.KeyActiveBg); Set("KeyActiveFgBrush", p.KeyActiveFg); Set("KeyActiveBorderBrush", p.KeyActiveBorder);
                Set("KeyAccentBgBrush", p.KeyAccentBg); Set("KeyAccentFgBrush", p.KeyAccentFg); Set("KeyAccentBorderBrush", p.KeyAccentBorder);
                Set("KeyDesignBgBrush", p.KeyDesignBg); Set("KeyDesignFgBrush", p.KeyDesignFg); Set("KeyDesignBorderBrush", p.KeyDesignBorder);
                Set("UiBgCard", p.CardBg); Set("UiBgSurface", p.HeaderBg);
                Set("UiBorderFocus", p.KeyActiveBorder); Set("UiBorderSubtle", p.KeyBorder);
                Set("UiAccent", p.KeyActiveBg); Set("UiAccentText", p.SecondaryInk);
                Set("UiTextPrimary", p.PrimaryInk); Set("UiTextSecondary", p.SecondaryInk);
                Set("UiLcdBg", p.ScreenBg); Set("UiLcdValue", p.PrimaryInk); Set("UiWarning", p.SecondaryInk);
            }
            if (deviceWin != null) deviceWin.RequestedThemeVariant = p.IsLightTheme ? ThemeVariant.Light : ThemeVariant.Dark;
            try { File.WriteAllText(PrefFile, name); } catch { }
            SkinChanged?.Invoke(CurrentSkin);
        }

        public static void ApplyToWorkbench(string name, Window wbWin)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WbPrefFile)!);
            WorkbenchThemeName = name;
            var p = GetPalette(name);
            wbWin.RequestedThemeVariant = p.IsLightTheme ? ThemeVariant.Light : ThemeVariant.Dark;
            wbWin.Background = SolidColorBrush.Parse(p.WinBg);
            wbWin.Foreground = SolidColorBrush.Parse(p.PrimaryInk);
            try { File.WriteAllText(WbPrefFile, name); } catch { }
        }

        public static (string InkHex, string MutedHex) GetContrastPair(string bgHex)
        {
            var c = Color.Parse(bgHex);
            double luma = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            return luma > 145
                ? ("#0B0F14", "#660B0F14")
                : ("#FFFFFF", "#80FFFFFF");
        }

        public static void Toggle()
        {
            var all = GetAllThemeNames();
            int idx = all.FindIndex(x => x.Equals(CurrentThemeName, StringComparison.OrdinalIgnoreCase));
            ApplyToDevice(all[(idx + 1) % all.Count]);
        }
    }
}