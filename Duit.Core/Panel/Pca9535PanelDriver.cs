using System;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    /// <summary>
    /// Драйвер I2C-панели на базе PCA9535 (работает и поверх StubI2cBus, и поверх LinuxNativeI2cBus).
    /// Берёт адреса чипов и геометрию матрицы из PanelProfile, а не из жёстких констант UI.
    /// </summary>
    public sealed class Pca9535PanelDriver : IPanelDriver
    {
        private readonly bool _useLinuxNative;
        private StubI2cBus? _bus;
        private CancellationTokenSource? _pollCts;
        private PanelProfile _profile = PanelProfiles.Default;

        private byte _addrLed0 = 0x20;
        private byte _addrMatrix = 0x21;
        private byte _addrMisc = 0x25;
        private byte _addrEncoder = 0x26;

        private ulong _prevInputsMask;
        private byte _prevEncAb = 0xFF;
        private int _encAccum;

        private readonly LedState[] _leds = new LedState[14];
        private bool _singleLed;
        private bool _mt3608 = true;
        private bool _lamp12V;
        private byte _ringMask;

        public Pca9535PanelDriver(bool useLinuxNative = false)
        {
            _useLinuxNative = useLinuxNative;
        }

        public string DriverName => _bus?.TransportName ?? (_useLinuxNative ? "LinuxI2c" : "SerialI2c");
        public bool IsConnected => _bus?.IsConnected == true;
        public ulong CurrentInputsMask { get; private set; }

        public event Action<int, bool>? KeyChanged;
        public event Action<int>? EncoderRotated;
        public event Action<string>? StatusChanged;

        public async Task ConnectAsync(PanelProfile profile, string portOrDevice, CancellationToken ct = default)
        {
            Disconnect();
            _profile = profile;

            // Если в профиле есть секция Hardware — берём адреса оттуда (см. INTEGRATION_PATCHES.md)
            _addrLed0 = profile.Hardware?.LedBoardAddr ?? 0x20;
            _addrMatrix = profile.Hardware?.MatrixAddr ?? 0x21;
            _addrMisc = profile.Hardware?.MiscAddr ?? 0x25;
            _addrEncoder = profile.Hardware?.EncoderAddr ?? 0x26;

            if (_useLinuxNative)
            {
                var lb = new StubI2cBus();
                lb.Open();
                _bus = lb;
            }
            else
            {
                var sb = new StubI2cBus();
                sb.Open(portOrDevice);
                await sb.RequestAsync(I2cOpCode.Ping, Array.Empty<byte>(), ct);
                _bus = sb;
            }

            await InitChipsAsync(ct);
            _pollCts = new CancellationTokenSource();
            _ = Task.Run(() => PollLoopAsync(_pollCts.Token));
            StatusChanged?.Invoke($"Подключено: {DriverName} ({profile.Name})");
        }

        public void Disconnect()
        {
            _pollCts?.Cancel();
            _pollCts?.Dispose();
            _pollCts = null;
            _bus?.Dispose();
            _bus = null;
            CurrentInputsMask = 0;
            _prevInputsMask = 0;
            StatusChanged?.Invoke("Отключено");
        }

        public async Task SetLedAsync(int ledIndex, LedState state, CancellationToken ct = default)
        {
            if (ledIndex < 0 || ledIndex >= _leds.Length) return;
            _leds[ledIndex] = state;
            await FlushOutputsAsync(ct);
            if (ledIndex == 8 && _bus != null && _bus.IsConnected)
                await _bus.WriteAsync(_addrMatrix, new byte[] { 0x03, BuildMatrixPort1(-1) }, ct);
        }

        public async Task SetAllLedsAsync(LedState state, CancellationToken ct = default)
        {
            for (int i = 0; i < _leds.Length; i++) _leds[i] = state;
            await FlushOutputsAsync(ct);
            if (_bus != null && _bus.IsConnected)
                await _bus.WriteAsync(_addrMatrix, new byte[] { 0x03, BuildMatrixPort1(-1) }, ct);
        }

        public Task SetExtraOutputsAsync(bool singleLed, bool mt3608, bool lamp12V, byte encoderRingMask, CancellationToken ct = default)
        {
            _singleLed = singleLed;
            _mt3608 = mt3608;
            _lamp12V = lamp12V;
            _ringMask = encoderRingMask;
            return FlushOutputsAsync(ct);
        }

        private async Task InitChipsAsync(CancellationToken ct)
        {
            if (_bus == null) return;
            await _bus.WriteAsync(_addrLed0, new byte[] { 0x02, 0xFF, 0xFF }, ct);
            await _bus.WriteAsync(_addrLed0, new byte[] { 0x06, 0x00, 0x00 }, ct);
            await _bus.WriteAsync(_addrMatrix, new byte[] { 0x02, 0xFF, 0x3F }, ct);
            await _bus.WriteAsync(_addrMatrix, new byte[] { 0x06, 0xFF, 0x00 }, ct);
            await _bus.WriteAsync(_addrMisc, new byte[] { 0x06, 0x01, 0x00 }, ct);
            await _bus.WriteAsync(_addrEncoder, new byte[] { 0x06, 0x07, 0x00 }, ct);
            await FlushOutputsAsync(ct);
        }

        private async Task FlushOutputsAsync(CancellationToken ct)
        {
            if (_bus == null || !_bus.IsConnected) return;

            ushort out20 = 0xFFFF;
            for (int i = 0; i < 8; i++)
            {
                if (_leds[i] is LedState.Green or LedState.BlinkGreen) out20 &= (ushort)~(1 << (i * 2));
                else if (_leds[i] is LedState.Red or LedState.BlinkRed) out20 &= (ushort)~(1 << (i * 2 + 1));
                else if (_leds[i] == LedState.Yellow) out20 &= (ushort)~((1 << (i * 2)) | (1 << (i * 2 + 1)));
            }
            await _bus.WriteAsync(_addrLed0, new byte[] { 0x02, (byte)(out20 & 0xFF), (byte)(out20 >> 8) }, ct);

            ushort out25 = 0x3FF0;
            if (_singleLed) out25 |= (1 << 1);
            if (_mt3608) out25 |= (1 << 2);
            if (_lamp12V) out25 |= (1 << 3);

            for (int i = 0; i < 5; i++)
            {
                int basePin = 4 + i * 2;
                var st = _leds[9 + i];
                if (st is LedState.Green or LedState.BlinkGreen) out25 &= (ushort)~(1 << basePin);
                else if (st is LedState.Red or LedState.BlinkRed) out25 &= (ushort)~(1 << (basePin + 1));
                else if (st == LedState.Yellow) out25 &= (ushort)~((1 << basePin) | (1 << (basePin + 1)));
            }
            await _bus.WriteAsync(_addrMisc, new byte[] { 0x02, (byte)(out25 & 0xFF), (byte)(out25 >> 8) }, ct);

            ushort out26 = (ushort)((_ringMask & 0x3F) << 3);
            if (_ringMask != 0) out26 |= 0xFE00;
            await _bus.WriteAsync(_addrEncoder, new byte[] { 0x02, (byte)(out26 & 0xFF), (byte)(out26 >> 8) }, ct);
        }

        private byte BuildMatrixPort1(int activeCol)
        {
            byte p1 = 0x3F;
            if (activeCol is >= 0 and < 6) p1 &= (byte)~(1 << activeCol);
            var c8 = _leds[8];
            if (c8 is LedState.Green or LedState.BlinkGreen) p1 |= (1 << 6);
            else if (c8 is LedState.Red or LedState.BlinkRed) p1 |= (1 << 7);
            else if (c8 == LedState.Yellow) p1 |= (1 << 6) | (1 << 7);
            return p1;
        }

        private async Task PollLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _bus != null && _bus.IsConnected)
            {
                try
                {
                    ulong nextInputs = 0;
                    int cols = Math.Clamp(_profile.Matrix.Columns, 1, 6);
                    int rows = Math.Clamp(_profile.Matrix.Rows, 1, 8);

                    for (int col = 0; col < cols; col++)
                    {
                        await _bus.WriteAsync(_addrMatrix, new byte[] { 0x03, BuildMatrixPort1(col) }, ct);
                        await _bus.WriteAsync(_addrMatrix, new byte[] { 0x00 }, ct);
                        byte[] r = await _bus.ReadAsync(_addrMatrix, 1, ct);
                        if (r.Length > 0)
                        {
                            byte rowsPressed = (byte)~r[0];
                            for (int row = 0; row < rows; row++)
                                if ((rowsPressed & (1 << row)) != 0)
                                    nextInputs |= (1UL << (row * cols + col));
                        }
                    }
                    await _bus.WriteAsync(_addrMatrix, new byte[] { 0x03, BuildMatrixPort1(-1) }, ct);

                    await _bus.WriteAsync(_addrMisc, new byte[] { 0x00 }, ct);
                    byte[] b25 = await _bus.ReadAsync(_addrMisc, 1, ct);
                    if (b25.Length > 0 && (b25[0] & 0x01) == 0)
                        nextInputs |= (1UL << 49);

                    await _bus.WriteAsync(_addrEncoder, new byte[] { 0x00 }, ct);
                    byte[] b26 = await _bus.ReadAsync(_addrEncoder, 1, ct);
                    if (b26.Length > 0)
                    {
                        byte encPort = b26[0];
                        int pressBit = _profile.Encoder?.PressBit ?? 48;
                        if ((encPort & 0x04) == 0 && pressBit is >= 0 and <= 63)
                            nextInputs |= (1UL << pressBit);
                        DecodeEncoder((byte)(encPort & 0x03));
                    }

                    CurrentInputsMask = nextInputs;
                    int maxBit = Math.Max(50, _profile.MaxInputBit + 1);
                    for (int bit = 0; bit < maxBit; bit++)
                    {
                        bool now = (nextInputs & (1UL << bit)) != 0;
                        bool prev = (_prevInputsMask & (1UL << bit)) != 0;
                        if (now != prev)
                            KeyChanged?.Invoke(bit, now);
                    }
                    _prevInputsMask = nextInputs;
                }
                catch { }
                try { await Task.Delay(15, ct); } catch (OperationCanceledException) { break; }
            }
        }

        private void DecodeEncoder(byte ab)
        {
            if (_prevEncAb == 0xFF) { _prevEncAb = ab; return; }
            if (ab == _prevEncAb) return;
            int idx = (_prevEncAb << 2) | ab;
            int step = idx switch
            {
                0b0001 or 0b0111 or 0b1110 or 0b1000 => 1,
                0b0010 or 0b1011 or 0b1101 or 0b0100 => -1,
                _ => 0
            };
            _prevEncAb = ab;
            _encAccum += step;
            if (_encAccum >= 2) { _encAccum = 0; EncoderRotated?.Invoke(1); }
            else if (_encAccum <= -2) { _encAccum = 0; EncoderRotated?.Invoke(-1); }
        }

        public void Dispose() => Disconnect();
    }
}
