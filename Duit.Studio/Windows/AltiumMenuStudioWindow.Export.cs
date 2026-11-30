using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Avalonia.Media;

namespace Duit.Windows
{
    public sealed partial class AltiumMenuStudioWindow
    {
        private string? _lastExportLogPath;

        private async Task ExportCurrentToDgusProjectAsync()
        {
            _configService.Save(_navigator.Config);
            _navigator.ReloadConfig(_navigator.Config);
            _onSavedCallback();

            string root = FindRepoRoot();
                            string dwinKitExe = Path.Combine(AppContext.BaseDirectory, "DwinKit.exe"); string[] dllCands = {
                    Path.Combine(AppContext.BaseDirectory, "DwinKit.dll"),
                    Path.Combine(root, "cli", "DwinKit", "bin", "Release", "net10.0", "DwinKit.dll"),
                    Path.Combine(root, "cli", "DwinKit", "bin", "Debug", "net10.0", "DwinKit.dll")
                };
                string? dwinKitDll = dllCands.FirstOrDefault(File.Exists);
                if (!File.Exists(dwinKitExe) && string.IsNullOrEmpty(dwinKitDll))
                {
                    _lblStatusBanner.Text = StudioLoc.T("Ошибка: не найден DwinKit.dll", "Error: DwinKit.dll not found");
                    return;
                }

            string regsPath = Directory.EnumerateFiles(
                root, "registers.yaml", SearchOption.AllDirectories)
                .FirstOrDefault(p => !p.Contains("\\bin\\") && !p.Contains("\\obj\\"))
                ?? Path.Combine(root, "registers.yaml");

            string id = Guid.NewGuid().ToString("N");
            string tmpJson = Path.Combine(
                Path.GetTempPath(), string.Concat("duit_", id, ".json"));

            var opts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                Converters = { new JsonStringEnumConverter() }
            };
            await File.WriteAllTextAsync(tmpJson, JsonSerializer.Serialize(_navigator.Config, opts), Encoding.UTF8);

            string outSetDir = Path.Combine(root, "_DWIN_SET_export");
            string dgusDir = Path.Combine(root, "DGUS_Project");
            int w = Math.Clamp(_navigator.Config.ScreenWidth, 320, 1920);
            int h = Math.Clamp(_navigator.Config.ScreenHeight, 240, 1200);

            _lblStatusBanner.Foreground = SolidColorBrush.Parse("#38BDF8");
            _lblStatusBanner.Text = string.Format("Экспорт DGUS II ({0}x{1})...", w, h);

                        string themeName = UISeeker.ThemeManager.CurrentThemeName;
            string tmpThemeJson = Path.Combine(Path.GetTempPath(), string.Concat("duit_theme_", id, ".json"));
            var pal = UISeeker.ThemeManager.CurrentPalette;
            var palDto = new { Name = themeName, pal.WinBg, pal.HeaderBg, pal.HeaderBorder, pal.HeaderTitle, pal.ScreenBg, pal.ScreenBorder, pal.KeyBg, pal.KeyFg, pal.KeyBorder, pal.KeyActiveBg, pal.KeyActiveFg, pal.KeyAccentBg, pal.KeyAccentFg, pal.CardBg, pal.PrimaryInk, pal.SecondaryInk };
            await File.WriteAllTextAsync(tmpThemeJson, JsonSerializer.Serialize(palDto, opts), Encoding.UTF8);

            string cliArgs = File.Exists(dwinKitExe) ? string.Format("gen \"{0}\" \"{1}\" \"{2}\" {3} {4} --native --theme \"{5}\"", tmpJson, regsPath, outSetDir, w, h, tmpThemeJson) : string.Format("\"{0}\" gen \"{1}\" \"{2}\" \"{3}\" {4} {5} --native --theme \"{6}\"", dwinKitDll, tmpJson, regsPath, outSetDir, w, h, tmpThemeJson);

            var res = await Task.Run(() =>
            {
                try
                {
                    if (Directory.Exists(outSetDir)) Directory.Delete(outSetDir, true);
                    if (Directory.Exists(dgusDir)) Directory.Delete(dgusDir, true);

                    var psi = new ProcessStartInfo
                    {
                        FileName = File.Exists(dwinKitExe) ? dwinKitExe : "dotnet",
                        Arguments = cliArgs,
                        WorkingDirectory = root,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    if (proc == null) return (-1, "Не удалось запустить dotnet", "");
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(60000);
                    string fullLog = string.Concat(
                        "=== TIME: ", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), " ===\r\n",
                        "=== CMD: dotnet ", cliArgs, " ===\r\n\r\n",
                        "--- STDOUT ---\r\n", stdout,
                        "\r\n--- STDERR ---\r\n", stderr);
                    var lines = (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr)
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    return (proc.ExitCode, lines.LastOrDefault() ?? "", fullLog);
                }
                catch (Exception ex) { return (-1, ex.Message, ex.ToString()); }
            });

            try { if (File.Exists(tmpJson)) File.Delete(tmpJson); if (File.Exists(tmpThemeJson)) File.Delete(tmpThemeJson); } catch { }
            try { if (Directory.Exists(outSetDir)) Directory.Delete(outSetDir, true); } catch { }

            Directory.CreateDirectory(dgusDir);
            string logPath = Path.Combine(dgusDir, "export_log.txt");
            await File.WriteAllTextAsync(logPath, res.Item3, Encoding.UTF8);
            _lastExportLogPath = logPath;

            if (res.Item1 == 0 && Directory.Exists(dgusDir))
            {
                string imgDir = Path.Combine(dgusDir, "image");
                Directory.CreateDirectory(imgDir);
                foreach (var jpg in Directory.GetFiles(dgusDir, "*_page.jpg"))
                    File.Copy(jpg, Path.Combine(imgDir, Path.GetFileName(jpg)), true);

                var warnLines = res.Item3.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(l => l.Contains("[WARN]", StringComparison.OrdinalIgnoreCase) || l.Contains("error", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (warnLines.Count > 0)
                {
                    _lblStatusBanner.Foreground = SolidColorBrush.Parse("#FBBF24");
                    _lblStatusBanner.Text = string.Format("⚠ Готово (замечаний: {0}) — см. 📋 Лог", warnLines.Count);
                }
                else
                {
                    _lblStatusBanner.Foreground = SolidColorBrush.Parse("#22C55E");
                    _lblStatusBanner.Text = string.Concat("✔ Готово: ", dgusDir, "\\DWprj.hmi");
                }
                try { Process.Start(new ProcessStartInfo(dgusDir) { UseShellExecute = true }); } catch { }
            }
            else
            {
                _lblStatusBanner.Foreground = SolidColorBrush.Parse("#F87171");
                _lblStatusBanner.Text = string.Format("Ошибка ({0}): {1} — см. 📋 Лог", res.Item1, res.Item2);
            }
        }

        private void OpenExportLog()
        {
            string path = _lastExportLogPath ?? Path.Combine(FindRepoRoot(), "DGUS_Project", "export_log.txt");
            if (!File.Exists(path))
            {
                _lblStatusBanner.Text = "Лог экспорта пока не создан.";
                return;
            }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }

        private static string FindRepoRoot()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var d = new DirectoryInfo(start);
                while (d != null)
                {
                    if (File.Exists(Path.Combine(d.FullName, "registers.yaml")) || Directory.Exists(Path.Combine(d.FullName, "config")))
                        return d.FullName;
                    d = d.Parent;
                }
            }
            return Directory.GetCurrentDirectory();
        }
    }
}