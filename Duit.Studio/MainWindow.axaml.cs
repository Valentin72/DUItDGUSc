using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Duit;
using Duit.Widgets;

namespace UISeeker
{
    public partial class MainWindow : Window
    {
        private readonly SwitchableDeviceTransport _transport = new();
        private readonly InstrumentState _state;
        private readonly ConfigService _configService;
        private readonly MenuNavigator _navigator;
        //private readonly FrontPanelService _frontPanel = new();
        private readonly FrontPanelService _frontPanel = new(Path.Combine(AppContext.BaseDirectory, "config", "front_panel.json"));
		private readonly List<IInstrumentWidget> _activeWidgets = new();
        private readonly Dictionary<SoftKeyId, Button> _keyButtons = new();
        private readonly DispatcherTimer _timer;
        private bool _isDesignMode;
        private SoftKeyId? _lastPressedSoftKey;
        private readonly CommandRegistry _commands;

        private readonly InputRouter _inputRouter = new();
        private readonly LedRuleEvaluator _ledEvaluator = new();
        //private readonly string _fpConfigV2Path = Path.Combine(AppContext.BaseDirectory, "frontpanel.json");
        private readonly string _fpConfigV2Path = Path.Combine(AppContext.BaseDirectory, "config", "frontpanel.json");
		private FrontPanelConfigV2 _fpConfigV2 = new();
        private PanelProfile _activePanelProfile = PanelProfiles.Default;

        public InputRouter Router => _inputRouter;

        private static readonly System.Text.RegularExpressions.Regex HeaderVarRegex =
            new(@"\{([A-Za-z0-9_]+)(?::([^}]+))?\}", System.Text.RegularExpressions.RegexOptions.Compiled);

        public MainWindow()
        {
            ThemeManager.ApplyToDevice(ThemeManager.LoadSavedDeviceThemeName(), this);
            InitializeComponent();
            BtnTheme.Content = Icons.Label(Icons.Theme, $"ТЕМА: {ThemeManager.CurrentSkin}", 13, ThemeManager.CurrentPalette.PrimaryInk);
            BtnToggleEditor.Content = Icons.Label(Icons.Gear, "КОНСТРУКТОР [F12]", 13, "#0F766E");
            BtnHwStrip.Content = Icons.Label(Icons.Remote, "ПУЛЬТ", 13, "#B45309");
            BtnEngMenu.Content = Icons.Label(Icons.Wrench, "РЕГИСТРЫ", 13, "#B91C1C");
            BtnHelpMain.Content = Icons.Label(Icons.Help, "СПРАВКА", 13, "#15803D");
            BtnIoPanel.Content = Icons.Label(Icons.Sliders, "ПАНЕЛЬ I2C", 13, "#6D28D9");
            WidgetRegistry.RegisterDefaults();
            BindSoftKeyButtons();
            InitDwinMirrorControls();

            _transport.Start();
            _state = new InstrumentState(_transport);
            var mbProf = ModbusProfileStore.Load();
            if (mbProf.AutoConnect && mbProf.Mode != "Emulator")
                _transport.UseModbus(mbProf.Mode == "ModbusRTU" ? ModbusLinkMode.Rtu : ModbusLinkMode.Tcp, mbProf.Endpoint, mbProf.SlaveId, mbProf.SwapFloatWords, _state);

            _configService = new ConfigService("ui_layout.json");
            _commands = new CommandRegistry(_state);
            _commands.Register("ToggleTheme", "Тема APPA/DARK", _ => OnToggleThemeClick(null, null));
            _navigator = new MenuNavigator(_configService.CurrentConfig, _commands);

            _inputRouter.DefaultAction += act =>
            {
                if (act is "EncoderCW" or "ENC+") SendHardwareEncoder(1);
                else if (act is "EncoderCCW" or "ENC-") SendHardwareEncoder(-1);
                else if (act == "EncoderPress") SendHardwareEncoder(0, true);
                else DispatchMappedHardwareAction(act);
            };
            _inputRouter.DefaultEncoder += delta => SendHardwareEncoder(delta);
            _inputRouter.ModeChanged += mode =>
            {
                bool hybrid = mode == InputMode.Hybrid;
                ScreenHostGrid.IsHitTestVisible = hybrid;
                BtnInputMode.Content = hybrid ? "ВВОД: ГИБРИД" : "ВВОД: ТОЛЬКО ПУЛЬТ";
            };

            _fpConfigV2 = FrontPanelConfigStore.LoadOrMigrate(_fpConfigV2Path, Path.Combine(AppContext.BaseDirectory, "front_panel.json"));
            _activePanelProfile = PanelProfiles.LoadOrDefault(_fpConfigV2.ActiveProfileId);
            SyncFrontPanelBindingsFromV2();

            _configService.OnConfigReloaded += cfg => _navigator.ReloadConfig(cfg);
            _navigator.NodeChanged += _ => RenderCurrentNode();
            _navigator.ConfirmRequested += HandleConfirmRequest;

            _state.StateChanged += RefreshSoftKeyStates;
            InitHardwareStrip();
			InitProfilesSelector(); //

            _frontPanel.MappedActionTriggered += act => Dispatcher.UIThread.Post(() => _inputRouter.DispatchAction(act));
            if (_frontPanel.Config.AutoConnect) _ = _frontPanel.ConnectAsync();

            RenderCurrentNode();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            _timer.Tick += OnTelemetryTick;
            _timer.Start();
        }
		        private void InitProfilesSelector()
        {
            string profDir = Path.Combine(AppContext.BaseDirectory, "profiles");
            Directory.CreateDirectory(profDir);

            void ReloadList()
            {
                var files = Directory.GetFiles(profDir, "*.json")
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToList();
                files.Insert(0, "Активный (config)");
                CbProfiles.ItemsSource = files;
                CbProfiles.SelectedIndex = 0;
            }

            ReloadList();
            CbProfiles.DropDownOpened += (_, _) => ReloadList();
            CbProfiles.SelectionChanged += (_, _) =>
            {
                if (CbProfiles.SelectedIndex <= 0 || CbProfiles.SelectedItem is not string name) return;
                string path = Path.Combine(profDir, name + ".json");
                if (!File.Exists(path)) return;
                try
                {
                    var opts = new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
                    };
                    var cfg = System.Text.Json.JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(path), opts);
                    if (cfg != null && cfg.Nodes.Count > 0)
                    {
                        _configService.Save(cfg);
                        _navigator.ReloadConfig(cfg);
                        RenderCurrentNode();
                    }
                }
                catch { }
            };
        }

		private void SyncFrontPanelBindingsFromV2(bool reconnectNow = false)
        {
            var effective = _activePanelProfile.BuildInputMap();
            var custom = _fpConfigV2.GetOrCreateProfileSet(_activePanelProfile.Id).KeyBindings;
            foreach (var kv in custom)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) effective.Remove(kv.Key);
                else effective[kv.Key] = kv.Value;
            }
            _frontPanel.Config.InputMap.Clear();
            foreach (var kv in effective)
                _frontPanel.Config.InputMap[kv.Key] = kv.Value;

            _frontPanel.Config.PortOrDevice = _fpConfigV2.PortOrDevice;
            _frontPanel.Config.TransportType = _fpConfigV2.TransportType;
            _frontPanel.Config.AutoConnect = _fpConfigV2.AutoConnect;
            _frontPanel.SaveConfig();

            if (reconnectNow && _fpConfigV2.AutoConnect && _fpConfigV2.TransportType != "Virtual")
                _ = _frontPanel.ConnectAsync();
        }

        private async System.Threading.Tasks.Task UpdateHardwareLedsAsync(BareMetalTelemetry data)
        {
            if (!_frontPanel.IsConnected || _frontPanel.IsManualTestMode) return;
            var rules = _fpConfigV2.GetOrCreateProfileSet(_activePanelProfile.Id).LedRules;
            var states = _ledEvaluator.Evaluate(rules, tag => _state.GetTag(tag, 0.0, data));

            bool changed = false;
            for (int i = 0; i < _frontPanel.BiLeds.Length; i++)
            {
                var st = states.TryGetValue(i, out var s) ? s : LedState.Off;
                var target = st is LedState.Red or LedState.BlinkRed ? BiLedColor.Red
                           : (st is LedState.Green or LedState.BlinkGreen or LedState.Yellow ? BiLedColor.Green : BiLedColor.Off);
                if (_frontPanel.BiLeds[i] != target)
                {
                    _frontPanel.BiLeds[i] = target;
                    changed = true;
                }
            }
            if (changed) await _frontPanel.FlushAllOutputsAsync();
        }


        private void OnTelemetryTick(object? sender, EventArgs e)
        {
            TxtClock.Text = DateTime.Now.ToString("HH:mm:ss");
            TxtScreenClock.Text = $"Дата: {DateTime.Now:dd.MM.yyyy}  Время: {DateTime.Now:HH:mm}";
            TxtScreenNodeTitle.Text = _navigator.CurrentNode.Title.Replace("\\n", " ").Replace("\n", " ");

            var data = _transport.LatestTelemetry;
            string? tpl = _navigator.Config.HeaderStatusTemplate;

            if (string.IsNullOrWhiteSpace(tpl))
            {
                ScreenStatusBar.IsVisible = false;
            }
            else
            {
                ScreenStatusBar.IsVisible = true;
                TxtHeaderVars.Text = HeaderVarRegex.Replace(tpl, m =>
                {
                    string tag = m.Groups[1].Value;
                    string fmt = m.Groups[2].Success ? m.Groups[2].Value : "F1";
                    double fallback = tag.Equals("RefVoltageUout", StringComparison.OrdinalIgnoreCase) ? data.RefVoltageUout : 0.0;
                    double val = _state.GetTag(tag, fallback, data);
                    return val.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
                });
            }

            if (!_transport.IsConnected) return;
            bool wasDisch = _state.GetTag("CapDischargeActive", 0) > 0.5;
            bool nowDisch = _state.IsDischarging;
            foreach (var w in _activeWidgets) w.UpdateTelemetry(data);
            if (wasDisch != nowDisch) RefreshSoftKeyStates();
            ThemeManager.ApplyToTree(ScreenHostGrid);
			_ = UpdateHardwareLedsAsync(data);

        }

        private void OnWindowKeyDown(object? sender, KeyEventArgs e)
        {
            if (_isDesignMode && e.Key != Key.F12) return;
            if (_inputRouter.HasModal) return;
            ProcessKey(e.Key);
        }

        private void OnToggleInputModeClick(object? sender, RoutedEventArgs? e) => _inputRouter.ToggleMode();

        private void OnToggleThemeClick(object? s, RoutedEventArgs? e)
        {
            ThemeManager.Toggle();
            BtnTheme.Content = Icons.Label(Icons.Theme, $"ТЕМА: {ThemeManager.CurrentSkin}", 13, ThemeManager.CurrentPalette.PrimaryInk);
            RefreshSoftKeyStates();
            RenderCurrentNode();
            if (EditorOverlayHost.IsVisible) ThemeManager.ApplyToEditor(EditorOverlayHost);
        }

        private void OnToggleEditorClick(object? sender, RoutedEventArgs? e)
        {
            _isDesignMode = !_isDesignMode;
            EditorOverlayHost.IsVisible = _isDesignMode;
            if (_isDesignMode) OpenVisualEditor();
            else RenderCurrentNode();
            RefreshSoftKeyStates();
        }

        private void OnEngMenuClick(object? sender, RoutedEventArgs? e)
        {
            bool open = EditorOverlayHost.Content is not EngineeringMenuView || !EditorOverlayHost.IsVisible;
            _isDesignMode = false;
            EditorOverlayHost.IsVisible = open;
            if (open) EditorOverlayHost.Content = new EngineeringMenuView(_state, _transport, () => { EditorOverlayHost.IsVisible = false; RenderCurrentNode(); });
        }

        private void OnIoPanelClick(object? sender, RoutedEventArgs? e) { }

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            _frontPanel.Dispose();
            _configService.Dispose();
            _transport.Dispose();
            base.OnClosed(e);
        }
    }
}
