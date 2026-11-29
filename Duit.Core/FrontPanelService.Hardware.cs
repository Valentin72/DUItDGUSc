using System;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public sealed partial class FrontPanelService
    {
        private async Task InitHardwareAsync()
        {
            if (_bus == null) return;
            await _bus.WriteAsync(Config.AddrLedBoard0x20, new byte[] { 0x02, 0xFF, 0xFF });
            await _bus.WriteAsync(Config.AddrLedBoard0x20, new byte[] { 0x06, 0x00, 0x00 });

            await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x02, 0xFF, 0x3F });
            await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x06, 0xFF, 0x00 });

            await _bus.WriteAsync(Config.AddrMisc0x25, new byte[] { 0x06, 0x01, 0x00 });
            await _bus.WriteAsync(Config.AddrEncoder0x26, new byte[] { 0x06, 0x07, 0x00 });

            await FlushAllOutputsAsync();
        }

        public async Task FlushAllOutputsAsync()
        {
            if (_bus == null || !_bus.IsConnected) return;

            ushort out20 = 0xFFFF;
            for (int i = 0; i < 8; i++)
            {
                if (BiLeds[i] == BiLedColor.Green) out20 &= (ushort)~(1 << (i * 2));
                else if (BiLeds[i] == BiLedColor.Red) out20 &= (ushort)~(1 << (i * 2 + 1));
            }
            await _bus.WriteAsync(Config.AddrLedBoard0x20, new byte[] { 0x02, (byte)(out20 & 0xFF), (byte)(out20 >> 8) });

            ushort out25 = 0x3FF0;
            if (SingleLed0x25) out25 |= (1 << 1);
            if (Mt3608Enable) out25 |= (1 << 2);
            if (Lamp12VEnable) out25 |= (1 << 3);

            for (int i = 0; i < 5; i++)
            {
                int basePin = 4 + i * 2;
                if (BiLeds[9 + i] == BiLedColor.Green) out25 &= (ushort)~(1 << basePin);
                else if (BiLeds[9 + i] == BiLedColor.Red) out25 &= (ushort)~(1 << (basePin + 1));
            }
            await _bus.WriteAsync(Config.AddrMisc0x25, new byte[] { 0x02, (byte)(out25 & 0xFF), (byte)(out25 >> 8) });

            ushort out26 = (ushort)((EncoderRingMask & 0x3F) << 3);
            if (EncoderRingMask != 0) out26 |= 0xFE00;
            await _bus.WriteAsync(Config.AddrEncoder0x26, new byte[] { 0x02, (byte)(out26 & 0xFF), (byte)(out26 >> 8) });
        }

        public async Task SetBiLedAsync(int index, BiLedColor color)
        {
            if (index is < 0 or >= 14) return;
            BiLeds[index] = color;
            await FlushAllOutputsAsync();
            if (index == 8 && _bus != null && _bus.IsConnected)
                await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x03, GetMatrixPort1Byte(-1) });
        }

        public Task SetExtraOutputAsync(bool singleLed, bool mt3608, bool lamp12v, byte ringMask)
        {
            SingleLed0x25 = singleLed;
            Mt3608Enable = mt3608;
            Lamp12VEnable = lamp12v;
            EncoderRingMask = ringMask;
            return FlushAllOutputsAsync();
        }

        private byte GetMatrixPort1Byte(int activeCol)
        {
            byte p1 = 0x3F;
            if (activeCol is >= 0 and < 6) p1 &= (byte)~(1 << activeCol);
            BiLedColor c8 = BiLeds[8];
            if (c8 == BiLedColor.Red) p1 |= (1 << 6);
            else if (c8 == BiLedColor.Green) p1 |= (1 << 7);
            return p1;
        }

        private async Task PollLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _bus != null && _bus.IsConnected)
            {
                try
                {
                    ulong nextInputs = 0;

                    for (int col = 0; col < 6; col++)
                    {
                        await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x03, GetMatrixPort1Byte(col) }, ct);
                        await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x00 }, ct);
                        byte[] r = await _bus.ReadAsync(Config.AddrMatrix0x21, 1, ct);
                        if (r.Length > 0)
                        {
                            byte rowsPressed = (byte)~r[0];
                            for (int row = 0; row < 8; row++)
                                if ((rowsPressed & (1 << row)) != 0)
                                    nextInputs |= (1UL << (row * 6 + col));
                        }
                    }
                    await _bus.WriteAsync(Config.AddrMatrix0x21, new byte[] { 0x03, GetMatrixPort1Byte(-1) }, ct);

                    await _bus.WriteAsync(Config.AddrMisc0x25, new byte[] { 0x00 }, ct);
                    byte[] b25 = await _bus.ReadAsync(Config.AddrMisc0x25, 1, ct);
                    if (b25.Length > 0 && (b25[0] & 0x01) == 0) nextInputs |= (1UL << 49);

                    await _bus.WriteAsync(Config.AddrEncoder0x26, new byte[] { 0x00 }, ct);
                    byte[] b26 = await _bus.ReadAsync(Config.AddrEncoder0x26, 1, ct);
                    if (b26.Length > 0)
                    {
                        byte encPort = b26[0];
                        if ((encPort & 0x04) == 0) nextInputs |= (1UL << 48);
                        DecodeEncoder((byte)(encPort & 0x03));
                    }

                    CurrentInputsMask = nextInputs;
                    for (int bit = 0; bit < 50; bit++)
                    {
                        bool now = (nextInputs & (1UL << bit)) != 0;
                        bool prev = (_prevInputsMask & (1UL << bit)) != 0;
                        if (now != prev)
                        {
                            InputChanged?.Invoke(bit, now);
                            if (now && Config.InputMap.TryGetValue(bit, out var act) && !string.IsNullOrEmpty(act))
                                MappedActionTriggered?.Invoke(act);
                        }
                    }
                    _prevInputsMask = nextInputs;
                }
                catch { }
                await Task.Delay(15, ct);
            }
        }

        private void DecodeEncoder(byte ab)
        {
            if (_prevEncAb == 0xFF) { _prevEncAb = ab; return; }
            if (ab == _prevEncAb) return;
            int idx = (_prevEncAb << 2) | ab;
            int step = idx switch { 0b0001 or 0b0111 or 0b1110 or 0b1000 => 1, 0b0010 or 0b1011 or 0b1101 or 0b0100 => -1, _ => 0 };
            _prevEncAb = ab;
            _encAccum += step;
            if (_encAccum >= 2) { _encAccum = 0; EncoderRotated?.Invoke(1); if (Config.InputMap.TryGetValue(51, out var a)) MappedActionTriggered?.Invoke(a); }
            else if (_encAccum <= -2) { _encAccum = 0; EncoderRotated?.Invoke(-1); if (Config.InputMap.TryGetValue(50, out var a)) MappedActionTriggered?.Invoke(a); }
        }

        public void Dispose() => Disconnect();
    }
}


