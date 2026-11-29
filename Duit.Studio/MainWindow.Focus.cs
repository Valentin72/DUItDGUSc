using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;
using Duit;
using Duit.Widgets;

namespace UISeeker
{
    public interface IFocusableWidget
    {
        void SetFocused(bool focused);
        void OnEncoderDelta(int steps);
        void OnEncoderClick();
    }

    public partial class MainWindow
    {
        private int _focusedWidgetIndex = -1;

        private List<IFocusableWidget> GetFocusableWidgets() =>
            _activeWidgets.OfType<IFocusableWidget>().ToList();

        private void ResetFocusOnScreen()
        {
            var list = GetFocusableWidgets();
            _focusedWidgetIndex = list.Count > 0 ? 0 : -1;
            ApplyFocusVisuals(list);
        }

        private void MoveWidgetFocus(int dir)
        {
            var list = GetFocusableWidgets();
            if (list.Count == 0) return;
            _focusedWidgetIndex = (_focusedWidgetIndex + dir + list.Count) % list.Count;
            ApplyFocusVisuals(list);
        }

        private void ApplyFocusVisuals(List<IFocusableWidget> list)
        {
            for (int i = 0; i < list.Count; i++)
                list.ElementAt(i).SetFocused(i == _focusedWidgetIndex);
        }

        private bool HandleFocusAndEncoderKey(Key key)
        {
            var list = GetFocusableWidgets();
            if (list.Count == 0) return false;
            if (_focusedWidgetIndex < 0 || _focusedWidgetIndex >= list.Count) _focusedWidgetIndex = 0;
            var current = list.ElementAt(_focusedWidgetIndex);

            if (key == Key.Down || key == Key.Tab) { MoveWidgetFocus(1); return true; }
            if (key == Key.Up) { MoveWidgetFocus(-1); return true; }
            if (key == Key.Right || key == Key.OemPlus || key == Key.Add) { current.OnEncoderDelta(1); return true; }
            if (key == Key.Left || key == Key.OemMinus || key == Key.Subtract) { current.OnEncoderDelta(-1); return true; }
            if (key == Key.Enter) { current.OnEncoderClick(); return true; }
            return false;
        }

        public void SendHardwareEncoder(int delta, bool pressed = false)
        {
            var list = GetFocusableWidgets();
            if (list.Count == 0) return;
            if (_focusedWidgetIndex < 0 || _focusedWidgetIndex >= list.Count) _focusedWidgetIndex = 0;
            var current = list.ElementAt(_focusedWidgetIndex);
            if (delta != 0) current.OnEncoderDelta(delta);
            if (pressed) current.OnEncoderClick();
        }
    }
}
