using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Duit;

namespace UISeeker
{
    /// <summary>
    /// Отдельное немодальное окно настройки и тестирования I2C-панели.
    /// Не перекрывает экран прибора 1024x600, поддерживает смену профиля,
    /// симулятор без железа и выпадающие списки для LED-правил.
    /// </summary>
    public sealed class FrontPanelStudioWindow : Window
    {
		private bool _isLearnMode;
        private readonly Button _btnLearnMode = new() { Content = "🎯 Автопривязка: ВЫКЛ", Padding = new Thickness(10, 6) };
        private readonly TextBlock _lblFilePath = new() { FontSize = 10.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Dictionary<int, LedState> _ledTestStates = new();

        private readonly FrontPanelConfigV2 _config;
        private readonly string _configPath;
        private readonly List<PanelProfile> _profiles;
        private readonly IReadOnlyList<string> _availableTags;
        private readonly IReadOnlyList<string> _availableActions;
        private readonly Action<PanelProfile, FrontPanelConfigV2> _onApplyConfig;

        private PanelProfile _activeProfile;
        private IPanelDriver? _driver;
        private int? _selectedInputBit;
        private int? _selectedLedIndex;

        private readonly ComboBox _cbProfile = new() { Width = 250 };
        private readonly ComboBox _cbTransport = new() { Width = 115, ItemsSource = new[] { "Serial", "Virtual", "LinuxI2c" } };
        private readonly ComboBox _cbPort = new() { Width = 110 };
        private readonly Button _btnConnect = new() { Content = "Подключить", Padding = new Thickness(12, 6), FontWeight = FontWeight.Bold };
        private readonly TextBlock _lblStatus = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };

        private readonly Grid _matrixGrid = new();
        private readonly StackPanel _extraInputsRow = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
        private readonly WrapPanel _ledsWrap = new();

        private readonly TextBlock _lblSelectedInput = new() { Text = "Выберите кнопку", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.Bold };
        private readonly ComboBox _cbAction = new() { Width = 170 };

        // Редактор LED-правил (выпадашки)
        private readonly TextBlock _lblSelectedLed = new() { Text = "LED не выбран", FontWeight = FontWeight.Bold, FontSize = 12 };
        private readonly ComboBox _cbLedTag = new() { Width = 140 };
        private readonly ComboBox _cbLedOp = new() { Width = 72, ItemsSource = Enum.GetNames<LedRuleOperator>() };
        private readonly TextBox _txtLedThreshold = new() { Width = 68, Text = "0.5" };
        private readonly ComboBox _cbLedColor = new() { Width = 98, ItemsSource = new[] { "Green", "Red", "Yellow" } };
        private readonly CheckBox _chkLedBlink = new() { Content = "Мигать", VerticalAlignment = VerticalAlignment.Center };

        private readonly Dictionary<int, Button> _inputButtons = new();
        private readonly Dictionary<int, Button> _ledButtons = new();

        public FrontPanelStudioWindow(
            FrontPanelConfigV2 config,
            string configPath,
            IReadOnlyList<string> availableTags,
            IReadOnlyList<string> availableActions,
            Action<PanelProfile, FrontPanelConfigV2> onApplyConfig)
        {
            _config = config;
            _configPath = configPath;
            _availableTags = availableTags;
            _availableActions = availableActions;
            _onApplyConfig = onApplyConfig;
            _profiles = PanelProfiles.LoadAll();
            _activeProfile = PanelProfiles.LoadOrDefault(_config.ActiveProfileId);

            Title = "UISeeker Studio — Панель I2C и индикация";
            Width = 1040;
            Height = 640;
            MinWidth = 820;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            this[!BackgroundProperty] = this.GetResourceObservable("UiBgCanvas").ToBinding();

            _cbProfile.ItemsSource = _profiles.Select(p => $"{p.Id} — {p.Name}").ToList();
            _cbProfile.SelectedIndex = Math.Max(0, _profiles.FindIndex(p => p.Id.Equals(_activeProfile.Id, StringComparison.OrdinalIgnoreCase)));
            _cbTransport.SelectedItem = _config.TransportType;
            RefreshPorts();

            _cbAction.ItemsSource = _availableActions;
            _cbLedTag.ItemsSource = _availableTags;
            _cbLedOp.SelectedIndex = 2; // Greater
            _cbLedColor.SelectedIndex = 0; // Green

            Content = BuildLayout();
            WireEvents();
            RebuildProfileUi();
        }

        private Control BuildLayout()
        {
            var root = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*,Auto"),
                Margin = new Thickness(10)
            };

            // 1. Верхняя панель подключения и профиля
            var topBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
            topBar.Children.Add(_cbProfile);
            topBar.Children.Add(_cbTransport);
            topBar.Children.Add(_cbPort);
            _btnConnect[!Button.BackgroundProperty] = this.GetResourceObservable("UiAccent").ToBinding();
            _btnConnect.Foreground = Brushes.White;
            topBar.Children.Add(_btnConnect);

            var btnInfo = new Button { Content = "i", Width = 28, Height = 28, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center };
            ToolTip.SetTip(btnInfo, BuildHardwareTooltip());
            topBar.Children.Add(btnInfo);
            topBar.Children.Add(_lblStatus);

            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            // 2. Две колонки: Входы (слева) | Светодиоды + Правила (справа)
            var body = new Grid { ColumnDefinitions = new ColumnDefinitions("1.25*,1*") };

            var leftCard = MakeCard("1. МАТРИЦА КНОПОК И ЭНКОДЕР", new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new ScrollViewer { MaxHeight = 380, Content = _matrixGrid },
                    _extraInputsRow
                }
            });
            leftCard.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetColumn(leftCard, 0);
            body.Children.Add(leftCard);

            var ledEditor = BuildLedRuleEditor();
            var rightStack = new StackPanel { Spacing = 10 };
            rightStack.Children.Add(new ScrollViewer { MaxHeight = 250, Content = _ledsWrap });
            rightStack.Children.Add(ledEditor);

            var rightCard = MakeCard("2. СВЕТОДИОДЫ И ПРАВИЛА ТЕГОВ", rightStack);
            rightCard.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(rightCard, 1);
            body.Children.Add(rightCard);

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // 3. Фиксированная нижняя панель привязки и сохранения
            /*var bottomBar = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };

            var btnSave = new Button { Content = "Сохранить frontpanel.json", Padding = new Thickness(14, 7), FontWeight = FontWeight.Bold };
            btnSave[!Button.BackgroundProperty] = this.GetResourceObservable("UiSoftKeyAccentBg").ToBinding();
            btnSave.Foreground = Brushes.White;
            btnSave.Click += (_, _) => SaveConfig();
            DockPanel.SetDock(btnSave, Dock.Right);
            bottomBar.Children.Add(btnSave);

            var bindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            bindRow.Children.Add(_lblSelectedInput);
            bindRow.Children.Add(_cbAction);

            var btnBind = new Button { Content = "Привязать", Padding = new Thickness(10, 6) };
            btnBind.Click += (_, _) => ApplySelectedKeyBinding();
            bindRow.Children.Add(btnBind);

            var btnClear = new Button { Content = "Очистить", Padding = new Thickness(10, 6) };
            btnClear.Click += (_, _) => ClearSelectedKeyBinding();
            bindRow.Children.Add(btnClear);

            bottomBar.Children.Add(bindRow);

            Grid.SetRow(bottomBar, 2);
            root.Children.Add(bottomBar);*/
            var bottomDock = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };

            _lblFilePath.Text = $"Файл конфигурации: {_configPath}";
            DockPanel.SetDock(_lblFilePath, Dock.Bottom);
            bottomDock.Children.Add(_lblFilePath);

            var btnSave = new Button { Content = "💾 Сохранить", Padding = new Thickness(14, 6), FontWeight = FontWeight.Bold };
            btnSave[!Button.BackgroundProperty] = this.GetResourceObservable("UiSoftKeyAccentBg").ToBinding();
            btnSave.Foreground = Brushes.White;
            btnSave.Click += (_, _) => SaveConfig();
            DockPanel.SetDock(btnSave, Dock.Right);
            bottomDock.Children.Add(btnSave);

            var bindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            _btnLearnMode.Click += (_, _) => ToggleLearnMode();
            bindRow.Children.Add(_btnLearnMode);
            bindRow.Children.Add(_cbAction);
            bindRow.Children.Add(_lblSelectedInput);

            var btnBind = new Button { Content = "Привязать", Padding = new Thickness(10, 6) };
            btnBind.Click += (_, _) => ApplySelectedKeyBinding();
            bindRow.Children.Add(btnBind);

            var btnClear = new Button { Content = "Очистить", Padding = new Thickness(10, 6) };
            btnClear.Click += (_, _) => ClearSelectedKeyBinding();
            bindRow.Children.Add(btnClear);

            bottomDock.Children.Add(bindRow);

            Grid.SetRow(bottomDock, 2);
            root.Children.Add(bottomDock);

            return root;
        }

        private Border BuildLedRuleEditor()
        {
            var box = new Border
            {
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1)
            };
            box[!Border.BackgroundProperty] = this.GetResourceObservable("UiBgSurface").ToBinding();
            box[!Border.BorderBrushProperty] = this.GetResourceObservable("UiBorderSubtle").ToBinding();

            var row1 = new WrapPanel { Orientation = Orientation.Horizontal };
            row1.Children.Add(_cbLedTag);
            row1.Children.Add(_cbLedOp);
            row1.Children.Add(_txtLedThreshold);

            var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row2.Children.Add(_cbLedColor);
            row2.Children.Add(_chkLedBlink);

            var btnAddRule = new Button { Content = "Применить правило", Padding = new Thickness(10, 5) };
            btnAddRule.Click += (_, _) => SaveSelectedLedRule();
            row2.Children.Add(btnAddRule);

            var btnAllOff = new Button { Content = "Все ВЫКЛ", Padding = new Thickness(8, 5) };
            btnAllOff.Click += async (_, _) => { if (_driver != null) await _driver.SetAllLedsAsync(LedState.Off); };
            row2.Children.Add(btnAllOff);

            box.Child = new StackPanel
            {
                Spacing = 6,
                Children = { _lblSelectedLed, row1, row2 }
            };
            return box;
        }

        private Border MakeCard(string header, Control content)
        {
            var title = new TextBlock
            {
                Text = header,
                FontSize = 11.5,
                FontWeight = FontWeight.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            title[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiAccentText").ToBinding();

            var card = new Border
            {
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Child = new DockPanel
                {
                    Children =
                    {
                        title.WithDock(Dock.Top),
                        content
                    }
                }
            };
            card[!Border.BackgroundProperty] = this.GetResourceObservable("UiBgCard").ToBinding();
            card[!Border.BorderBrushProperty] = this.GetResourceObservable("UiBorderSubtle").ToBinding();
            return card;
        }

        private void WireEvents()
        {
            _cbProfile.SelectionChanged += (_, _) =>
            {
                int idx = _cbProfile.SelectedIndex;
                if (idx >= 0 && idx < _profiles.Count)
                {
                    _activeProfile = _profiles[idx];
                    _config.ActiveProfileId = _activeProfile.Id;
                    RebuildProfileUi();
                }
            };

            _cbTransport.SelectionChanged += (_, _) =>
            {
                _config.TransportType = _cbTransport.SelectedItem?.ToString() ?? "Serial";
                RefreshPorts();
            };

            _btnConnect.Click += async (_, _) =>
            {
                if (_driver?.IsConnected == true)
                {
                    _driver.Disconnect();
                    _btnConnect.Content = "Подключить";
                    return;
                }

                string transport = _cbTransport.SelectedItem?.ToString() ?? "Serial";
                string port = _cbPort.SelectedItem?.ToString() ?? _config.PortOrDevice;
                _config.TransportType = transport;
                _config.PortOrDevice = port;

                _driver?.Dispose();
                _driver = transport switch
                {
                    "Virtual" => new VirtualPanelDriver(),
                    "LinuxI2c" => new Pca9535PanelDriver(useLinuxNative: true),
                    _ => new Pca9535PanelDriver(useLinuxNative: false)
                };

                _driver.StatusChanged += s => Dispatcher.UIThread.Post(() => _lblStatus.Text = s);
                _driver.KeyChanged += (bit, pressed) => Dispatcher.UIThread.Post(() => HighlightInput(bit, pressed));

                try
                {
                    await _driver.ConnectAsync(_activeProfile, port);
                    _btnConnect.Content = "Отключить";
                }
                catch (Exception ex)
                {
                    _lblStatus.Text = $"Ошибка: {ex.Message}";
                }
            };
			Closed += (_, _) =>
            {
                _driver?.Disconnect();
                _driver?.Dispose();
                _driver = null;
            };

        }

        private void RebuildProfileUi()
        {
            _matrixGrid.Children.Clear();
            _matrixGrid.RowDefinitions.Clear();
            _matrixGrid.ColumnDefinitions.Clear();
            _extraInputsRow.Children.Clear();
            _ledsWrap.Children.Clear();
            _inputButtons.Clear();
            _ledButtons.Clear();

            var profileSet = _config.GetOrCreateProfileSet(_activeProfile.Id);
            var effectiveMap = _activeProfile.BuildInputMap();
            foreach (var kv in profileSet.KeyBindings)
                effectiveMap[kv.Key] = kv.Value;

            int rows = Math.Max(1, _activeProfile.Matrix.Rows);
            int cols = Math.Max(1, _activeProfile.Matrix.Columns);
            for (int r = 0; r < rows; r++) _matrixGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < cols; c++) _matrixGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int bit = r * cols + c;
                    var def = _activeProfile.Inputs.FirstOrDefault(i => i.Bit == bit);
                    string label = def?.Label ?? $"IN{bit}";
                    string act = effectiveMap.TryGetValue(bit, out var a) ? a : "—";

                    var btn = CreateInputButton(bit, label, act);
                    Grid.SetRow(btn, r);
                    Grid.SetColumn(btn, c);
                    _matrixGrid.Children.Add(btn);
                    _inputButtons[bit] = btn;
                }
            }

            foreach (var extra in _activeProfile.Inputs.Where(i => i.Bit >= rows * cols))
            {
                string act = effectiveMap.TryGetValue(extra.Bit, out var a) ? a : "—";
                var btn = CreateInputButton(extra.Bit, extra.Label, act);
                btn.Width = 105;
                _extraInputsRow.Children.Add(btn);
                _inputButtons[extra.Bit] = btn;
            }

                        foreach (var led in _activeProfile.AllEffectiveLeds())
            {
                int idx = led.Index;
                var rule = profileSet.LedRules.FirstOrDefault(r => r.LedIndex == idx);
                string sub = rule != null ? $"{rule.Tag} {rule.Operator} {rule.Threshold}" : "клик: тест";

                var lblTop = new TextBlock { Text = $"#{idx}: {led.Label}", FontSize = 11, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
                var lblSub = new TextBlock { Text = sub, FontSize = 9.5, Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center };

                var colorPill = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 3),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { lblTop, lblSub } }
                };

                var btn = new Button
                {
                    Width = 128,
                    Height = 46,
                    Margin = new Thickness(3),
                    Padding = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch,
                    Content = colorPill
                };

                btn.Click += async (_, _) =>
                {
                    SelectLed(led);
                    var cur = _ledTestStates.TryGetValue(idx, out var s) ? s : LedState.Off;
                    var next = cur switch
                    {
                        LedState.Off => LedState.Green,
                        LedState.Green => LedState.Red,
                        LedState.Red => LedState.Yellow,
                        _ => LedState.Off
                    };
                    _ledTestStates[idx] = next;
                    colorPill.Background = next switch
                    {
                        LedState.Green => SolidColorBrush.Parse("#15803D"),
                        LedState.Red => SolidColorBrush.Parse("#B91C1C"),
                        LedState.Yellow => SolidColorBrush.Parse("#B45309"),
                        _ => Brushes.Transparent
                    };
                    var ink = next == LedState.Off ? null : Brushes.White;
                    lblTop.Foreground = ink;
                    lblSub.Foreground = ink;

                    if (_driver?.IsConnected == true)
                        await _driver.SetLedAsync(idx, next);
                };
                _ledsWrap.Children.Add(btn);
                _ledButtons[idx] = btn;
            }


        }

        private Button CreateInputButton(int bit, string label, string action)
        {
            var btn = new Button
            {
                Height = 40,
                Margin = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = action, FontSize = 9.5, Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Center }
                    }
                }
            };
            btn.Click += (_, _) =>
            {
                _selectedInputBit = bit;
                _lblSelectedInput.Text = $"{label} (бит {bit}) →";
                if (_driver is VirtualPanelDriver v)
                {
                    v.SimulateKey(bit, true);
                    v.SimulateKey(bit, false);
                }
            };
            return btn;
        }

        private void SelectLed(PanelLedDef led)
        {
            _selectedLedIndex = led.Index;
            _lblSelectedLed.Text = $"LED #{led.Index}: {led.Label} ({led.Id})";
            var rule = _config.GetOrCreateProfileSet(_activeProfile.Id).LedRules.FirstOrDefault(r => r.LedIndex == led.Index);
            if (rule != null)
            {
                _cbLedTag.SelectedItem = rule.Tag;
                _cbLedOp.SelectedItem = rule.Operator.ToString();
                _txtLedThreshold.Text = rule.Threshold.ToString(CultureInfo.InvariantCulture);
                _cbLedColor.SelectedItem = rule.Color.ToString();
                _chkLedBlink.IsChecked = rule.Blink;
            }
        }

                private void SaveSelectedLedRule()
        {
            if (_selectedLedIndex is not int idx) return;
            var set = _config.GetOrCreateProfileSet(_activeProfile.Id);
            set.LedRules.RemoveAll(r => r.LedIndex == idx);

            if (!double.TryParse(_txtLedThreshold.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double thr))
                thr = 0.5;

            var ledDef = _activeProfile.AllEffectiveLeds().FirstOrDefault(l => l.Index == idx);
            set.LedRules.Add(new LedRule
            {
                LedIndex = idx,
                LedId = ledDef?.Id ?? $"LED{idx}",
                Tag = _cbLedTag.SelectedItem?.ToString() ?? "",
                Operator = Enum.TryParse<LedRuleOperator>(_cbLedOp.SelectedItem?.ToString(), out var op) ? op : LedRuleOperator.Greater,
                Threshold = thr,
                Color = Enum.TryParse<LedState>(_cbLedColor.SelectedItem?.ToString(), out var col) ? col : LedState.Green,
                Blink = _chkLedBlink.IsChecked == true,
                Enabled = true
            });
            RebuildProfileUi();
            SaveConfig();
        }


        private void ApplySelectedKeyBinding()
        {
            if (_selectedInputBit is not int bit) return;
            string act = _cbAction.SelectedItem?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(act)) return;
            _config.GetOrCreateProfileSet(_activeProfile.Id).KeyBindings[bit] = act;
            RebuildProfileUi();
        }

        private void ClearSelectedKeyBinding()
        {
            if (_selectedInputBit is not int bit) return;
            _config.GetOrCreateProfileSet(_activeProfile.Id).KeyBindings.Remove(bit);
            RebuildProfileUi();
        }

        private void SaveConfig()
        {
			_config.AutoConnect = true;
            FrontPanelConfigStore.Save(_configPath, _config);
            _onApplyConfig(_activeProfile, _config);
            _lblStatus.Text = "Сохранено (атомарно) в frontpanel.json";
        }

        /*private void HighlightInput(int bit, bool pressed)
        {
            if (_inputButtons.TryGetValue(bit, out var btn))
                btn.BorderBrush = pressed ? Brushes.LimeGreen : null;
        }*/
        private void ToggleLearnMode()
        {
            _isLearnMode = !_isLearnMode;
            _btnLearnMode.Content = _isLearnMode ? "🎯 Автопривязка: ВКЛ (жмите кнопки)" : "🎯 Автопривязка: ВЫКЛ";
            _btnLearnMode.Background = _isLearnMode ? SolidColorBrush.Parse("#B45309") : null;
            _btnLearnMode.Foreground = _isLearnMode ? Brushes.White : null;
            if (_isLearnMode)
                _lblStatus.Text = "Выберите действие (напр. L1) и нажимайте кнопки на плате по очереди!";
        }

        private void HighlightInput(int bit, bool pressed)
        {
            if (_inputButtons.TryGetValue(bit, out var btn))
                btn.BorderBrush = pressed ? Brushes.LimeGreen : null;

            if (!pressed) return;

            _selectedInputBit = bit;
            var def = _activeProfile.Inputs.FirstOrDefault(i => i.Bit == bit);
            string label = def?.Label ?? $"IN{bit}";
            _lblSelectedInput.Text = $"{label} (бит {bit})";

            if (_isLearnMode)
            {
                string act = _cbAction.SelectedItem?.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(act))
                {
                    _config.GetOrCreateProfileSet(_activeProfile.Id).KeyBindings[bit] = act;
                    SaveConfig();
                    RebuildProfileUi();
                    _lblStatus.Text = $"✔ {label} (бит {bit}) → [{act}] привязано и сохранено!";

                    // Автопереход на следующее действие в списке (L1 -> L2 -> L3...)
                    int nextIdx = _cbAction.SelectedIndex + 1;
                    if (nextIdx < _availableActions.Count)
                        _cbAction.SelectedIndex = nextIdx;
                }
            }
        }

        private void RefreshPorts()
        {
            string t = _cbTransport.SelectedItem?.ToString() ?? "Serial";
            if (t == "Virtual")
            {
                _cbPort.ItemsSource = new[] { "sim://local" };
                _cbPort.SelectedIndex = 0;
            }
            else if (t == "LinuxI2c")
            {
                _cbPort.ItemsSource = new[] { "/dev/i2c-0", "/dev/i2c-1", "/dev/i2c-2" };
                _cbPort.SelectedIndex = 1;
            }
            else
            {
                var ports = SerialPort.GetPortNames().OrderBy(p => p).ToList();
                if (ports.Count == 0) ports.Add(_config.PortOrDevice);
                _cbPort.ItemsSource = ports;
                _cbPort.SelectedItem = ports.Contains(_config.PortOrDevice) ? _config.PortOrDevice : ports[0];
            }
        }

        private string BuildHardwareTooltip()
        {
            var hw = _activeProfile.Hardware;
            return hw == null
                ? "PCA9535 по умолчанию: 0x20 (8 LED), 0x21 (Матрица), 0x25 (Misc), 0x26 (Энкодер)"
                : $"{hw.ChipType}: LED=0x{hw.LedBoardAddr:X2}, Matrix=0x{hw.MatrixAddr:X2}, Misc=0x{hw.MiscAddr:X2}, Enc=0x{hw.EncoderAddr:X2}";
        }
    }

    internal static class DockExtensions
    {
        public static T WithDock<T>(this T control, Dock dock) where T : Control
        {
            DockPanel.SetDock(control, dock);
            return control;
        }
    }
}
