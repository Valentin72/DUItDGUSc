using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    /// <summary>
    /// Виртуальный драйвер панели для отладки UX/UI и LED-правил на ПК без физического стенда.
    /// </summary>
    public sealed class VirtualPanelDriver : IPanelDriver
    {
        private readonly Dictionary<int, LedState> _leds = new();

        public string DriverName => "Virtual Simulator";
        public bool IsConnected { get; private set; }
        public ulong CurrentInputsMask { get; private set; }

        public IReadOnlyDictionary<int, LedState> Leds => _leds;

        public event Action<int, bool>? KeyChanged;
        public event Action<int>? EncoderRotated;
        public event Action<string>? StatusChanged;
        public event Action<int, LedState>? LedVisualChanged;

        public Task ConnectAsync(PanelProfile profile, string portOrDevice, CancellationToken ct = default)
        {
            IsConnected = true;
            CurrentInputsMask = 0;
            _leds.Clear();
            StatusChanged?.Invoke($"Симулятор панели активен ({profile.Name})");
            return Task.CompletedTask;
        }

        public void Disconnect()
        {
            IsConnected = false;
            CurrentInputsMask = 0;
            StatusChanged?.Invoke("Симулятор панели остановлен");
        }

        public void SimulateKey(int bit, bool pressed)
        {
            if (!IsConnected || bit < 0 || bit > 63) return;
            if (pressed) CurrentInputsMask |= (1UL << bit);
            else CurrentInputsMask &= ~(1UL << bit);
            KeyChanged?.Invoke(bit, pressed);
        }

        public void SimulateEncoder(int delta)
        {
            if (!IsConnected || delta == 0) return;
            EncoderRotated?.Invoke(delta > 0 ? 1 : -1);
        }

        public Task SetLedAsync(int ledIndex, LedState state, CancellationToken ct = default)
        {
            _leds[ledIndex] = state;
            LedVisualChanged?.Invoke(ledIndex, state);
            return Task.CompletedTask;
        }

        public Task SetAllLedsAsync(LedState state, CancellationToken ct = default)
        {
            foreach (var key in new List<int>(_leds.Keys))
            {
                _leds[key] = state;
                LedVisualChanged?.Invoke(key, state);
            }
            return Task.CompletedTask;
        }

        public Task SetExtraOutputsAsync(bool singleLed, bool mt3608, bool lamp12V, byte encoderRingMask, CancellationToken ct = default)
            => Task.CompletedTask;

        public void Dispose() => Disconnect();
    }
}
