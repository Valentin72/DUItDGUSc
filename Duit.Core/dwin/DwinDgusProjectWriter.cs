using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Duit;

/// <summary>
/// Генератор нативного проекта DWIN DGUS II V7.647:
/// создаёт структуру папок (DWIN_SET, ICON, image, TFT), DWprj.hmi, DWprj.tft и TFT/XX_page.jpg.tft.
/// </summary>
public static class DwinDgusProjectWriter
{
    public sealed record DgusWidgetInfo(
        string Kind,
        ushort PageId,
        int X1, int Y1, int X2, int Y2,
        ushort Vp,
        string TagName,
        string ColorHex = "#00E676",
        int FontSize = 12,
        int IntDigits = 3,
        int FracDigits = 2,
        ushort TargetPage = 0,
        ushort KeyCode = 0,
        bool IncUp = true,
        int Step = 1,
        int Min = 0,
        int Max = 100,
        byte Channel = 0);

    public static void WriteNativeProject(
        string projectRootDir,
        string projectName,
        int width,
        int height,
        IReadOnlyList<string> pageTitles,
        IReadOnlyList<DgusWidgetInfo> widgets)
    {
        Directory.CreateDirectory(projectRootDir);
        string dwinSetDir = Path.Combine(projectRootDir, "DWIN_SET");
        string iconDir = Path.Combine(projectRootDir, "ICON");
        string imageDir = Path.Combine(projectRootDir, "image");
        string tftDir = Path.Combine(projectRootDir, "TFT");
        Directory.CreateDirectory(dwinSetDir);
        Directory.CreateDirectory(iconDir);
        Directory.CreateDirectory(imageDir);
        Directory.CreateDirectory(tftDir);

        for (int i = 0; i < pageTitles.Count; i++)
        {
            string rootJpg = Path.Combine(projectRootDir, $"{i:D2}_page.jpg");
            string setJpg = Path.Combine(dwinSetDir, $"{i:D2}_page.jpg");
            if (File.Exists(rootJpg))
                File.Copy(rootJpg, setJpg, overwrite: true);
        }

        var hmi = new StringBuilder();
        hmi.Append("[INIT]\r\n");
        hmi.Append("PICFIX=1\r\n");
        hmi.Append($"VARCount={Math.Max(64, widgets.Count + 16)}\r\n");
        hmi.Append("Version=0\r\n");
        hmi.Append("ProVersion=647\r\n");
        hmi.Append($"SCREENDSIZE={width}X{height}\r\n");
        hmi.Append("SPADDRESS=5000\r\n");
        hmi.Append("[IMG]\r\n");
        for (int i = 0; i < pageTitles.Count; i++)
            hmi.Append($"{i:D2}={i:D2}_page.jpg\r\n");

        File.WriteAllText(
            Path.Combine(projectRootDir, "DWprj.hmi"),
            hmi.ToString(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        string? templateTft = FindTemplateTft();
        if (!string.IsNullOrEmpty(templateTft))
        {
            File.Copy(templateTft, Path.Combine(projectRootDir, "DWprj.tft"), overwrite: true);
            for (int i = 0; i < pageTitles.Count; i++)
                File.Copy(templateTft, Path.Combine(tftDir, $"{i:D2}_page.jpg.tft"), overwrite: true);
        }

        var csv = new StringBuilder();
        csv.AppendLine("PageId;PageTitle;Kind;Tag;VP_Hex;Rect;Details");
		foreach (var w in widgets)
        {
            string title = w.PageId < pageTitles.Count ? pageTitles[w.PageId] : "";
            string details = w.Kind switch
            {
                "DataVar" => $"Int={w.IntDigits}, Frac={w.FracDigits}, Font={w.FontSize}, Color={w.ColorHex}",
                "ArtisticVar" => $"Int={w.IntDigits}, Frac={w.FracDigits}, Lib={w.Channel}, Icon0={w.KeyCode}",
                "IconVar" => $"VMin={w.Min}, VMax={w.Max}, IconMin={w.IntDigits}, IconMax={w.FracDigits}, Lib={w.Channel}",
                "Curve" => $"Ch={w.Channel}, Buf=0x0310, Color={w.ColorHex}",
                "Slider" => $"VMin={w.Min}, VMax={w.Max}, Icon={w.KeyCode}, Lib={w.Channel}",
                "Dial" => $"VMin={w.Min}, VMax={w.Max}, A1={w.IntDigits}, A2={w.FracDigits}, Icon={w.KeyCode}, Lib={w.Channel}",
                "QrCode" => $"Px={w.Channel}",
                "Video" => $"IclId={(w.KeyCode > 0 ? w.KeyCode : 42)}, Loop={w.Channel}, Fps={(w.IntDigits > 0 ? w.IntDigits : 23)}",
                "RtcClock" => $"Font={w.FontSize}, Color={w.ColorHex}",
                "DataInput" => $"Int={w.IntDigits}, Frac={w.FracDigits}, KbPage={w.TargetPage}, Color={w.ColorHex}",
                "KbKey" => $"KeyCode=0x{w.KeyCode:X4}",
                "TouchPage" => $"-> Page {w.TargetPage}",
                "TouchKey" => $"SetVal={w.KeyCode}",
                "TouchInc" => $"{(w.IncUp ? "+" : "-")}{w.Step} [{w.Min}..{w.Max}]",
                _ => ""
            };
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0};{1};{2};{3};0x{4:X4};{5},{6},{7},{8};{9};{10}",
                w.PageId, title, w.Kind, w.TagName, w.Vp, w.X1, w.Y1, w.X2, w.Y2, details, w.ColorHex));
        }

        /*foreach (var w in widgets)
        {
            string title = w.PageId < pageTitles.Count ? pageTitles[w.PageId] : "";
            string details = w.Kind switch
            {
                "DataVar" => $"Int={w.IntDigits}, Frac={w.FracDigits}, Font={w.FontSize}, Color={w.ColorHex}",
                "ArtisticVar" => $"Int={w.IntDigits}, Frac={w.FracDigits}, Lib={w.Channel}, Icon0={w.KeyCode}",
                "IconVar" => $"VMin={w.Min}, VMax={w.Max}, IconMin={w.IntDigits}, IconMax={w.FracDigits}, Lib={w.Channel}",
                "Curve" => $"Ch={w.Channel}, Buf=0x0310, Color={w.ColorHex}",
                "Slider" => $"VMin={w.Min}, VMax={w.Max}, Icon={w.KeyCode}, Lib={w.Channel}",
                "Dial" => $"VMin={w.Min}, VMax={w.Max}, A1={w.IntDigits}, A2={w.FracDigits}, Icon={w.KeyCode}, Lib={w.Channel}",
                "QrCode" => $"Px={w.Channel}",
                "DataInput" => $"Int={w.IntDigits}, Frac={w.FracDigits}, KbPage={w.TargetPage}, Color={w.ColorHex}",
                "KbKey" => $"KeyCode=0x{w.KeyCode:X4}",
                "TouchPage" => $"-> Page {w.TargetPage}",
                "TouchKey" => $"SetVal={w.KeyCode}",
                "TouchInc" => $"{(w.IncUp ? "+" : "-")}{w.Step} [{w.Min}..{w.Max}]",
                _ => ""
            };
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0};{1};{2};{3};0x{4:X4};{5},{6},{7},{8};{9};{10}",
                w.PageId, title, w.Kind, w.TagName, w.Vp, w.X1, w.Y1, w.X2, w.Y2, details, w.ColorHex));
        }*/
        File.WriteAllText(Path.Combine(projectRootDir, "vp_binding_map.csv"), csv.ToString(), Encoding.UTF8);

        string? bridgeExe = FindTftBridgeExe();
        if (string.IsNullOrEmpty(bridgeExe))
        {
            Console.WriteLine("[WARN] DwinTftBridge.exe не найден — файлы TFT/*.tft остались пустыми шаблонами.");
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = bridgeExe,
                Arguments = $"\"{Path.GetFullPath(projectRootDir)}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc != null)
            {
                string outTxt = proc.StandardOutput.ReadToEnd().Trim();
                string errTxt = proc.StandardError.ReadToEnd().Trim();
                proc.WaitForExit(10000);
                if (!string.IsNullOrEmpty(outTxt)) Console.WriteLine(outTxt);
                if (!string.IsNullOrEmpty(errTxt)) Console.WriteLine($"[WARN] {errTxt}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Не удалось запустить DwinTftBridge: {ex.Message}");
        }
    }

    private static string? FindTftBridgeExe()
    {
        string[] relPaths =
        {
            Path.Combine(AppContext.BaseDirectory, "bridge", "DwinTftBridge.exe"), Path.Combine("bridge", "DwinTftBridge.exe"),
            Path.Combine("cli", "DwinTftBridge", "bin", "Release", "net48", "win-x86", "DwinTftBridge.exe"),
            Path.Combine("cli", "DwinTftBridge", "bin", "Debug", "net48", "win-x86", "DwinTftBridge.exe"),
            Path.Combine("cli", "DwinTftBridge", "bin", "Release", "net48", "DwinTftBridge.exe"),
            Path.Combine("cli", "DwinTftBridge", "bin", "Debug", "net48", "DwinTftBridge.exe")
        };

        foreach (var root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(root);
            while (dir != null)
            {
                foreach (var rel in relPaths)
                {
                    string candidate = Path.Combine(dir.FullName, rel);
                    if (File.Exists(candidate)) return candidate;
                }
                dir = dir.Parent;
            }
        }
        return null;
    }

    private static string? FindTemplateTft()
    {
        string[] relPaths =
        {
            Path.Combine(AppContext.BaseDirectory, "Templates", "DWprj.tft"), Path.Combine("Templates", "DWprj.tft"), Path.Combine("cli", "Duit.Cli", "Templates", "DWprj.tft"),
            Path.Combine("Templates", "DWprj.tft"),
            "DWprj.tft"
        };
        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(root);
            while (dir != null)
            {
                foreach (var rel in relPaths)
                {
                    string candidate = Path.Combine(dir.FullName, rel);
                    if (File.Exists(candidate)) return candidate;
                }
                dir = dir.Parent;
            }
        }
        return null;
    }
}