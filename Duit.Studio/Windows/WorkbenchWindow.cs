using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Duit;
using UISeeker;

namespace Duit.Windows
{
    public sealed class WorkbenchWindow : Window
    {
        private readonly MainWindow _deviceWin;
        private readonly ComboBox _cbProfiles = new() { Width = 220 };
        private readonly ComboBox _cbDeviceTheme = new() { Width = 155 };
        private readonly ComboBox _cbWorkbenchTheme = new() { Width = 155 };
        private readonly ComboBox _cbDwinPort = new() { Width = 88, FontSize = 11.5 };
        private readonly Button _btnDwinMirror = new() { Content = StudioLoc.T("📺 Зеркало DWIN: ВЫКЛ", "📺 DWIN Mirror: OFF"), FontSize = 11.5, Padding = new Avalonia.Thickness(10, 4) };
        private Menu? _topMenuRef;
        private bool _isSyncingThemes;
        private readonly TextBlock _statusText = new() { FontSize = 12, Foreground = SolidColorBrush.Parse("#38BDF8"), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBox _logBox = new() { IsReadOnly = true, AcceptsReturn = true, FontFamily = "Consolas", FontSize = 11.5, Background = SolidColorBrush.Parse("#0B1120"), Foreground = SolidColorBrush.Parse("#E2E8F0"), TextWrapping = TextWrapping.Wrap };

        public WorkbenchWindow(MainWindow deviceWin)
        {
            _deviceWin = deviceWin;
            Title = StudioLoc.T("DUIt Workbench — Инженерная студия проектирования и отладки HMI", "DUItDGUSc — Studio & DWIN DGUS II Converter");
            Width = 1280;
            Height = 780;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = SolidColorBrush.Parse("#0F172A");

            var root = new DockPanel();
            var topMenu = BuildTopMenu();
            _topMenuRef = topMenu;
            DockPanel.SetDock(topMenu, Dock.Top);
            root.Children.Add(topMenu);

            var themeStrip = BuildThemeStrip();
            DockPanel.SetDock(themeStrip, Dock.Top);
            root.Children.Add(themeStrip);

            var statusBar = new Border
            {
                Background = SolidColorBrush.Parse("#1E293B"),
                BorderBrush = SolidColorBrush.Parse("#334155"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(12, 5),
                Child = _statusText
            };
            DockPanel.SetDock(statusBar, Dock.Bottom);
            root.Children.Add(statusBar);

            var tabs = new TabControl { Margin = new Thickness(6), FontSize = 13 };
            
            tabs.Items.Add(new TabItem { FontSize = 13, MinHeight = 30, Header = StudioLoc.T("📐 Конструктор меню и граф", "📐 Menu & Layout Designer"), Content = BuildEmbeddedCadTab() });

            var dwinPorts = UISeeker.Services.DwinSerialMirrorService.GetAvailablePorts();
            _cbDwinPort.ItemsSource = dwinPorts;
            int idx15 = Array.IndexOf(dwinPorts, "COM15");
            _cbDwinPort.SelectedIndex = idx15 >= 0 ? idx15 : 0;
            _btnDwinMirror.Click += (_, _) =>
            {
                if (MainWindow.DwinMirror.IsConnected)
                {
                    MainWindow.DwinMirror.Disconnect();
                    _btnDwinMirror.Content = StudioLoc.T("📺 Зеркало DWIN: ВЫКЛ", "📺 DWIN Mirror: OFF");
                    _btnDwinMirror.ClearValue(Button.BackgroundProperty);
                    _btnDwinMirror.ClearValue(Button.ForegroundProperty);
                    return;
                }
                string port = _cbDwinPort.SelectedItem?.ToString() ?? "COM15";
                if (MainWindow.DwinMirror.Connect(port, 115200))
                {
                    _btnDwinMirror.Content = $"📺 DWIN: {port} (ВКЛ)";
                    _btnDwinMirror.Background = Avalonia.Media.SolidColorBrush.Parse("#15803D");
                    _btnDwinMirror.Foreground = Avalonia.Media.Brushes.White;
                    _deviceWin.SyncCurrentScreenToDwin();
                }
                else
                {
                    _btnDwinMirror.Content = $"⚠ Ошибка {port}";
                }
            };
            var dwinBar = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6, Margin = new Avalonia.Thickness(10, 4, 10, 2) };
            dwinBar.Children.Add(new TextBlock { Text = StudioLoc.T("Физический дисплей DWIN (RS-485):", "Physical DWIN Display (RS-485):"), FontSize = 11.5, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            dwinBar.Children.Add(_cbDwinPort);
            dwinBar.Children.Add(_btnDwinMirror);
            var btnLang = new Button { Content = StudioLoc.IsEn ? "🌐 EN / RU" : "🌐 RU / EN", FontSize = 11.5, Padding = new Avalonia.Thickness(10, 4), Margin = new Avalonia.Thickness(12, 0, 0, 0) };
            btnLang.Click += (_, _) =>
            {
                StudioLoc.Toggle();
                string demoFile = StudioLoc.IsEn ? "dwin_dmg10600k070_1024x600_en.json" : "dwin_dmg10600k070_1024x600.json";
                string demoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "config", demoFile);
                if (System.IO.File.Exists(demoPath))
                {
                    var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    opts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
                    var cfg = System.Text.Json.JsonSerializer.Deserialize<AppUiConfiguration>(System.IO.File.ReadAllText(demoPath), opts)!;
                    _deviceWin.ConfigService.Save(cfg);
                    _deviceWin.Navigator.ReloadConfig(cfg);
                    _deviceWin.RefreshDisplayFromWorkbench();
                }
                var nextWin = new WorkbenchWindow(_deviceWin);
                nextWin.Show();
                Close();
            };
            dwinBar.Children.Add(btnLang);
            DockPanel.SetDock(dwinBar, Dock.Top);
            root.Children.Add(dwinBar);

            root.Children.Add(tabs);
            Content = root;

            ReloadProfilesList();
            ReloadThemeSelectors();
            ApplyWorkbenchTheme(ThemeManager.LoadSavedWorkbenchThemeName());
            SetStatus("Готово к работе. Экран прибора открыт в соседнем окне (F11 — полный экран на макете).");
        }

        private Menu BuildTopMenu()
        {
            var menu = new Menu { Background = SolidColorBrush.Parse("#1E293B"), Foreground = Brushes.White };

            var mFile = new MenuItem { Header = StudioLoc.T("_Файл", "_File") };
            var miOpen = new MenuItem { Header = StudioLoc.T("Открыть профиль меню (JSON)...", "Open Menu Profile (JSON)...") };
            miOpen.Click += async (_, _) => await OpenJsonProfileAsync();
            var miSaveAs = new MenuItem { Header = StudioLoc.T("Сохранить профиль как (JSON)...", "Save Profile As (JSON)...") };
            miSaveAs.Click += async (_, _) => await SaveJsonProfileAsAsync();
            var miSaveCur = new MenuItem { Header = StudioLoc.T("Сохранить текущий ui_layout.json", "Save Current ui_layout.json") };
            miSaveCur.Click += (_, _) => { _deviceWin.ConfigService.Save(_deviceWin.Navigator.Config); _deviceWin.RefreshDisplayFromWorkbench(); SetStatus("Сохранено в ui_layout.json"); };
            var miFilesInfo = new MenuItem { Header = StudioLoc.T("📂 Где хранятся файлы настроек проекта...", "📂 Where Project Files Are Stored...") }; miFilesInfo.Click += (_, _) => ShowProjectFilesMap(); var miExit = new MenuItem { Header = StudioLoc.T("Выход", "Exit") };
            miExit.Click += (_, _) => Close();
            mFile.Items.Add(miOpen); mFile.Items.Add(miSaveAs); mFile.Items.Add(miSaveCur); mFile.Items.Add(miFilesInfo); mFile.Items.Add(new Separator()); mFile.Items.Add(miExit);

            var mDesign = new MenuItem { Header = StudioLoc.T("_Конструктор", "_Designer") };
            var miCad = new MenuItem { Header = StudioLoc.T("Открыть CAD-редактор меню и граф...", "Open Menu & Graph Editor...") };
            miCad.Click += (_, _) => _deviceWin.OpenCadMenuStudioFromWorkbench();
            mDesign.Items.Add(miCad);

            var mHw = new MenuItem { Header = StudioLoc.T("_Оборудование", "_Hardware") };
            var miFpStudio = new MenuItem { Header = "Конфигуратор панели I2C / PCA9535..." };
            var miInputMode = new MenuItem { Header = "Переключить режим ввода (Гибрид / Только пульт)" };
            var miTheme = new MenuItem { Header = StudioLoc.T("Сменить тему оформления экрана прибора", "Cycle Device Screen Theme") };
            miTheme.Click += (_, _) => { _deviceWin.CycleThemeFromWorkbench(); SetStatus($"Тема: {ThemeManager.CurrentSkin}"); };
            var miFullscreen = new MenuItem { Header = StudioLoc.T("Развернуть экран прибора во весь экран [F11]", "Toggle Device Fullscreen [F11]") };
            miFullscreen.Click += (_, _) => { _deviceWin.Show(); _deviceWin.Activate(); _deviceWin.ToggleFullscreenMode(); };
            mHw.Items.Add(miTheme); mHw.Items.Add(miFullscreen);

            var mExport = new MenuItem { Header = StudioLoc.T("_Экспорт", "_Export") };
            var miDwin = new MenuItem { Header = StudioLoc.T("Собрать прошивку DWIN_SET + DGUS_Project (1024×600)", "Build DWIN_SET + DGUS_Project (1024×600)") };
            miDwin.Click += async (_, _) => await RunScriptAsync("scripts/export-dwin.ps1", "-Width 1024 -Height 600");
            var miRegsH = new MenuItem { Header = "Сгенерировать C-заголовок регистров (duit_regs.h)" };
            mExport.Items.Add(miDwin);

            var mHelp = new MenuItem { Header = StudioLoc.T("_Справка", "_Help") };
            var miGuide = new MenuItem { Header = StudioLoc.T("Руководство пользователя DUIt...", "DUItDGUSc User Guide...") };
            miGuide.Click += (_, _) => new UserGuideWindow().Show();
            mHelp.Items.Add(miGuide);

            menu.Items.Add(mFile); menu.Items.Add(mDesign); menu.Items.Add(mHw); menu.Items.Add(mExport); menu.Items.Add(mHelp);
            return menu;
        }
        private Control BuildEmbeddedCadTab()
        {
            var cadWin = new AltiumMenuStudioWindow(_deviceWin.ConfigService, _deviceWin.Navigator, () => _deviceWin.RefreshDisplayFromWorkbench());
            return cadWin.DetachWorkspaceRoot();
        }

        private Control BuildDesignerHubTab()
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("380,12,*"), Margin = new Thickness(8) };
            var leftPanel = new StackPanel { Spacing = 10 };

            var cardProfile = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12) };
            var spProf = new StackPanel { Spacing = 8 };
            spProf.Children.Add(new TextBlock { Text = "1. АКТИВНЫЙ ПРОФИЛЬ ЭКРАНОВ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#38BDF8") });
            var profRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            profRow.Children.Add(_cbProfiles);
            var btnLoadProf = new Button { Content = "Применить", Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White, Padding = new Thickness(10, 5) };
            btnLoadProf.Click += (_, _) => ApplySelectedProfile();
            profRow.Children.Add(btnLoadProf);
            spProf.Children.Add(profRow);
            cardProfile.Child = spProf;
            leftPanel.Children.Add(cardProfile);

            var cardTools = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12) };
            var spTools = new StackPanel { Spacing = 8 };
            spTools.Children.Add(new TextBlock { Text = "2. ВИЗУАЛЬНЫЕ РЕДАКТОРЫ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#38BDF8") });

            var btnCad = new Button { Content = "📐 Открыть CAD-редактор меню и граф переходов", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 9), Background = SolidColorBrush.Parse("#0F766E"), Foreground = Brushes.White, FontWeight = FontWeight.SemiBold };
            btnCad.Click += (_, _) => _deviceWin.OpenCadMenuStudioFromWorkbench();


            var btnShowDev = new Button { Content = "🖥 Показать / активировать окно экрана прибора", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 8), Background = SolidColorBrush.Parse("#334155"), Foreground = Brushes.White };
            btnShowDev.Click += (_, _) => { _deviceWin.Show(); _deviceWin.Activate(); };

            spTools.Children.Add(btnCad);
            spTools.Children.Add(btnShowDev);
            cardTools.Child = spTools;
            leftPanel.Children.Add(cardTools);

            var cardExport = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12) };
            var spExp = new StackPanel { Spacing = 8 };
            spExp.Children.Add(new TextBlock { Text = "3. СБОРКА ПРОШИВОК И КОДОГЕНЕРАЦИЯ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#38BDF8") });

            var btnExpDwin = new Button { Content = "⚡ Экспорт DWIN_SET + DGUS_Project (1024×600)", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 8), Background = SolidColorBrush.Parse("#15803D"), Foreground = Brushes.White, FontWeight = FontWeight.SemiBold };
            btnExpDwin.Click += async (_, _) => await RunScriptAsync("scripts/export-dwin.ps1", "-Width 1024 -Height 600");

            var btnExpRegs = new Button { Content = "📄 Сгенерировать C-заголовок RTOS (duit_regs.h)", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 8), Background = SolidColorBrush.Parse("#334155"), Foreground = Brushes.White };

            spExp.Children.Add(btnExpDwin);
            spExp.Children.Add(btnExpRegs);
            cardExport.Child = spExp;
            leftPanel.Children.Add(cardExport);

            grid.Children.Add(leftPanel);

            var rightCard = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10) };
            var rightDock = new DockPanel();
            var logHdr = new TextBlock { Text = "ЖУРНАЛ ОПЕРАЦИЙ И ЭКСПОРТА", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#94A3B8"), Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(logHdr, Dock.Top);
            rightDock.Children.Add(logHdr);
            rightDock.Children.Add(_logBox);
            rightCard.Child = rightDock;
            Grid.SetColumn(rightCard, 2);
            grid.Children.Add(rightCard);

            return grid;
        }

        private Control BuildI2cTab()
        {
            var dock = new DockPanel { Margin = new Thickness(6) };
            var topBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 0, 0, 8) };
            var btnFullFp = new Button
            {
                Content = "🎛 Открыть полный конфигуратор PCA9535, привязки кнопок и карту для программистов",
                Background = SolidColorBrush.Parse("#6D28D9"),
                Foreground = Brushes.White,
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(12, 6)
            };
            topBar.Children.Add(btnFullFp);
            DockPanel.SetDock(topBar, Dock.Top);
            dock.Children.Add(topBar);
            return new Border();
            return dock;
        }
        private void ReloadProfilesList()
        {
            string profDir = Path.Combine(AppContext.BaseDirectory, "profiles");
            Directory.CreateDirectory(profDir);
            var files = Directory.GetFiles(profDir, "*.json").Select(Path.GetFileNameWithoutExtension).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            files.Insert(0, "ui_layout.json");
            _cbProfiles.ItemsSource = files;
            _cbProfiles.SelectedIndex = 0;
        }

        private void ApplySelectedProfile()
        {
            if (_cbProfiles.SelectedIndex <= 0 || _cbProfiles.SelectedItem is not string name)
            {
                _deviceWin.RefreshDisplayFromWorkbench();
                SetStatus("Обновлён активный профиль ui_layout.json");
                return;
            }
            string path = Path.Combine(AppContext.BaseDirectory, "profiles", name + ".json");
            if (!File.Exists(path)) return;
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
            var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(path), opts);
            if (cfg != null && cfg.Nodes.Count > 0)
            {
                _deviceWin.ConfigService.Save(cfg);
                _deviceWin.Navigator.ReloadConfig(cfg);
                _deviceWin.RefreshDisplayFromWorkbench();
                SetStatus($"Загружен профиль: {name}");
            }
        }

        private async Task OpenJsonProfileAsync()
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Открыть JSON-профиль меню", AllowMultiple = false, FileTypeFilter = new[] { new FilePickerFileType("JSON UI") { Patterns = new[] { "*.json" } } } });
            if (files.Count == 0) return;
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
            var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(await File.ReadAllTextAsync(files.First().Path.LocalPath), opts);
            if (cfg != null && cfg.Nodes.Count > 0)
            {
                _deviceWin.ConfigService.Save(cfg);
                _deviceWin.Navigator.ReloadConfig(cfg);
                _deviceWin.RefreshDisplayFromWorkbench();
                SetStatus($"Загружен файл: {files.First().Name}");
            }
        }

        private async Task SaveJsonProfileAsAsync()
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Сохранить профиль меню как...", DefaultExtension = "json", SuggestedFileName = "duit_menu.json", FileTypeChoices = new[] { new FilePickerFileType("JSON UI") { Patterns = new[] { "*.json" } } } });
            if (file == null) return;
            var opts = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };
            await File.WriteAllTextAsync(file.Path.LocalPath, JsonSerializer.Serialize(_deviceWin.Navigator.Config, opts));
            SetStatus($"Сохранено в: {file.Path.LocalPath}");
        }

        private static string FindRepoRoot()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var d = new DirectoryInfo(start);
                while (d != null)
                {
                    if (Directory.Exists(Path.Combine(d.FullName, "scripts"))) return d.FullName;
                    d = d.Parent;
                }
            }
            return Directory.GetCurrentDirectory();
        }

        private async Task RunScriptAsync(string relScript, string scriptArgs)
        {
            string root = FindRepoRoot();
            string scriptPath = Path.Combine(root, relScript);
            if (!File.Exists(scriptPath)) { SetStatus($"Не найден скрипт: {scriptPath}"); return; }
            SetStatus($"Выполняется {relScript}...");
            _logBox.Text = $"> pwsh -File {relScript} {scriptArgs}\r\n";

            var res = await Task.Run(() =>
            {
                var psi = new ProcessStartInfo { FileName = "pwsh", Arguments = $"-NoProfile -File \"{scriptPath}\" {scriptArgs}", WorkingDirectory = root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, CreateNoWindow = true };
                using var p = Process.Start(psi);
                if (p == null) return (-1, "Не удалось запустить pwsh");
                string outStr = p.StandardOutput.ReadToEnd();
                string errStr = p.StandardError.ReadToEnd();
                p.WaitForExit(60000);
                return (p.ExitCode, outStr + (string.IsNullOrWhiteSpace(errStr) ? "" : "\r\nERR:\r\n" + errStr));
            });

            _logBox.Text += res.Item2;
            SetStatus(res.Item1 == 0 ? $"✔ Выполнено: {relScript}" : $"⚠ Код завершения {res.Item1}");
        }


                private Control BuildThemeStrip()
        {
            var bar = new Border
            {
                Background = SolidColorBrush.Parse("#18202C"),
                BorderBrush = SolidColorBrush.Parse("#2E3A4D"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 4)
            };
            var row = new WrapPanel { Orientation = Orientation.Horizontal };

            row.Children.Add(new TextBlock { Text = StudioLoc.T("Профиль: ", "Profile: "), Foreground = SolidColorBrush.Parse("#CBD5E1"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            _cbProfiles.Width = 175;
            _cbProfiles.FontSize = 12;
            row.Children.Add(_cbProfiles);

            var btnLoad = new Button { Content = StudioLoc.T("Загрузить", "Load"), Background = SolidColorBrush.Parse("#263241"), BorderBrush = SolidColorBrush.Parse("#3B495E"), BorderThickness = new Thickness(1), Foreground = Brushes.White, Margin = new Thickness(5, 0, 14, 0), Padding = new Thickness(9, 3), FontSize = 12 };
            btnLoad.Click += (_, _) => ApplySelectedProfile();
            row.Children.Add(btnLoad);

            row.Children.Add(new TextBlock { Text = StudioLoc.T("Прибор: ", "Device: "), Foreground = SolidColorBrush.Parse("#CBD5E1"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            _cbDeviceTheme.Width = 135;
            _cbDeviceTheme.FontSize = 12;
            _cbDeviceTheme.SelectionChanged += (_, _) =>
            {
                if (_isSyncingThemes || _cbDeviceTheme.SelectedItem is not string nm) return;
                _deviceWin.ApplyDeviceTheme(nm);
                SetStatus($"Тема экрана прибора: {nm}");
            };
            row.Children.Add(_cbDeviceTheme);

            row.Children.Add(new TextBlock { Text = StudioLoc.T("  Студия: ", "  Studio: "), Foreground = SolidColorBrush.Parse("#CBD5E1"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            _cbWorkbenchTheme.Width = 135;
            _cbWorkbenchTheme.FontSize = 12;
            _cbWorkbenchTheme.SelectionChanged += (_, _) =>
            {
                if (_isSyncingThemes || _cbWorkbenchTheme.SelectedItem is not string nm) return;
                ApplyWorkbenchTheme(nm);
                SetStatus($"Тема студии ПК: {nm}");
            };
            row.Children.Add(_cbWorkbenchTheme);

            var btnThemeEd = new Button { Content = StudioLoc.T("🎨 Темы...", "🎨 Themes..."), Margin = new Thickness(8, 0, 12, 0), Padding = new Thickness(8, 3), Background = SolidColorBrush.Parse("#263241"), BorderBrush = SolidColorBrush.Parse("#3B495E"), BorderThickness = new Thickness(1), Foreground = Brushes.White, FontSize = 12 };
            btnThemeEd.Click += (_, _) => _deviceWin.OpenThemeEditorFromWorkbench(wbNm => { ApplyWorkbenchTheme(wbNm); ReloadThemeSelectors(); }, ReloadThemeSelectors);
            row.Children.Add(btnThemeEd);

            var btnFiles = new Button { Content = StudioLoc.T("📂 Файлы", "📂 Files"), Background = SolidColorBrush.Parse("#263241"), BorderBrush = SolidColorBrush.Parse("#3B495E"), BorderThickness = new Thickness(1), Foreground = Brushes.White, Padding = new Thickness(8, 3), FontSize = 12 };
            btnFiles.Click += (_, _) => ShowProjectFilesMap();
            row.Children.Add(btnFiles);

            bar.Child = row;
            return bar;
        }

        private void ShowProjectFilesMap()
        {
            string root = FindRepoRoot();
            string msg =
                $"1. Активный макет экранов (JSON):\n   {_deviceWin.ConfigService.ActiveFilePath}\n\n" +
                $"2. Библиотека профилей меню:\n   {Path.Combine(AppContext.BaseDirectory, "profiles")}\n\n" +
                $"3. Исходники экранов YAML и карта регистров:\n   {Path.Combine(root, "screens")}\n   {Path.Combine(root, "registers.yaml")}\n\n" +
                $"5. Настройки среды (Modbus, пользовательские темы):\n   {Path.Combine(AppContext.BaseDirectory, "config")}";

            var dlg = new Window
            {
                Title = "DUIt — Карта файлов настроек проекта",
                Width = 680,
                Height = 420,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark,
                Background = SolidColorBrush.Parse("#0F172A"),
                Content = new StackPanel
                {
                    Margin = new Thickness(16),
                    Spacing = 12,
                    Children =
                    {
                        new TextBlock { Text = "Где хранятся все настройки и исходники DUIt:", FontWeight = FontWeight.Bold, FontSize = 14, Foreground = SolidColorBrush.Parse("#38BDF8") },
                        new TextBox { Text = msg, IsReadOnly = true, FontFamily = "Consolas", FontSize = 12, Height = 290, Background = SolidColorBrush.Parse("#1E293B"), Foreground = Brushes.White }
                    }
                }
            };
            dlg.ShowDialog(this);
        }

        private void ReloadThemeSelectors()
        {
            _isSyncingThemes = true;
            var all = ThemeManager.GetAllThemeNames();
            _cbDeviceTheme.ItemsSource = all;
            _cbDeviceTheme.SelectedItem = all.FirstOrDefault(x => x.Equals(ThemeManager.CurrentThemeName, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault();
            _cbWorkbenchTheme.ItemsSource = all;
            _cbWorkbenchTheme.SelectedItem = all.FirstOrDefault(x => x.Equals(ThemeManager.WorkbenchThemeName, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault();
            _isSyncingThemes = false;
        }

        private void ApplyWorkbenchTheme(string name)
        {
            ThemeManager.ApplyToWorkbench(name, this);
            var p = ThemeManager.GetPalette(name);
            if (_topMenuRef != null)
            {
                _topMenuRef.Background = SolidColorBrush.Parse(p.HeaderBg);
                _topMenuRef.Foreground = SolidColorBrush.Parse(p.HeaderTitle);
            }
            foreach (var v in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this))
            {
                if (v is Border b && b.Background is SolidColorBrush bg)
                {
                    uint c = bg.Color.ToUInt32() & 0x00FFFFFF;
                    if (c is 0x1E293B or 0x162032 or 0x1A1F26 or 0xF8FAFC or 0xFFFFFF or 0x6D857A)
                        b.Background = SolidColorBrush.Parse(p.CardBg);
                }
                else if (v is TextBlock tb && tb.Parent is not Button && tb.Foreground is SolidColorBrush fg)
                {
                    uint fc = fg.Color.ToUInt32() & 0x00FFFFFF;
                    if (fc is 0xFFFFFF or 0x0F172A or 0x111916 or 0x000000 or 0xE2E8F0)
                        tb.Foreground = SolidColorBrush.Parse(p.PrimaryInk);
                    else if (fc is 0x38BDF8 or 0x0A4B8F or 0xD900D9)
                        tb.Foreground = SolidColorBrush.Parse(p.SecondaryInk);
                }
            }
            ReloadThemeSelectors();
        }

        private void SetStatus(string msg) => _statusText.Text = $"[{DateTime.Now:HH:mm:ss}] {msg}";
    }
}
