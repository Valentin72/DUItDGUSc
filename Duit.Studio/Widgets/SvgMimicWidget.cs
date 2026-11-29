using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Duit.Widgets
{
    public sealed class SvgMimicWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Canvas _svgCanvas = new();
        private readonly Viewbox _viewbox = new() { Stretch = Stretch.Uniform };
        private readonly List<Avalonia.Controls.Shapes.Path> _paths = new();
        private InstrumentState? _state;
        private BareMetalTelemetry _tel;

        public string WidgetTitle => "Векторная схема (SVG)";
        public Control View => this;

        public SvgMimicWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            Margin = new Thickness(2);
            _viewbox.Child = _svgCanvas;
            Child = _viewbox;
            BuildGeometry();
            ApplyDynamicColor(false);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { _state = state; UpdateTelemetry(default); }

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            _tel = data;
            string varName = GetParam("Var", "");
            bool isOn = !string.IsNullOrEmpty(varName) && _state != null && _state.GetTag(varName, 0, _tel) > 0.5;
            ApplyDynamicColor(isOn);
        }

        private string GetParam(string k, string d) =>
            _cfg != null && _cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;

        private void BuildGeometry()
        {
            _svgCanvas.Children.Clear();
            _paths.Clear();

            _svgCanvas.Width = double.TryParse(GetParam("ViewW", "200"), out var w) && w > 0 ? w : 200;
            _svgCanvas.Height = double.TryParse(GetParam("ViewH", "120"), out var h) && h > 0 ? h : 120;
            double strokeW = double.TryParse(GetParam("StrokeWidth", "2.5"), out var sw) ? sw : 2.5;
            bool fillMode = GetParam("Fill", "0") == "1";

            var pathStrings = new List<string>();
            string svgFile = GetParam("Path", "");
            if (!string.IsNullOrEmpty(svgFile) && File.Exists(svgFile))
            {
                try
                {
                    var doc = XDocument.Load(svgFile);
                    var vbAttr = doc.Root?.Attribute("viewBox")?.Value;
                    if (!string.IsNullOrWhiteSpace(vbAttr))
                    {
                        var nums = vbAttr.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                        if (nums.Length == 4 && double.TryParse(nums[2], out var vw) && double.TryParse(nums[3], out var vh))
                        {
                            _svgCanvas.Width = vw;
                            _svgCanvas.Height = vh;
                        }
                    }
                    foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "path"))
                    {
                        var d = el.Attribute("d")?.Value;
                        if (!string.IsNullOrWhiteSpace(d)) pathStrings.Add(d);
                    }
                }
                catch { }
            }

            string inlineData = GetParam("PathData", "");
            if (!string.IsNullOrWhiteSpace(inlineData)) pathStrings.Add(inlineData);

            if (pathStrings.Count == 0)
                pathStrings.Add("M 20 60 L 55 60 M 70 40 A 20 20 0 1 1 69.9 40 Z M 95 40 A 20 20 0 1 1 94.9 40 Z M 115 60 L 140 60 L 165 42 M 165 60 L 185 60");

            foreach (var d in pathStrings)
            {
                try
                {
                    var p = new Avalonia.Controls.Shapes.Path
                    {
                        Data = Geometry.Parse(d),
                        StrokeThickness = strokeW,
                        StrokeLineCap = PenLineCap.Round,
                        StrokeJoin = PenLineJoin.Round,
                        Fill = fillMode ? Brushes.White : Brushes.Transparent
                    };
                    _paths.Add(p);
                    _svgCanvas.Children.Add(p);
                }
                catch { }
            }
        }

        private void ApplyDynamicColor(bool isOn)
        {
            var brush = SolidColorBrush.Parse(isOn ? GetParam("ColorOn", "#FF5252") : GetParam("ColorOff", "#38BDF8"));
            bool fillMode = GetParam("Fill", "0") == "1";
            foreach (var p in _paths) { p.Stroke = brush; if (fillMode) p.Fill = brush; }
        }
    }
}
