using System;
using System.Runtime.InteropServices;

namespace Duit
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BareMetalTelemetry
    {
        public float MainTrueRms;
        public float MainFirstHarmonic;
        public float MainMeanRectified;
        public float ThirdHarmonicPct;
        public float Frequency;
        public float PhaseUoutIout;
        public float PhaseIoutExt;
        public float PhaseUoutExt;
        public float RefVoltageUout;
        public float RefCurrentIout;

        // Новые поля для комбинированного прибора (БП + Тестер реле)
        public float PsuActualVoltage;
        public float PsuActualCurrent;
        public float RelayTimeMs;
        public byte RelayContactState;  // 0: Разомкнуто, 1: Замкнуто

        public byte StatusFlags;        // Бит 0: OL, Бит 1: Нет синхр., Бит 2: Режим CC у БП
        public uint PacketCounter;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct UiCommandPacket
    {
        public byte TerminalId;
        public byte RangeIndex;
        public byte DetectorMode;
        public float OffsetI01;
        public float PhaseI01;
        public float OffsetU2;
        public float PhaseU2;

        // Новые команды управления БП и реле
        public float PsuTargetVoltage;
        public float PsuTargetCurrent;
        public byte PsuOutputEnable;
        public byte RelayTestCommand;   // 0: Стоп, 1: Тест срабатывания, 2: Тест возврата
    }

    public interface IDeviceTransport : IDisposable
    {
        bool IsConnected { get; }
        BareMetalTelemetry LatestTelemetry { get; }
        void Start();
        void SendCommand(UiCommandPacket cmd);
    }
}
