using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public sealed partial class IoPanelController : IDisposable
    {
        private readonly string _cfgPath;
        private readonly JsonSerializerOptions _jsonOpts = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private StubI2cBus? _bus;
        private CancellationTokenSource? _pollCts;
        private ushort _prevButtons;
        private ushort _lastAutoLedMask;

        public IoPanelConfig Config { get; private set; } = new();
        public StubI2cBus? Bus => _bus;
        public bool IsConnected => _bus?.IsConnected == true;
        public ushort CurrentButtonMask { get; private set; }
        public ushort CurrentLedMask { get; private set; }
        public bool IsManualLedTestMode { get; set; }

        public event Action<int, bool>? PhysicalButtonChanged;
        public event Action<string>? MappedActionTriggered;
        public event Action<string>? Log;

        public IoPanelController(string fileName = "io_mapping.json")
        {
            _cfgPath = Path.Combine(AppContext.BaseDirectory, fileName);
            LoadConfig();
        }

        public void LoadConfig()
        {
            try
            {
                if (File.Exists(_cfgPath))
                    Config = JsonSerializer.Deserialize<IoPanelConfig>(File.ReadAllText(_cfgPath), _jsonOpts) ?? new();
            }
            catch { Config = new IoPanelConfig(); }
        }

        public void SaveConfig()
        {
            File.WriteAllText(_cfgPath, JsonSerializer.Serialize(Config, _jsonOpts));
            Log?.Invoke("Конфигурация io_mapping.json сохранена.");
        }

        public async Task ConnectAsync()
        {
            Disconnect();
            if (Config.TransportType == "LinuxI2c")
            {
                var linuxBus = new StubI2cBus();
                linuxBus.Open();
                _bus = linuxBus;
            }
            else
            {
                var serialBus = new StubI2cBus();
                serialBus.Open(Config.PortOrDevice);
                await serialBus.RequestAsync(I2cOpCode.Ping, Array.Empty<byte>());
                _bus = serialBus;
            }

            await InitChipsAsync();
            _pollCts = new CancellationTokenSource();
            _ = Task.Run(() => PollButtonsLoop(_pollCts.Token));
            Log?.Invoke($"Подключено: {_bus.TransportName}");
        }

        public void Disconnect()
        {
            _pollCts?.Cancel();
            _bus?.Dispose();
            _bus = null;
            CurrentButtonMask = 0;
        }
    }
}
