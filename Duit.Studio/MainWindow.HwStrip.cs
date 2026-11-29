using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Duit;

namespace UISeeker
{
    public partial class MainWindow
    {
        private readonly List<Button> _hwProtectedBtns = new();
        private Button? _btnHwCap;
        private Button? _btnHwAc;
        private Button? _btnHwDc;

        private void InitHardwareStrip()
        {
            var bar = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };

            void AddWindingBtn(string label, int idx, string actName)
            {
                var b = new Button { Content = label, FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(8, 3), Margin = new Thickness(2), Tag = idx };
                b.Click += (_, _) =>
                {
                    if (_state.PsuEnabled) return;
                    _state.SetTag("WindingIdx", idx);
                    DispatchMappedHardwareAction(actName);
                    RefreshHwStripState();
                };
                _hwProtectedBtns.Add(b);
                bar.Children.Add(b);
            }

            AddWindingBtn("10 В", 0, "10V");
            AddWindingBtn("50 В", 1, "50V");
            AddWindingBtn("100 В", 2, "100V");
            AddWindingBtn("200 В", 3, "200V");
            AddWindingBtn("300 В", 4, "300V");

            bar.Children.Add(new Border { Width = 10 });

            _btnHwAc = new Button { Content = "AC ~", FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(9, 3), Margin = new Thickness(2) };
            _btnHwAc.Click += (_, _) => { if (_state.PsuEnabled) return; _state.SetTag("IsDc", 0); _state.Detector = DetectorMode.TrueRMS; _state.SyncHardware(); RefreshHwStripState(); };
            _hwProtectedBtns.Add(_btnHwAc);
            bar.Children.Add(_btnHwAc);

            _btnHwDc = new Button { Content = "DC =", FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(9, 3), Margin = new Thickness(2) };
            _btnHwDc.Click += (_, _) => { if (_state.PsuEnabled) return; _state.SetTag("IsDc", 1); _state.Detector = DetectorMode.MeanRectified; _state.SyncHardware(); RefreshHwStripState(); };
            _hwProtectedBtns.Add(_btnHwDc);
            bar.Children.Add(_btnHwDc);

            _btnHwCap = new Button { Content = "Емкость (C)", FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(9, 3), Margin = new Thickness(2) };
            _btnHwCap.Click += (_, _) =>
            {
                if (_state.PsuEnabled) return;
                bool next = _state.GetTag("CapFilter") < 0.5;
                _state.SetTag("CapFilter", next ? 1 : 0);
                RefreshHwStripState();
            };
            _hwProtectedBtns.Add(_btnHwCap);
            bar.Children.Add(_btnHwCap);

            bar.Children.Add(new Border { Width = 10 });

            var btnMenu = new Button { Content = "Скрыть / Показать меню", FontSize = 11, FontWeight = FontWeight.SemiBold, Padding = new Thickness(9, 3), Margin = new Thickness(2), Background = SolidColorBrush.Parse("#0A4B8F"), Foreground = Brushes.White };
            btnMenu.Click += (_, _) => ToggleHardwareMenuPanels();
            bar.Children.Add(btnMenu);

            HwStripPanel.Child = bar;
            _state.StateChanged += RefreshHwStripState;
            ThemeManager.SkinChanged += _ => RefreshHwStripState();
            RefreshHwStripState();
        }

        private void RefreshHwStripState()
        {
            bool locked = _state.PsuEnabled;
            bool isAppa = ThemeManager.CurrentSkin == UiSkin.AppaLcd;
            int wIdx = (int)_state.GetTag("WindingIdx", 0);
            bool isDc = _state.GetTag("IsDc", 0) > 0.5;
            bool capOn = _state.GetTag("CapFilter", 0) > 0.5;

            string normBg = isAppa ? "#8EA69B" : "#1E293B";
            string normFg = isAppa ? "#111916" : "#E2E8F0";

            foreach (var b in _hwProtectedBtns)
            {
                b.IsEnabled = !locked;
                if (b.Tag is int idx)
                {
                    bool sel = idx == wIdx;
                    b.Background = SolidColorBrush.Parse(sel ? "#0A4B8F" : normBg);
                    b.Foreground = SolidColorBrush.Parse(sel ? "#FFFFFF" : normFg);
                }
            }

            if (_btnHwAc != null)
            {
                _btnHwAc.Background = SolidColorBrush.Parse(!isDc ? "#0A4B8F" : normBg);
                _btnHwAc.Foreground = SolidColorBrush.Parse(!isDc ? "#FFFFFF" : normFg);
            }
            if (_btnHwDc != null)
            {
                _btnHwDc.Background = SolidColorBrush.Parse(isDc ? "#B45309" : normBg);
                _btnHwDc.Foreground = SolidColorBrush.Parse(isDc ? "#FFFFFF" : normFg);
            }
            if (_btnHwCap != null)
            {
                _btnHwCap.Background = SolidColorBrush.Parse(capOn ? "#15803D" : normBg);
                _btnHwCap.Foreground = SolidColorBrush.Parse(capOn ? "#FFFFFF" : normFg);
            }
        }

        private void OnToggleHwStripClick(object? sender, RoutedEventArgs? e)
        {
            HwStripPanel.IsVisible = !HwStripPanel.IsVisible;
            RefreshHwStripState();
        }
    }
}
