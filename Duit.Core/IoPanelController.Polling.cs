using System;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public sealed partial class IoPanelController
    {
        private async Task InitChipsAsync()
        {
            if (_bus == null) return;
            if (Config.ButtonsChip == ExpanderChipType.Pca9535_16Bit)
                try { await _bus.WriteAsync(Config.ButtonsI2cAddr, new byte[] { 0x06, 0xFF, 0xFF }); } catch { }

            if (_bus is StubI2cBus sb && Config.UseAdapterFirmwareLedCmd)
            {
                await sb.SetLedsAsync(0);
                await sb.SetPwmAsync(Config.DefaultBrightnessPct);
            }
            else if (Config.LedsChip == ExpanderChipType.Pca9535_16Bit)
            {
                try { await _bus.WriteAsync(Config.LedsI2cAddr, new byte[] { 0x06, 0x00, 0x00 }); } catch { }
            }
        }

        public async Task SetLedMaskAsync(ushort mask)
        {
            CurrentLedMask = mask;
            if (_bus == null || !_bus.IsConnected) return;
            try
            {
                if (_bus is StubI2cBus sb && Config.UseAdapterFirmwareLedCmd)
                    await sb.SetLedsAsync(mask);
                else if (Config.LedsChip == ExpanderChipType.Pca9535_16Bit)
                    await _bus.WriteAsync(Config.LedsI2cAddr, new byte[] { 0x02, (byte)(mask & 0xFF), (byte)(mask >> 8) });
                else
                    await _bus.WriteAsync(Config.LedsI2cAddr, new byte[] { (byte)(mask & 0xFF) });
            }
            catch (Exception ex) { Log?.Invoke($"Ошибка записи LED: {ex.Message}"); }
        }

        public Task SetSingleLedAsync(int pin, bool on)
        {
            ushort next = on ? (ushort)(CurrentLedMask | (1 << pin)) : (ushort)(CurrentLedMask & ~(1 << pin));
            return SetLedMaskAsync(next);
        }

        public void SyncAutoLeds(InstrumentState state, string currentNodeId)
        {
            if (IsManualLedTestMode || !IsConnected) return;
            ushort mask = 0;
            foreach (var kvp in Config.LedConditionMap)
            {
                if (kvp.Key is >= 0 and < 16 && state.EvaluateCondition(kvp.Value, currentNodeId))
                    mask |= (ushort)(1 << kvp.Key);
            }
            if (mask != _lastAutoLedMask)
            {
                _lastAutoLedMask = mask;
                _ = SetLedMaskAsync(mask);
            }
        }

        private async Task PollButtonsLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _bus != null && _bus.IsConnected)
            {
                try
                {
                    ushort raw = 0;
                    if (Config.ButtonsChip == ExpanderChipType.Pca9535_16Bit)
                    {
                        await _bus.WriteAsync(Config.ButtonsI2cAddr, new byte[] { 0x00 }, ct);
                        var bytes = await _bus.ReadAsync(Config.ButtonsI2cAddr, 2, ct);
                        if (bytes.Length >= 2) raw = (ushort)(bytes[0] | (bytes[1] << 8));
                    }
                    else
                    {
                        var bytes = await _bus.ReadAsync(Config.ButtonsI2cAddr, 1, ct);
                        if (bytes.Length >= 1) raw = bytes[0];
                    }

                    ushort pressed = Config.ButtonsActiveLow ? (ushort)~raw : raw;
                    if (Config.ButtonsChip == ExpanderChipType.Pcf8574_8Bit) pressed &= 0x00FF;
                    CurrentButtonMask = pressed;

                    for (int bit = 0; bit < 16; bit++)
                    {
                        bool nowOn = (pressed & (1 << bit)) != 0;
                        bool wasOn = (_prevButtons & (1 << bit)) != 0;
                        if (nowOn != wasOn)
                        {
                            PhysicalButtonChanged?.Invoke(bit, nowOn);
                            if (nowOn && Config.ButtonMap.TryGetValue(bit, out var action) && !string.IsNullOrWhiteSpace(action))
                                MappedActionTriggered?.Invoke(action);
                        }
                    }
                    _prevButtons = pressed;
                }
                catch { }
                await Task.Delay(30, ct);
            }
        }

        public void Dispose() => Disconnect();
    }
}
