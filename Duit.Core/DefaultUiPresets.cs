using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Duit
{
    public static class DefaultUiPresets
    {
        public static AppUiConfiguration CreateCombinedInstrumentPreset()
        {
            string demoPath = Path.Combine(AppContext.BaseDirectory, "config", "dwin_dmg10600k070_1024x600.json");
            if (File.Exists(demoPath))
            {
                try
                {
                    var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
                    var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(demoPath), opts);
                    if (cfg != null && cfg.Nodes.Count > 0) return cfg;
                }
                catch { }
            }
            return new AppUiConfiguration
            {
                InitialNodeId = "dwin.splash",
                ScreenWidth = 1024,
                ScreenHeight = 600,
                DeviceName = "DUItDGUSc HMI",
                Nodes = { new MenuNodeConfig { Id = "dwin.splash", Title = "1. SPLASH — DMG10600K070_03WN" } }
            };
        }
    }
}