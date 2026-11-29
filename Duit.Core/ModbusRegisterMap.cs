using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Duit
{
    public class ModbusMapFile
    {
        public int Version { get; set; } = 1;
        public List<ModbusTagEntry> Registers { get; set; } = new();
    }

    public class ModbusTagEntry
    {
        public string Tag { get; set; } = "";
        public int Addr { get; set; }
        public string Kind { get; set; } = "holding"; // input, holding, coil, discrete
        public string Type { get; set; } = "uint16";  // float32, uint32, uint16, bool
        public string Access { get; set; } = "R";     // R, RW
        public string? Unit { get; set; }
        public string? Desc { get; set; }
        public int? DwinScale { get; set; }

        public int RegisterCount =>
            Type.Equals("float32", StringComparison.OrdinalIgnoreCase) ||
            Type.Equals("uint32", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
    }

    public static class ModbusRegisterLoader
    {
        public static List<ModbusTagEntry> Load(string fileName = "registers.yaml")
        {
            string[] paths = { fileName, Path.Combine(AppContext.BaseDirectory, fileName) };
            string? found = paths.FirstOrDefault(File.Exists);
            if (found != null)
            {
                try
                {
                    var des = new DeserializerBuilder()
                        .WithNamingConvention(CamelCaseNamingConvention.Instance)
                        .IgnoreUnmatchedProperties()
                        .Build();
                    var doc = des.Deserialize<ModbusMapFile>(File.ReadAllText(found));
                    if (doc?.Registers != null && doc.Registers.Count > 0)
                        return doc.Registers;
                }
                catch { }
            }

            return new List<ModbusTagEntry>
            {
                new() { Tag = "Voltage", Addr = 0x1000, Kind = "input", Type = "float32", Access = "R", Desc = "Напряжение Uвых" },
                new() { Tag = "Current", Addr = 0x1002, Kind = "input", Type = "float32", Access = "R", Desc = "Ток Iвых" },
                new() { Tag = "PsuVoltageSet", Addr = 0x2000, Kind = "holding", Type = "float32", Access = "RW", Desc = "Уставка U" },
                new() { Tag = "PsuEnabled", Addr = 0x0001, Kind = "coil", Type = "bool", Access = "RW", Desc = "Пуск/Стоп" }
            };
        }
    }
}
