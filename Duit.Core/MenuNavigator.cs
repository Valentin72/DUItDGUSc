using System;
using System.Collections.Generic;
using System.Linq;

namespace Duit
{
    public class MenuNavigator
    {
        private AppUiConfiguration _config;
        private readonly CommandRegistry _commands;
        private readonly Stack<string> _history = new();

        public MenuNodeConfig CurrentNode { get; private set; } = new();
        public AppUiConfiguration Config => _config;
        public event Action<MenuNodeConfig>? NodeChanged;
        public event Action<string, Action>? ConfirmRequested;

        public MenuNavigator(AppUiConfiguration config, CommandRegistry commands)
        {
            _config = config;
            _commands = commands;
            NavigateTo(_config.InitialNodeId, pushHistory: false);
        }

        public void ReloadConfig(AppUiConfiguration newConfig)
        {
            string prevId = CurrentNode.Id;
            _config = newConfig;
            var target = _config.Nodes.FirstOrDefault(n => n.Id == prevId)
                         ?? _config.Nodes.FirstOrDefault(n => n.Id == _config.InitialNodeId)
                         ?? _config.Nodes.FirstOrDefault();
            if (target != null) { CurrentNode = target; NodeChanged?.Invoke(CurrentNode); }
        }

        public void NavigateTo(string nodeId, bool pushHistory = true)
        {
            if (nodeId == "BACK")
            {
                if (_history.Count > 0) NavigateTo(_history.Pop(), pushHistory: false);
                else if (!string.IsNullOrEmpty(CurrentNode.ParentNodeId)) NavigateTo(CurrentNode.ParentNodeId, pushHistory: false);
                return;
            }

            if (nodeId == "NEXT" || nodeId == "PREV")
            {
                string curParent = CurrentNode.ParentNodeId ?? "";
                var levelNodes = _config.Nodes.Where(n => (n.ParentNodeId ?? "") == curParent).ToList();
                if (levelNodes.Count <= 1) levelNodes = _config.Nodes.ToList();

                int idx = levelNodes.FindIndex(n => n.Id == CurrentNode.Id);
                if (idx >= 0 && levelNodes.Count > 1)
                {
                    int nextIdx = nodeId == "NEXT"
                        ? (idx + 1) % levelNodes.Count
                        : (idx - 1 + levelNodes.Count) % levelNodes.Count;
                    var targetNode = levelNodes.Skip(nextIdx).First();
                    NavigateTo(targetNode.Id, pushHistory);
                }
                return;
            }

            var next = _config.Nodes.FirstOrDefault(n => n.Id == nodeId);
            if (next == null) return;

            if (pushHistory && !string.IsNullOrEmpty(CurrentNode.Id) && CurrentNode.Id != next.Id)
                _history.Push(CurrentNode.Id);

            CurrentNode = next;
            NodeChanged?.Invoke(CurrentNode);
        }

        public void PressKey(SoftKeyId key)
        {
            if (!CurrentNode.SoftKeys.TryGetValue(key, out var binding)) return;
            Action exec = () =>
            {
                if (!string.IsNullOrWhiteSpace(binding.Action)) _commands.Invoke(binding.Action, binding.Param);
                if (!string.IsNullOrWhiteSpace(binding.NavigateTo)) NavigateTo(binding.NavigateTo);
            };
            if (!string.IsNullOrWhiteSpace(binding.ConfirmText) && ConfirmRequested != null)
                ConfirmRequested.Invoke(binding.ConfirmText, exec);
            else
                exec();
        }

        public SoftKeyConfig? GetKeyBinding(SoftKeyId key) =>
            CurrentNode.SoftKeys.TryGetValue(key, out var b) ? b : null;
    }
}

