using Avalonia.Controls;

namespace Duit.Widgets
{
    public interface IInstrumentWidget
    {
        string WidgetTitle { get; }
        Control View { get; }
        void Initialize(InstrumentState state, IDeviceTransport transport);
        void UpdateTelemetry(BareMetalTelemetry data);
    }
}
