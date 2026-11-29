using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Duit;

namespace UISeeker
{
    public sealed partial class EngineeringMenuView
    {
        private Control BuildDriverBar()
        {
            var drvBar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 4) };
            var prof = ModbusProfileStore.Load();

            var cbMode = new ComboBox { Width = 130, FontSize = 11, ItemsSource = new[] { "Эмулятор ПК", "Modbus TCP", "Modbus RTU", "DWIN RS-485" }, SelectedIndex = 0, Margin = new Thickness(0, 0, 5, 2) };
            var tbEndpoint = new TextBox { Width = 122, FontSize = 11, Text = prof.Endpoint, PlaceholderText = "IP:1502 или COM3", Margin = new Thickness(0, 0, 5, 2) };
            var tbSlave = new TextBox { Width = 38, FontSize = 11, Text = prof.SlaveId.ToString(), Margin = new Thickness(0, 0, 5, 2) };
            var chkSwap = new CheckBox { Content = "Swap (CDAB)", Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#111916" : "#FFFFFF"), FontSize = 11, IsChecked = prof.SwapFloatWords, Margin = new Thickness(0, 0, 6, 2) };
            var chkAuto = new CheckBox { Content = "Авто", Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#111916" : "#FFFFFF"), FontSize = 11, IsChecked = prof.AutoConnect, [ToolTip.TipProperty] = "Подключаться автоматически при запуске программы", Margin = new Thickness(0, 0, 6, 2) };
            var btnApply = new Button { Content = "🔌 Подключить", FontSize = 11, Padding = new Thickness(8, 3), Background = SolidColorBrush.Parse("#005A9E"), Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#111916" : "#FFFFFF"), Margin = new Thickness(0, 0, 6, 2) };

            /*if (_transport is SwitchableDeviceTransport sw)
            {
                string active = sw.ActiveModeName != "Emulator" ? sw.ActiveModeName : prof.Mode;
                cbMode.SelectedIndex = active == "ModbusTCP" ? 1 : (active == "ModbusRTU" ? 2 : 0);
                if (sw.ActiveModeName != "Emulator")
                {
                    tbEndpoint.Text = sw.Modbus.Endpoint;
                    tbSlave.Text = sw.Modbus.SlaveId.ToString();
                    chkSwap.IsChecked = sw.Modbus.SwapFloatWords;
                }
            }*/
            if (_transport is SwitchableDeviceTransport swt)
            {
                if (swt.Active == swt.Emulator)
                {
                    _lblConnStatus.Text = swt.IsConnected ? "● Эмулятор ПК" : "● Обрыв связи";
                    _lblConnStatus.Foreground = SolidColorBrush.Parse(swt.IsConnected ? "#69F0AE" : "#FF5252");
                }
                else if (swt.Active == swt.DwinRs485)
                {
                    string info = string.IsNullOrEmpty(swt.DwinRs485.LastRxHex) ? $"TX: {swt.DwinRs485.LastTxHex}" : $"RX: {swt.DwinRs485.LastRxHex}";
                    _lblConnStatus.Text = swt.IsConnected ? $"● DWIN ({swt.DwinRs485.PortName}) {info}" : $"● Ошибка DWIN: {swt.DwinRs485.LastError}";
                    _lblConnStatus.Foreground = SolidColorBrush.Parse(swt.IsConnected ? "#69F0AE" : "#FF5252");
                }
                else
                {
                    _lblConnStatus.Text = swt.IsConnected ? $"● Подключено ({swt.ActiveModeName})" : $"● Ошибка: {swt.Modbus.LastError}";
                    _lblConnStatus.Foreground = SolidColorBrush.Parse(swt.IsConnected ? "#69F0AE" : "#FF5252");
                }
            }

            cbMode.SelectionChanged += (_, _) =>
            {
                if (cbMode.SelectedIndex == 1 && tbEndpoint.Text!.StartsWith("COM", StringComparison.OrdinalIgnoreCase)) tbEndpoint.Text = "127.0.0.1:1502";
                if (cbMode.SelectedIndex == 2 && tbEndpoint.Text!.Contains('.')) tbEndpoint.Text = "COM3";
            };

            btnApply.Click += (_, _) =>
            {
                if (_transport is SwitchableDeviceTransport swt)
                {
                    byte sid = byte.TryParse(tbSlave.Text, out var s) ? s : (byte)1;
                    string ep = (tbEndpoint.Text ?? "127.0.0.1:1502").Trim();
                    bool swap = chkSwap.IsChecked == true;
                    string modeName = cbMode.SelectedIndex == 1 ? "ModbusTCP" : (cbMode.SelectedIndex == 2 ? "ModbusRTU" : "Emulator");

                    ModbusProfileStore.Save(new ModbusConnectionProfile
                    {
                        Mode = modeName,
                        Endpoint = ep,
                        SlaveId = sid,
                        SwapFloatWords = swap,
                        AutoConnect = chkAuto.IsChecked == true
                    });

                    if (cbMode.SelectedIndex == 0) swt.UseEmulator(); else if (cbMode.SelectedIndex == 3) swt.UseDwinRs485(ep, swap, _state); else if (cbMode.SelectedIndex == 3) swt.UseDwinRs485(ep, swap, _state); else if (cbMode.SelectedIndex == 3) swt.UseDwinRs485(ep, swap, _state);
                    else swt.UseModbus(cbMode.SelectedIndex == 1 ? ModbusLinkMode.Tcp : ModbusLinkMode.Rtu, ep, sid, swap, _state);
                }
            };

            drvBar.Children.Add(cbMode);
            drvBar.Children.Add(tbEndpoint);
            drvBar.Children.Add(new TextBlock { Text = "ID:", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 2) });
            drvBar.Children.Add(tbSlave);
            drvBar.Children.Add(chkSwap);
            drvBar.Children.Add(chkAuto);
            drvBar.Children.Add(btnApply);
            drvBar.Children.Add(_lblConnStatus);
            return drvBar;
        }

        private void BuildRegisterRows()
        {
            _rowsPanel.Children.Clear();
            _regRows.Clear();

            var items = ModbusRegisterLoader.Load();
            _cbWaveTag.ItemsSource = items.Select(i => i.Tag).ToList();
            if (_cbWaveTag.SelectedIndex < 0 && items.Count > 0) _cbWaveTag.SelectedIndex = 0;

            foreach (var r in items)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("70,130,85,180,90,70,60") };
                row.Children.Add(new TextBlock { Text = $"0x{r.Addr:X4}", FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#0A4B8F" : "#FFD166"), VerticalAlignment = VerticalAlignment.Center });

                var lblTag = new TextBlock { Text = r.Tag, FontWeight = FontWeight.Bold, FontSize = 11.5, Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#111916" : "#FFFFFF"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(lblTag, 1); row.Children.Add(lblTag);

                var lblKind = new TextBlock { Text = $"{r.Kind}/{r.Type}", FontSize = 10.5, Foreground = SolidColorBrush.Parse("#90A4AE"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(lblKind, 2); row.Children.Add(lblKind);

                var lblDesc = new TextBlock { Text = r.Desc ?? "", FontSize = 10.5, Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#1E2D27" : "#B0BAC5"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(lblDesc, 3); row.Children.Add(lblDesc);

                var lblLive = new TextBlock { Text = "0.00", FontFamily = new FontFamily("Consolas"), FontWeight = FontWeight.Bold, FontSize = 12, Foreground = SolidColorBrush.Parse(ThemeManager.CurrentSkin == UiSkin.AppaLcd ? "#052E16" : "#00E676"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(lblLive, 4); row.Children.Add(lblLive);

                var tbSet = new TextBox { FontSize = 11, Padding = new Thickness(4, 2), Margin = new Thickness(2, 0), Text = "0" };
                Grid.SetColumn(tbSet, 5); row.Children.Add(tbSet);

                /*var btnSet = new Button { Content = "Зап.", FontSize = 10.5, Padding = new Thickness(6, 2), Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White };
                string tagCopy = r.Tag;
                btnSet.Click += (_, _) =>
                {
                    if (double.TryParse(tbSet.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                    {
                        _state.SetTag(tagCopy, val);
                        if (_transport is SwitchableDeviceTransport swt && swt.Active == swt.Modbus)
                            swt.Modbus.EnqueueTagWrite(tagCopy, val);
                        _state.SyncHardware();
                    }
                };*/
				var btnSet = new Button { Content = "Зап.", FontSize = 10.5, Padding = new Thickness(6, 2), Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White };
                string tagCopy = r.Tag;
                btnSet.Click += (_, _) =>
                {
                    if (double.TryParse(tbSet.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                    {
                        _state.SetTag(tagCopy, val);
                        if (_transport is SwitchableDeviceTransport swt)
                        {
                            if (swt.Active == swt.Modbus)
                                swt.Modbus.EnqueueTagWrite(tagCopy, val);
                            else if (swt.Active == swt.DwinRs485)
                                swt.DwinRs485.WriteTag(tagCopy, val);
                        }
                        _state.SyncHardware();
                    }
                };

                Grid.SetColumn(btnSet, 6); row.Children.Add(btnSet);

                _regRows.Add((r.Tag, tbSet, lblLive));
                _rowsPanel.Children.Add(row);
            }
            RefreshLiveValues();
        }

        private void RefreshLiveValues()
        {
            if (_transport is SwitchableDeviceTransport swt)
            {
                if (swt.Active == swt.Emulator)
                {
                    _lblConnStatus.Text = swt.IsConnected ? "● Эмулятор ПК" : "● Обрыв связи";
                    _lblConnStatus.Foreground = SolidColorBrush.Parse(swt.IsConnected ? "#69F0AE" : "#FF5252");
                }
                else
                {
                    _lblConnStatus.Text = swt.IsConnected ? $"● Подключено ({swt.ActiveModeName})" : $"● Ошибка: {swt.Modbus.LastError}";
                    _lblConnStatus.Foreground = SolidColorBrush.Parse(swt.IsConnected ? "#69F0AE" : "#FF5252");
                }
            }

            var tel = _transport.LatestTelemetry;
            foreach (var item in _regRows)
                item.LiveVal.Text = _state.GetTag(item.Tag, 0, tel).ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}



