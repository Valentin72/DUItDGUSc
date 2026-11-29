using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Duit
{
    public static class PanelProfiles
    {
        public const string DefaultId = "generic_hmi";
        public static PanelProfile Default => LoadOrDefault(DefaultId);

        public static List<PanelProfile> LoadAll(string dir = "panels")
        {
            var list = new List<PanelProfile>();
            string[] dirs = { dir, Path.Combine(AppContext.BaseDirectory, dir) };
            string? found = dirs.FirstOrDefault(Directory.Exists);
            if (found != null)
            {
                var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                foreach (var f in Directory.GetFiles(found, "*.json"))
                {
                    try
                    {
                        var p = JsonSerializer.Deserialize<PanelProfile>(File.ReadAllText(f), opts);
                        if (p != null && !string.IsNullOrWhiteSpace(p.Id)) list.Add(p);
                    }
                    catch { }
                }
            }
            if (list.Count == 0) list.Add(CreateBuiltInIp7());
            return list;
        }

        public static PanelProfile LoadOrDefault(string? id, string dir = "panels")
        {
            var all = LoadAll(dir);
            return all.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? all.First();
        }

        public static PanelProfile CreateBuiltInIp7() => new()
        {
            Id = "generic_hmi",
            Name = "Generic Keypad (8x6 + 14 LED)",
            Matrix = new PanelMatrixDef { Rows = 8, Columns = 6 },
            Inputs = new()
            {
                new() { Bit = 0, Id = "L1", Label = "L1", Action = "L1" },
                new() { Bit = 1, Id = "L2", Label = "L2", Action = "L2" },
                new() { Bit = 2, Id = "L3", Label = "L3", Action = "L3" },
                new() { Bit = 3, Id = "L4", Label = "L4", Action = "L4" },
                new() { Bit = 4, Id = "L5", Label = "L5", Action = "L5" },
                new() { Bit = 6, Id = "R1", Label = "R1", Action = "R1" },
                new() { Bit = 7, Id = "R2", Label = "R2", Action = "R2" },
                new() { Bit = 8, Id = "R3", Label = "R3", Action = "R3" },
                new() { Bit = 9, Id = "R4", Label = "R4", Action = "R4" },
                new() { Bit = 10, Id = "R5", Label = "R5", Action = "R5" },
                new() { Bit = 12, Id = "Tab1", Label = "Tab1", Action = "Tab1" },
                new() { Bit = 13, Id = "Tab2", Label = "Tab2", Action = "Tab2" },
                new() { Bit = 14, Id = "Tab3", Label = "Tab3", Action = "Tab3" },
                new() { Bit = 15, Id = "Tab4", Label = "Tab4", Action = "Tab4" },
                new() { Bit = 16, Id = "Tab5", Label = "Tab5", Action = "Tab5" },
                new() { Bit = 48, Id = "ENCSW", Label = "Энкодер", Action = "ENTER" }
            },
            Leds = Enumerable.Range(0, 14).Select(i => new PanelLedDef { Index = i, Id = $"LED{i}", Label = $"LED {i}" }).ToList()
        };
    }

    public class PanelProfile
    {
        public string Id { get; set; } = "generic_hmi";
        public string Name { get; set; } = "";
        public PanelHardwareDef? Hardware { get; set; }
        public PanelMatrixDef Matrix { get; set; } = new();
        public List<PanelMatrixV3Def> Matrices { get; set; } = new();
        public List<PanelInputDef> Inputs { get; set; } = new();
        public List<PanelDirectInputV3Def> DirectInputs { get; set; } = new();
        public PanelEncoderDef? Encoder { get; set; }
        public List<PanelLedDef> Leds { get; set; } = new();
        public List<PanelOutputV3Def> Outputs { get; set; } = new();

        public int MaxInputBit => Math.Max(51, AllEffectiveInputs().Select(i => i.Bit).DefaultIfEmpty(50).Max());
        public List<PanelLedDef> AllEffectiveLeds()
        {
            if (Leds.Count > 0) return Leds;
            if (Outputs.Count > 0)
            {
                return Outputs.Select((o, idx) => new PanelLedDef
                {
                    Index = idx,
                    Id = string.IsNullOrWhiteSpace(o.Id) ? $"LED{idx}" : o.Id,
                    Label = string.IsNullOrWhiteSpace(o.Label) ? $"LED {idx}" : o.Label
                }).ToList();
            }
            return Enumerable.Range(0, 14)
                .Select(i => new PanelLedDef { Index = i, Id = $"LED{i}", Label = $"LED {i}" })
                .ToList();
        }

        public Dictionary<int, string> BuildInputMap() =>
            AllEffectiveInputs()
                .Where(i => !string.IsNullOrWhiteSpace(i.Action))
                .GroupBy(i => i.Bit)
                .ToDictionary(g => g.Key, g => g.First().Action!);

        public List<PanelInputDef> AllEffectiveInputs()
        {
            if (Inputs.Count > 0) return Inputs;
            var res = new List<PanelInputDef>();
            foreach (var m in Matrices)
                foreach (var b in m.Bindings)
                    res.Add(new PanelInputDef { Bit = b.Bit, Id = b.Action, Label = b.Action, Action = b.Action });
            foreach (var d in DirectInputs)
                res.Add(new PanelInputDef { Bit = 49, Id = d.Id, Label = d.Id, Action = d.Action });
            if (Encoder is { Enabled: true })
                res.Add(new PanelInputDef { Bit = Encoder.PressBit, Id = "ENCSW", Label = "ENCSW", Action = Encoder.PressAction });
            return res;
        }
    }

    public class PanelHardwareDef
    {
        public string ChipType { get; set; } = "PCA9535";
        public byte LedBoardAddr { get; set; } = 0x20;
        public byte MatrixAddr { get; set; } = 0x21;
        public byte MiscAddr { get; set; } = 0x25;
        public byte EncoderAddr { get; set; } = 0x26;
    }

    public class PanelMatrixDef { public int Rows { get; set; } = 8; public int Columns { get; set; } = 6; }
    public class PanelMatrixV3Def { public int Rows { get; set; } = 8; public int Cols { get; set; } = 6; public List<PanelBindingV3Def> Bindings { get; set; } = new(); }
    public class PanelBindingV3Def { public int Bit { get; set; } public string Action { get; set; } = ""; }
    public class PanelDirectInputV3Def { public string Id { get; set; } = ""; public int Pin { get; set; } public string Action { get; set; } = ""; }
    public class PanelInputDef { public int Bit { get; set; } public string Id { get; set; } = ""; public string Label { get; set; } = ""; public string? Action { get; set; } }
    public class PanelEncoderDef { public bool Enabled { get; set; } = true; public int PressBit { get; set; } = 48; public string? PressAction { get; set; } = "ENTER"; }
    public class PanelLedDef { public int Index { get; set; } public string Id { get; set; } = ""; public string Label { get; set; } = ""; }
    public class PanelOutputV3Def { public string Id { get; set; } = ""; public string Label { get; set; } = ""; }
}
