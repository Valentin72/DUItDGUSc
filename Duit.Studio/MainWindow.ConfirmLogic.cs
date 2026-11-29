using System;
using Avalonia.Controls;
using Duit;

namespace UISeeker
{
    public partial class MainWindow
    {
        private void HandleConfirmRequest(string msg, Action act)
        {
            var binding = _lastPressedSoftKey.HasValue ? _navigator.GetKeyBinding(_lastPressedSoftKey.Value) : null;

            if (binding?.Action?.Equals("TogglePsu", StringComparison.OrdinalIgnoreCase) == true)
            {
                act();
                return;
            }

            if (!string.IsNullOrWhiteSpace(binding?.ConfirmWhen) && !EvaluateCondition(binding.ConfirmWhen))
            {
                act();
                return;
            }

            if (this.Content is Panel rootP)
                ConfirmOverlay.Show(rootP, _inputRouter, msg, _lastPressedSoftKey, act);
            else
                act();
        }
    }
}
