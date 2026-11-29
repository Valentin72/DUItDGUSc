using System;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public enum LedState : byte
    {
        Off = 0,
        Green = 1,
        Red = 2,
        Yellow = 3,
        BlinkGreen = 4,
        BlinkRed = 5
    }

    /// <summary>
    /// Единый контракт драйвера передней панели (Serial-I2C мост, Linux /dev/i2c-X, виртуальный симулятор).
    /// UI и Core работают только через этот интерфейс.
    /// </summary>
    public interface IPanelDriver : IDisposable
    {
        string DriverName { get; }
        bool IsConnected { get; }
        ulong CurrentInputsMask { get; }

        event Action<int, bool>? KeyChanged;      // (bitIndex, isPressed)
        event Action<int>? EncoderRotated;        // (-1 или +1)
        event Action<string>? StatusChanged;

        Task ConnectAsync(PanelProfile profile, string portOrDevice, CancellationToken ct = default);
        void Disconnect();

        Task SetLedAsync(int ledIndex, LedState state, CancellationToken ct = default);
        Task SetAllLedsAsync(LedState state, CancellationToken ct = default);
        Task SetExtraOutputsAsync(bool singleLed, bool mt3608, bool lamp12V, byte encoderRingMask, CancellationToken ct = default);
    }
}
