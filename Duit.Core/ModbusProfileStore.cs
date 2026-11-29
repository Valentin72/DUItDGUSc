using System;
using System.IO;
using System.Text.Json;

namespace Duit
{
    public class ModbusConnectionProfile
    {
        public string Mode { get; set; } = "Emulator"; // Emulator, ModbusTCP, ModbusRTU
        public string Endpoint { get; set; } = "127.0.0.1:1502";
        public byte SlaveId { get; set; } = 1;
        public bool SwapFloatWords { get; set; } = false;
        public bool AutoConnect { get; set; } = false;
    }

    public static class ModbusProfileStore
    {
        //private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "modbus.json");
        private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "config", "modbus.json");

		private static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

        public static ModbusConnectionProfile Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<ModbusConnectionProfile>(File.ReadAllText(FilePath), Opts) ?? new();
            }
            catch { }
            return new ModbusConnectionProfile();
        }

        public static void Save(ModbusConnectionProfile profile)
        {
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(profile, Opts)); }
            catch { }
        }
    }
}
