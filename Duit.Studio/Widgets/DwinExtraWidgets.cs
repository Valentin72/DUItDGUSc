using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Duit.Widgets
{
    public sealed class IconVariableWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Image _img = new() { Stretch = Stretch.Uniform };
        private readonly Border _badge = new() { CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 6), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _lbl = new() { FontSize = 15, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Dictionary<int, Bitmap> _cache = new();
        private InstrumentState? _state;
        private BareMetalTelemetry _tel;

        public string WidgetTitle => "Variable Icon";
        public Control View => this;

        public IconVariableWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            _badge.Child = _lbl;
            Child = _badge;
            UpdateVisual(0);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { _state = state; UpdateTelemetry(default); }

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            _tel = data;
            string varName = GetParam("Var", "Terminal");
            int bit = int.TryParse(GetParam("Bit", "-1"), out var b) ? b : -1;
            int raw = _state != null ? (int)Math.Round(_state.GetTag(varName, 0, _tel)) : 0;
            int val = bit >= 0 ? ((raw >> bit) & 1) : raw;
            UpdateVisual(val);
        }

        private string GetParam(string k, string d) => _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;

        private void UpdateVisual(int stateIdx)
        {
            if (!_cache.TryGetValue(stateIdx, out var bmp))
            {
                string path = GetParam($"Icon{stateIdx}", "");
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                {
                    bmp = new Bitmap(path);
                    _cache[stateIdx] = bmp;
                }
            }
            if (bmp != null) { _img.Source = bmp; Child = _img; return; }

            var labels = GetParam("States", "ВЫКЛ / НОРМА, ВКЛ / АКТИВНО, АВАРИЯ").Split(',');
            string text = stateIdx >= 0 && stateIdx < labels.Length ? labels[stateIdx].Trim() : $"STATE {stateIdx}";
            string bg = stateIdx == 0 ? "#1E293B" : (stateIdx == 1 ? "#1B5E20" : "#7F1D1D");
            string fg = stateIdx == 0 ? "#94A3B8" : (stateIdx == 1 ? "#69F0AE" : "#FF8A80");

            _badge.Background = SolidColorBrush.Parse(bg);
            _badge.BorderBrush = SolidColorBrush.Parse(fg);
            _badge.BorderThickness = new Thickness(1.5);
            _lbl.Text = text;
            _lbl.Foreground = SolidColorBrush.Parse(fg);
            Child = _badge;
        }
    }
    public sealed class AnalogGaugeWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Arc _valueArc = new() { StrokeThickness = 14, StartAngle = 135, SweepAngle = 0, Width = 140, Height = 140 };
        private readonly TextBlock _valText = new() { FontSize = 20, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly TextBlock _titleText = new() { FontSize = 11, Foreground = SolidColorBrush.Parse("#90A4AE"), HorizontalAlignment = HorizontalAlignment.Center };
        private InstrumentState? _state;
        private BareMetalTelemetry _tel;

        public string WidgetTitle => "Analog Gauge";
        public Control View => this;

        public AnalogGaugeWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            var bgArc = new Arc { StrokeThickness = 14, StartAngle = 135, SweepAngle = 270, Width = 140, Height = 140, Stroke = SolidColorBrush.Parse("#1E293B") };
            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            center.Children.Add(_valText);
            center.Children.Add(_titleText);

            var grid = new Grid { Width = 150, Height = 150, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(bgArc);
            grid.Children.Add(_valueArc);
            grid.Children.Add(center);
            Child = grid;
            UpdateTelemetry(default);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { _state = state; UpdateTelemetry(default); }

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            _tel = data;
            string varName = GetParam("Var", "Voltage");
            string unit = GetParam("Unit", "В");
            double min = double.TryParse(GetParam("Min", "0"), out var mn) ? mn : 0;
            double max = double.TryParse(GetParam("Max", "250"), out var mx) ? mx : 250;
            double warn = double.TryParse(GetParam("Warn", "220"), out var wn) ? wn : 220;

            double val = _state != null ? _state.GetTag(varName, 0, _tel) : 0;
            double norm = max > min ? Math.Clamp((val - min) / (max - min), 0, 1) : 0;
            _valueArc.SweepAngle = norm * 270.0;
            _valueArc.Stroke = SolidColorBrush.Parse(val >= warn ? "#FF5252" : "#38BDF8");
            _valText.Text = $"{val:F1} {unit}";
            _titleText.Text = varName;
        }

        private string GetParam(string k, string d) => _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;
    }
    public sealed class EncoderSpinBoxWidget : Border, IInstrumentWidget, UISeeker.IFocusableWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly TextBlock _lblName = new() { FontSize = 12, Foreground = SolidColorBrush.Parse("#90A4AE"), HorizontalAlignment = HorizontalAlignment.Center };
        private readonly TextBlock _lblVal = new() { FontSize = 22, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#FFD166"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0) };
        private InstrumentState? _state;
        private double _value;

        public string WidgetTitle => "Encoder SpinBox";
        public Control View => this;

        public EncoderSpinBoxWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            _value = double.TryParse(GetParam("Default", GetParam("Min", "0")), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;

            var btnMinus = new Button { Content = "−", FontSize = 18, FontWeight = FontWeight.Bold, Padding = new Thickness(12, 4), Background = SolidColorBrush.Parse("#1E293B") };
            var btnPlus = new Button { Content = "+", FontSize = 18, FontWeight = FontWeight.Bold, Padding = new Thickness(12, 4), Background = SolidColorBrush.Parse("#1E293B") };
            btnMinus.Click += (_, _) => Adjust(-1);
            btnPlus.Click += (_, _) => Adjust(1);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var btnVal = new Button { Content = _lblVal, Background = Brushes.Transparent, Padding = new Thickness(4, 0) };
            btnVal.Click += (_, _) => OpenNumpad();
            row.Children.Add(btnMinus); row.Children.Add(btnVal); row.Children.Add(btnPlus);

            var box = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            box.Children.Add(_lblName);
            box.Children.Add(row);

            BorderBrush = SolidColorBrush.Parse("#37474F"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(6); Margin = new Thickness(4); Padding = new Thickness(8);
            Child = box;
            RefreshText();
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { _state = state; SyncFromState(); }
        public void UpdateTelemetry(BareMetalTelemetry data) => SyncFromState();

        private string GetParam(string k, string d) => _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;

        private void SyncFromState()
        {
            if (_state is null) return;
            _value = _state.GetTag(GetParam("Var", "MyParam"), _value);
            RefreshText();
        }

        private void Adjust(int dir)
        {
            double step = double.TryParse(GetParam("Step", "0.5"), out var s) ? s : 0.5;
            double min = double.TryParse(GetParam("Min", "0"), out var mn) ? mn : 0;
            double max = double.TryParse(GetParam("Max", "100"), out var mx) ? mx : 100;
            _value = Math.Clamp(Math.Round(_value + dir * step, 3), min, max);
            if (_state != null) _state.SetTag(GetParam("Var", "MyParam"), _value);
            RefreshText();
        }

        private void OpenNumpad()
        {
            var top = TopLevel.GetTopLevel(this);
            double mn = double.TryParse(GetParam("Min", "0"), out var v1) ? v1 : 0;
            double mx = double.TryParse(GetParam("Max", "100"), out var v2) ? v2 : 100;
            if (top?.Content is Panel rp && top is UISeeker.MainWindow mw)
                UISeeker.NumpadOverlay.Show(rp, mw.Router, GetParam("Label", "Ввод значения"), _value, mn, mx, nv => { _value = nv; Adjust(0); }, GetParam("Unit", ""));
            else if (top?.Content is Panel rpFallback)
                InstrumentOverlays.ShowNumpad(rpFallback, GetParam("Label", "Ввод значения"), _value, mn, mx, nv => { _value = nv; Adjust(0); });
        }

        public void SetFocused(bool focused)
        {
            BorderBrush = SolidColorBrush.Parse(focused ? "#FFD166" : "#37474F");
            BorderThickness = new Thickness(focused ? 2.5 : 1);
            Background = SolidColorBrush.Parse(focused ? "#1A222D" : "Transparent");
        }
        public void OnEncoderDelta(int steps) => Adjust(steps);
        public void OnEncoderClick() => OpenNumpad();

        private void RefreshText()
        {
            _lblName.Text = GetParam("Label", "Уставка (Энкодер)");
            _lblVal.Text = $"{_value:F2} {GetParam("Unit", "А")}";
        }
    }
}
