namespace Duit
{
    public sealed class SwitchableDeviceTransport : IDeviceTransport
    {
        public PcEmulatorTransport Emulator { get; } = new();
        public ModbusDeviceTransport Modbus { get; } = new();
        public IDeviceTransport Active { get; private set; }
        public string ActiveModeName { get; private set; } = "Emulator";
        public DwinSerialTransport DwinRs485 { get; } = new();
        public bool IsConnected => Active.IsConnected;
        public BareMetalTelemetry LatestTelemetry => Active.LatestTelemetry;

        public SwitchableDeviceTransport() => Active = Emulator;

        public void Start() => Active.Start();

        public void UseEmulator()
        {
            Modbus.Stop();
            Active = Emulator;
            ActiveModeName = "Emulator";
			DwinRs485.Stop();
            Emulator.Start();
        }
        public void UseDwinRs485(string portName, bool testSweep, InstrumentState state)
        {
			//новое
            
            Modbus.Stop();
            DwinRs485.Stop();
            DwinRs485.PortName = portName.Trim();
            DwinRs485.TestSweepEnabled = testSweep;
            DwinRs485.BindState(state);
            Active = DwinRs485;
            ActiveModeName = "DWIN_RS485";
            DwinRs485.Start();
        }

        public void UseModbus(ModbusLinkMode mode, string endpoint, byte slaveId, bool swapWords, InstrumentState state)
        {
            Modbus.Stop();
            Modbus.Mode = mode;
            Modbus.Endpoint = endpoint;
            Modbus.SlaveId = slaveId;
            Modbus.SwapFloatWords = swapWords;
            Modbus.BindState(state);
            Active = Modbus;
            ActiveModeName = mode == ModbusLinkMode.Tcp ? "ModbusTCP" : "ModbusRTU";
			DwinRs485.Stop();
            Modbus.Start();
        }

        public void SendCommand(UiCommandPacket cmd) => Active.SendCommand(cmd);

        public void Dispose()
        {
            Emulator.Dispose();
            Modbus.Dispose();
			DwinRs485.Dispose();
        }
    }
}


