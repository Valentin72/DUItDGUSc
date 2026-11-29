using System.Collections.Generic;

namespace Duit
{
    public enum HwTransportKind { SerialUartI2c, LinuxNativeI2c, ModbusRegisters }
    public enum HwControlKind { Button, MatrixButton, Encoder, ToggleSwitch, SingleLed, BiColorLed, RgbLed, PwmBacklight, AnalogGauge }

    public class HardwareElementDef
    {
        public string Id { get; set; } = "";               // Например: "BTN_START", "ENC_MAIN", "LED_ALARM"
        public string Label { get; set; } = "";            // Подпись на панели: "ПУСК", "Энкодер", "Авария"
        public HwControlKind Kind { get; set; }            // Тип элемента
        public string Group { get; set; } = "Основная";    // Вкладка или группа: "Кнопки", "Индикация", "Силовая"

        // Адресация (работает и для I2C-расширителей, и для Modbus-тегов)
        public byte I2cAddr { get; set; }                  // Например: 0x20, 0x21
        public int PinOrBit { get; set; }                  // Бит порта или индекс в матрице
        public string? BoundTagOrAction { get; set; }      // Действие UI ("L1", "TogglePsu") или тег ("PsuEnabled==1")
    }

    public class HardwarePanelProfile
    {
        public string ProfileName { get; set; } = "ИП-7 (Стандарт)";
        public HwTransportKind Transport { get; set; } = HwTransportKind.SerialUartI2c;
        public string Endpoint { get; set; } = "COM18";
        public List<HardwareElementDef> Elements { get; set; } = new();
    }
}
