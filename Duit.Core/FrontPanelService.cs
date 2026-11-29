using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public sealed partial class FrontPanelService : IDisposable
    {
        private readonly string _cfgPath;
        private readonly JsonSerializerOptions _jsonOpts = new() { WriteIndented = true };
        private StubI2cBus? _bus;
        private CancellationTokenSource? _pollCts;

        private ulong _prevInputsMask;
        private byte _prevEncAb = 0xFF;
        private int _encAccum;

        public FrontPanelConfig Config { get; private set; } = new();
        public StubI2cBus? Bus => _bus;
        public bool IsConnected => _bus?.IsConnected == true;

        // Текущее состояние всех входов (биты 0..47 матрица, 48 ENCSW, 49 GPIO1)
        public ulong CurrentInputsMask { get; private set; }
        // Состояния 14 двухцветных светодиодов (0..7 = 0x20, 8 = 0x21, 9..13 = 0x25)
        private const int BiLedCount = 14;
        public BiLedColor[] BiLeds { get; } = new BiLedColor[BiLedCount];

        // Доп. выходы
        public bool SingleLed0x25 { get; private set; }
        public bool Mt3608Enable { get; private set; } = true;
        public bool Lamp12VEnable { get; private set; }
        public byte EncoderRingMask { get; private set; } // 6 бит ENCL1..6
        public bool IsManualTestMode { get; set; }

        public event Action<int, bool>? InputChanged;          // (inputId 0..49, pressed)
        public event Action<int>? EncoderRotated;              // (-1 или +1)
        public event Action<string>? MappedActionTriggered;    // ("L1".."Tab5", "ENC+", "ENC-"...)
        public event Action<string>? StatusUpdated;

        public FrontPanelService(string fileName = "front_panel.json")
        {
            string configDir = Path.Combine(AppContext.BaseDirectory, "config");
            Directory.CreateDirectory(configDir);
            _cfgPath = Path.Combine(configDir, fileName);

            string legacyPath = Path.Combine(AppContext.BaseDirectory, fileName);
            if (!File.Exists(_cfgPath) && File.Exists(legacyPath))
                File.Move(legacyPath, _cfgPath);

            LoadConfig();
        }


        public void LoadConfig()
        {
            try
            {
                if (File.Exists(_cfgPath))
                    Config = JsonSerializer.Deserialize<FrontPanelConfig>(File.ReadAllText(_cfgPath), _jsonOpts) ?? new();
            }
            catch { Config = new FrontPanelConfig(); }
        }

        public void SaveConfig()
        {
            File.WriteAllText(_cfgPath, JsonSerializer.Serialize(Config, _jsonOpts));
            StatusUpdated?.Invoke("Конфигурация front_panel.json сохранена.");
        }

        public async Task ConnectAsync()
        {
            Disconnect();
            if (Config.TransportType == "LinuxI2c")
            {
                var lb = new StubI2cBus();
                lb.Open();
                _bus = lb;
            }
            else
            {
                var sb = new StubI2cBus();
                sb.Open(Config.PortOrDevice);
                await sb.RequestAsync(I2cOpCode.Ping, Array.Empty<byte>());
                _bus = sb;
            }

            await InitHardwareAsync();
            _pollCts = new CancellationTokenSource();
            _ = Task.Run(() => PollLoop(_pollCts.Token));
            StatusUpdated?.Invoke($"Подключено: {_bus.TransportName}");
        }

        public void Disconnect()
        {
            _pollCts?.Cancel();
            _bus?.Dispose();
            _bus = null;
            CurrentInputsMask = 0;
        }
    }
}

