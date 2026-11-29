using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit.Widgets
{
    public class PlaceholderWidget : Border, IInstrumentWidget
    {
        public string WidgetTitle { get; }
        public Control View => this;

        public PlaceholderWidget(string key)
        {
            WidgetTitle = key;
            Background = SolidColorBrush.Parse("#13171D");
            BorderBrush = SolidColorBrush.Parse("#37474F");
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(4);
            Child = new TextBlock
            {
                Text = $"[Виджет: {key}]",
                Foreground = SolidColorBrush.Parse("#7A869A"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { }
        public void UpdateTelemetry(BareMetalTelemetry data) { }
    }
}
