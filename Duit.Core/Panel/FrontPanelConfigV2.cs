using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Duit
{
    public enum LedRuleOperator
    {
        Equal,
        NotEqual,
        Greater,
        GreaterOrEqual,
        Less,
        LessOrEqual
    }

    public sealed class LedRule
    {
        public int LedIndex { get; set; }
        public string LedId { get; set; } = "";
        public string Tag { get; set; } = "";
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public LedRuleOperator Operator { get; set; } = LedRuleOperator.Greater;
        public double Threshold { get; set; } = 0.5;
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public LedState Color { get; set; } = LedState.Green;
        public bool Blink { get; set; } = false;
        public bool Enabled { get; set; } = true;
    }

    public sealed class ProfileBindingSet
    {
        /// <summary>Переопределения «бит входа -> логическое действие» поверх дефолта профиля.</summary>
        public Dictionary<int, string> KeyBindings { get; set; } = new();

        /// <summary>Декларативные правила индикации светодиодов от тегов InstrumentState.</summary>
        public List<LedRule> LedRules { get; set; } = new();
    }

    /// <summary>
    /// Единый файл конфигурации передних панелей (frontpanel.json, v2).
    /// Хранит привязки отдельно под каждый profileId, чтобы смена пульта не затирала настройки.
    /// </summary>
    public sealed class FrontPanelConfigV2
    {
        public int SchemaVersion { get; set; } = 2;
        public string ActiveProfileId { get; set; } = PanelProfiles.DefaultId;
        public string TransportType { get; set; } = "Serial"; // Serial | Virtual | LinuxI2c
        public string PortOrDevice { get; set; } = "COM18";
        public bool AutoConnect { get; set; } = false;

        public Dictionary<string, ProfileBindingSet> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public ProfileBindingSet GetOrCreateProfileSet(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
                profileId = PanelProfiles.DefaultId;

            if (!Profiles.TryGetValue(profileId, out var set))
            {
                set = new ProfileBindingSet();
                Profiles[profileId] = set;
            }
            return set;
        }
    }

    public static class AtomicFileWriter
    {
        /// <summary>
        /// Атомарная запись файла: сначала во временный .tmp в той же папке, затем замена.
        /// Защищает конфиги от обнуления при сбое питания или аварийном закрытии.
        /// </summary>
        public static void WriteAllTextAtomic(string path, string content)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmp, path, overwrite: true);
        }
    }

    public static class FrontPanelConfigStore
    {
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static FrontPanelConfigV2 LoadOrMigrate(string pathV2, string? legacyPath = null)
        {
            if (File.Exists(pathV2))
            {
                try
                {
                    var cfg = JsonSerializer.Deserialize<FrontPanelConfigV2>(File.ReadAllText(pathV2), JsonOpts);
                    if (cfg != null)
                        return cfg;
                }
                catch { }
            }

            // Автоматическая миграция со старого front_panel.json
            if (!string.IsNullOrWhiteSpace(legacyPath) && File.Exists(legacyPath))
            {
                try
                {
                    var old = JsonSerializer.Deserialize<FrontPanelConfig>(File.ReadAllText(legacyPath), JsonOpts);
                    if (old != null)
                    {
                        var migrated = new FrontPanelConfigV2
                        {
                            ActiveProfileId = string.IsNullOrWhiteSpace(old.ProfileId) ? PanelProfiles.DefaultId : old.ProfileId,
                            TransportType = string.IsNullOrWhiteSpace(old.TransportType) ? "Serial" : old.TransportType,
                            PortOrDevice = string.IsNullOrWhiteSpace(old.PortOrDevice) ? "COM18" : old.PortOrDevice,
                            AutoConnect = old.AutoConnect
                        };
                        var set = migrated.GetOrCreateProfileSet(migrated.ActiveProfileId);
                        foreach (var kv in old.InputMapOverrides)
                            set.KeyBindings[kv.Key] = kv.Value;

                        MigrateLegacyLedDict(set.LedRules, old.GreenConditionMap, LedState.Green);
                        MigrateLegacyLedDict(set.LedRules, old.RedConditionMap, LedState.Red);
                        return migrated;
                    }
                }
                catch { }
            }

            return new FrontPanelConfigV2();
        }

        public static void Save(string pathV2, FrontPanelConfigV2 config)
        {
            config.SchemaVersion = 2;
            string json = JsonSerializer.Serialize(config, JsonOpts);
            AtomicFileWriter.WriteAllTextAtomic(pathV2, json);
        }

        private static void MigrateLegacyLedDict(List<LedRule> target, Dictionary<int, string> map, LedState color)
        {
            foreach (var kv in map)
            {
                if (TryParseLegacyCondition(kv.Value, out string tag, out var op, out double threshold))
                {
                    target.Add(new LedRule
                    {
                        LedIndex = kv.Key,
                        LedId = $"LED{kv.Key}",
                        Tag = tag,
                        Operator = op,
                        Threshold = threshold,
                        Color = color,
                        Enabled = true
                    });
                }
            }
        }

        public static bool TryParseLegacyCondition(string? expr, out string tag, out LedRuleOperator op, out double threshold)
        {
            tag = "";
            op = LedRuleOperator.Equal;
            threshold = 0;
            if (string.IsNullOrWhiteSpace(expr)) return false;

            string[] ops = { ">=", "<=", "!=", "==", ">", "<" };
            foreach (var token in ops)
            {
                int idx = expr.IndexOf(token, StringComparison.Ordinal);
                if (idx <= 0) continue;

                tag = expr.Substring(0, idx).Trim();
                string rhs = expr.Substring(idx + token.Length).Trim();
                op = token switch
                {
                    ">=" => LedRuleOperator.GreaterOrEqual,
                    "<=" => LedRuleOperator.LessOrEqual,
                    "!=" => LedRuleOperator.NotEqual,
                    "==" => LedRuleOperator.Equal,
                    ">" => LedRuleOperator.Greater,
                    _ => LedRuleOperator.Less
                };

                if (rhs.Equals("true", StringComparison.OrdinalIgnoreCase)) { threshold = 1; return true; }
                if (rhs.Equals("false", StringComparison.OrdinalIgnoreCase)) { threshold = 0; return true; }
                if (double.TryParse(rhs, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out threshold))
                    return true;
            }
            return false;
        }
    }
}
