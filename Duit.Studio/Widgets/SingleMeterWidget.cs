using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit.Widgets
{
    public sealed class SingleMeterWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private InstrumentState? _state;
        private readonly TextBlock _lblMode = new() { FontSize = 13, FontWeight = FontWeight.Bold, Opacity = 0.78 };
        private readonly TextBlock _lblSub = new() { FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.78, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly TextBlock _lblVal = new() { FontSize = 68, FontWeight = FontWeight.Bold, FontFamily = new FontFamily("Consolas"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _lblUnit = new() { FontSize = 26, FontWeight = FontWeight.Bold, Margin = new Thickness(6, 0, 0, 10), VerticalAlignment = VerticalAlignment.Bottom };

        public string WidgetTitle => "Крупный мультиметр (один параметр)";
        public Control View => this;

        public SingleMeterWidget(WidgetPlacementConfig? cfg = null)
        {
            _cfg = cfg;
            Background = SolidColorBrush.Parse("#11161D");
            BorderBrush = SolidColorBrush.Parse("#2B394A");
            BorderThickness = new Thickness(1.5);
            CornerRadius = new CornerRadius(6);
            Margin = new Thickness(3);
            Padding = new Thickness(12, 8);

            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            top.Children.Add(_lblMode);
            Grid.SetColumn(_lblSub, 1);
            top.Children.Add(_lblSub);

            var valRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            valRow.Children.Add(_lblVal);
            valRow.Children.Add(_lblUnit);

            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
            root.Children.Add(top);
            var vb = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Child = valRow };
            Grid.SetRow(vb, 1);
            root.Children.Add(vb);

            Child = root;
            UpdateTelemetry(default);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) => _state = state;

        private string GetParam(string k, string d) =>
            _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            string mode = GetParam("Mode", "Voltage");
            int dec = int.TryParse(GetParam("Decimals", "2"), out var d) ? Math.Clamp(d, 0, 5) : 2;

            double u = _state?.GetTag("Voltage", data.MainTrueRms, data) ?? data.MainTrueRms;
            double i = _state?.GetTag("Current", data.RefCurrentIout, data) ?? data.RefCurrentIout;
            double freq = _state?.GetTag("Frequency", data.Frequency > 0 ? data.Frequency : 50.0, data) ?? 50.0;
            double phi = _state?.GetTag("PhaseAngle", data.PhaseUoutIout, data) ?? data.PhaseUoutIout;

            double val;
            string title, unit;
            string sub = $"f = {freq:F2} Гц";

            switch (mode.ToLowerInvariant())
            {
                case "current":
                    val = i; title = "АМПЕРМЕТР (TRUE RMS)"; unit = "А"; break;
                case "freq":
                    val = freq; title = "ЧАСТОТОМЕР"; unit = "Гц"; break;
                case "impedance":
                case "z":
                    val = i > 0.001 ? u / i : 0; title = "ИЗМЕРИТЕЛЬ ИМПЕДАНСА Z"; unit = "Ом"; break;
                case "powerp":
                case "p":
                    val = u * i * Math.Cos(phi * Math.PI / 180.0); title = "АКТИВНАЯ МОЩНОСТЬ P"; unit = "Вт"; break;
                case "powerq":
                case "q":
                    val = u * i * Math.Sin(phi * Math.PI / 180.0); title = "РЕАКТИВНАЯ МОЩНОСТЬ Q"; unit = "вар"; break;
                case "phase":
                    val = phi; title = "ФАЗОМЕТР φ"; unit = "°"; break;
                default:
                    val = u; title = "ВОЛЬТМЕТР (TRUE RMS)"; unit = "В"; break;
            }

            _lblMode.Text = title;
            _lblSub.Text = sub;
            _lblVal.Text = val.ToString($"F{dec}", CultureInfo.InvariantCulture);
            _lblUnit.Text = unit;
        }
    }
}
