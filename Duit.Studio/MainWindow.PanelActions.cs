using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Duit;

namespace UISeeker
{
    public partial class MainWindow
    {
        private bool _isMenuHidden;

        private void ToggleHardwareMenuPanels()
        {
            _isMenuHidden = !_isMenuHidden;
            bool vis = !_isMenuHidden;

            if (_keyButtons.TryGetValue(SoftKeyId.L1, out var l1) && l1.Parent is Control leftPanel)
                leftPanel.IsVisible = vis;
            if (_keyButtons.TryGetValue(SoftKeyId.R1, out var r1) && r1.Parent is Control rightPanel)
                rightPanel.IsVisible = vis;
            if (_keyButtons.TryGetValue(SoftKeyId.Tab1, out var t1) && t1.Parent is Control bottomPanel)
                bottomPanel.IsVisible = vis;
        }

        private void DispatchMappedHardwareAction(string act)
        {
            if (act.Length == 1 && char.IsDigit(act[0])) { InjectTextToFocused(act); return; }
            if (act == "DOT") { InjectTextToFocused("."); return; }

            if (Enum.TryParse<SoftKeyId>(act, ignoreCase: true, out var sk) && Enum.IsDefined(typeof(SoftKeyId), sk))
            {
                HandleSoftKey(sk);
                FlashSoftKeyVisual(sk);
                return;
            }

            TxtNodeTitle.Text = $"{_navigator.CurrentNode.Title}  [BTN: {act}]";

            if (act == "F11") { ToggleFullscreenMode(); return; }
            if (act == "F12") { OnToggleEditorClick(null, null); return; }
            if (act == "ToggleMenu") { ToggleHardwareMenuPanels(); return; }

            // hardware panel action dispatcher disabled
            {
                RenderCurrentNode();
                return;
            }

            Key? mappedKey = act switch
            {
                "BACKSPACE" => Key.Back,
                "ENTER" => Key.Enter,
                "UP" => Key.Up,
                "DOWN" => Key.Down,
                "LEFT" => Key.Left,
                "RIGHT" => Key.Right,
                _ => null
            };

            if (mappedKey.HasValue) RaiseKeyPress(mappedKey.Value);
        }

        private void InjectTextToFocused(string text)
        {
            if (FocusManager?.GetFocusedElement() is TextBox tb)
            {
                int caret = tb.CaretIndex;
                string cur = tb.Text ?? "";
                tb.Text = cur.Insert(Math.Clamp(caret, 0, cur.Length), text);
                tb.CaretIndex = Math.Clamp(caret + text.Length, 0, tb.Text.Length);
            }
        }

        private void RaiseKeyPress(Key key)
        {
            var target = FocusManager?.GetFocusedElement() as Interactive ?? this;
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key, Source = target });
        }

        private async void FlashSoftKeyVisual(SoftKeyId sk)
        {
            if (!_keyButtons.TryGetValue(sk, out var btn)) return;
            bool isBlue = btn.Classes.Contains("active");
            btn.Background = SolidColorBrush.Parse(isBlue ? "#1976D2" : "#2E3742");
            btn.BorderBrush = SolidColorBrush.Parse(isBlue ? "#64B5F6" : "#4B5563");
            await Task.Delay(110);
            btn.ClearValue(Button.BackgroundProperty);
            btn.ClearValue(Button.BorderBrushProperty);
            RefreshSoftKeyStates();
        }
    }
}
