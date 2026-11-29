using System;
using System.Collections.Generic;

namespace Duit
{
    public enum InputMode
    {
        /// <summary>Мышь, тач, клавиатура ПК и физический пульт работают одновременно (режим отладки по умолчанию).</summary>
        Hybrid = 0,
        /// <summary>Строгий режим прибора (ФТЗ 1.2): клики мыши по экрану 1024x600 игнорируются.</summary>
        HardwareOnly = 1
    }

    public interface IModalInputReceiver
    {
        bool HandleAction(string action);
        bool HandleEncoder(int delta) => false;
    }

    public sealed class InputRouter
    {
        private readonly Stack<IModalInputReceiver> _modalStack = new();

        public InputMode Mode { get; set; } = InputMode.Hybrid;

        /// <summary>Блокировка энкодера по п. 1.2 ФТЗ (Результаты, Настройки, дистанционное управление).</summary>
        public bool EncoderLocked { get; set; }

        public event Action<string>? DefaultAction;
        public event Action<int>? DefaultEncoder;
        public event Action<InputMode>? ModeChanged;
        public event Action<string>? BlockedNotice;

        public bool HasModal => _modalStack.Count > 0;
        public bool IsPointerAllowed => Mode == InputMode.Hybrid;

        public void SetMode(InputMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        public void ToggleMode() => SetMode(Mode == InputMode.Hybrid ? InputMode.HardwareOnly : InputMode.Hybrid);

        public void PushModal(IModalInputReceiver receiver)
        {
            if (receiver != null) _modalStack.Push(receiver);
        }

        public void PopModal(IModalInputReceiver receiver)
        {
            if (_modalStack.Count == 0) return;
            if (ReferenceEquals(_modalStack.Peek(), receiver)) { _modalStack.Pop(); return; }

            var tmp = new Stack<IModalInputReceiver>();
            while (_modalStack.Count > 0)
            {
                var item = _modalStack.Pop();
                if (!ReferenceEquals(item, receiver)) tmp.Push(item);
            }
            while (tmp.Count > 0) _modalStack.Push(tmp.Pop());
        }

        public void DispatchAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return;
            if (_modalStack.Count > 0 && _modalStack.Peek().HandleAction(action)) return;
            DefaultAction?.Invoke(action);
        }

        public void DispatchEncoder(int delta)
        {
            if (delta == 0) return;
            if (_modalStack.Count > 0 && _modalStack.Peek().HandleEncoder(delta)) return;
            if (EncoderLocked)
            {
                BlockedNotice?.Invoke("Энкодер заблокирован в текущем разделе (ФТЗ п. 1.2)");
                return;
            }
            DefaultEncoder?.Invoke(delta);
        }

        public void NotifyBlocked(string reason)
        {
            if (!string.IsNullOrWhiteSpace(reason))
                BlockedNotice?.Invoke(reason);
        }
    }
}
