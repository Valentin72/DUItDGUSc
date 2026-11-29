using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Duit
{
    public class ConfigService : IDisposable
    {
        private readonly string _filePath;
        private readonly FileSystemWatcher _watcher;
        private readonly JsonSerializerOptions _jsonOptions;
        private readonly SynchronizationContext? _uiContext;
        private CancellationTokenSource? _debounceCts;
        private bool _isInternalSave = false;

        public string ActiveFilePath => _filePath;
        public AppUiConfiguration CurrentConfig { get; private set; } = new();
        public event Action<AppUiConfiguration>? OnConfigReloaded;

               public ConfigService(string fileName = "ui_layout.json")
        {
            _uiContext = SynchronizationContext.Current;
            string configDir = Path.Combine(AppContext.BaseDirectory, "config");
            Directory.CreateDirectory(configDir);
            Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "profiles"));

            _filePath = Path.Combine(configDir, fileName);
            string legacyPath = Path.Combine(AppContext.BaseDirectory, fileName);
            if (!File.Exists(_filePath) && File.Exists(legacyPath))
                File.Move(legacyPath, _filePath);

            _jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                Converters = { new JsonStringEnumConverter() }
            };

            if (!File.Exists(_filePath))
            {
                CurrentConfig = DefaultUiPresets.CreateCombinedInstrumentPreset();
                Save(CurrentConfig);
            }
            else
            {
                LoadFromFile();
            }

            _watcher = new FileSystemWatcher(configDir, Path.GetFileName(_filePath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            _watcher.Changed += OnFileChanged;
        }


        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            if (_isInternalSave) return;
            _debounceCts?.Cancel();
            _debounceCts = new CancellationTokenSource();
            var token = _debounceCts.Token;

            Task.Delay(100, token).ContinueWith(t =>
            {
                if (t.IsCanceled) return;
                void Reload() { if (LoadFromFile()) OnConfigReloaded?.Invoke(CurrentConfig); }
                if (_uiContext != null) _uiContext.Post(_ => Reload(), null); else Reload();
            }, TaskScheduler.Default);
        }

        public bool LoadFromFile()
        {
            try
            {
                using var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(fs, _jsonOptions);
                if (cfg != null && cfg.Nodes.Count > 0) { CurrentConfig = cfg; return true; }
            }
            catch { }
            return false;
        }

        public void Save(AppUiConfiguration config)
        {
            try
            {
                _isInternalSave = true;
                CurrentConfig = config;
                File.WriteAllText(_filePath, JsonSerializer.Serialize(config, _jsonOptions));
            }
            finally
            {
                Task.Delay(150).ContinueWith(_ => _isInternalSave = false);
            }
        }

        public void Dispose() { _debounceCts?.Cancel(); _watcher.Dispose(); }
    }
}
