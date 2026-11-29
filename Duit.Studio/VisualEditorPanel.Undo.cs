using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Duit;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private readonly Stack<string> _undoStack = new();

        private void PushUndo()
        {
            var opts = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
            _undoStack.Push(JsonSerializer.Serialize(_navigator.Config, opts));
        }

        private void Undo()
        {
            if (_undoStack.Count == 0) return;
            var opts = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
            var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(_undoStack.Pop(), opts);
            if (cfg != null) { _navigator.ReloadConfig(cfg); LoadNodeData(); }
        }
    }
}
