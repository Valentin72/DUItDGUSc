using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit.Widgets
{
    public sealed class TagTextWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private InstrumentState? _state;
        private readonly TextBlock _lblTitle = new() { FontSize = 11, Opacity = 0.75 };
        private readonly TextBlock _lblVal = new() { FontSize = 14, FontWeight = FontWeight.Bold, FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap };

        public string WidgetTitle => "Ячейка значения / выбранного режима";
        public Control View => this;

        public TagTextWidget(WidgetPlacementConfig? cfg = null)
        {
            _cfg = cfg;
            Background = SolidColorBrush.Parse("#161E27");
            BorderBrush = SolidColorBrush.Parse("#2B394A");
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(5);
            Margin = new Thickness(3);
            Padding = new Thickness(8, 4);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
            sp.Children.Add(_lblTitle);
            sp.Children.Add(_lblVal);
            Child = sp;

            _lblTitle.Text = GetParam("Label", "Параметр");
            UpdateTelemetry(default);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport)
        {
            _state = state;
            UpdateTelemetry(transport.LatestTelemetry);
        }

        private string GetParam(string k, string d) =>
            _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            string varName = GetParam("Var", "Frequency");
            string unit = GetParam("Unit", "");
            string fmt = GetParam("Format", "F2");
            string statesStr = GetParam("States", "");

            double val = _state != null ? _state.GetTag(varName, 0.0, data) : 0.0;

            if (!string.IsNullOrEmpty(statesStr))
            {
                var states = statesStr.Split(',');
                int idx = Math.Clamp((int)Math.Round(val), 0, Math.Max(0, states.Length - 1));
                _lblVal.Text = states[idx].Trim();
            }
            else
            {
                _lblVal.Text = $"{val.ToString(fmt, CultureInfo.InvariantCulture)} {unit}".Trim();
            }
        }
    }
}
