using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Duit;

namespace UISeeker
{
    /// <summary>
    /// Живой оверлей подтверждения опасных действий (заменяет мёртвую ветку CS0162/CS0649).
    /// Работает гибридно: мышью, клавиатурой ПК и физическим пультом (Enter или повтор клавиши).
    /// </summary>
    public sealed class ConfirmOverlay : Border, IModalInputReceiver
    {
        private readonly Panel _host;
        private readonly InputRouter _router;
        private readonly string? _repeatKeyName;
        private readonly Action _onConfirm;

        private ConfirmOverlay(Panel host, InputRouter router, string message, SoftKeyId? triggerKey, Action onConfirm)
        {
            _host = host;
            _router = router;
            _repeatKeyName = triggerKey?.ToString();
            _onConfirm = onConfirm;

            Background = SolidColorBrush.Parse("#B8000000");
            Focusable = true;
            ZIndex = 1005;
            Grid.SetRowSpan(this, 20);
            Grid.SetColumnSpan(this, 20);

            string hint = _repeatKeyName != null ? $" / {_repeatKeyName}" : "";
            var btnYes = new Button { Content = $"Подтвердить [Enter{hint}]", FontWeight = FontWeight.Bold, Padding = new Thickness(16, 8), Foreground = Brushes.White };
            btnYes[!Button.BackgroundProperty] = this.GetResourceObservable("UiSoftKeyDangerBg").ToBinding();
            btnYes.Click += (_, _) => ConfirmAndClose();

            var btnNo = new Button { Content = "Отмена [Esc]", Padding = new Thickness(14, 8) };
            btnNo.Click += (_, _) => Close();

            var title = new TextBlock { Text = "ПОДТВЕРЖДЕНИЕ ДЕЙСТВИЯ", FontSize = 14, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            title[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiWarning").ToBinding();

            var msgLbl = new TextBlock { Text = message, FontSize = 15, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
            msgLbl[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiTextPrimary").ToBinding();

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 12, Children = { btnYes, btnNo } };
            var card = new Border
            {
                Width = 420,
                Padding = new Thickness(18),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel { Spacing = 14, Children = { title, msgLbl, row } }
            };
            card[!Border.BackgroundProperty] = this.GetResourceObservable("UiBgCard").ToBinding();
            card[!Border.BorderBrushProperty] = this.GetResourceObservable("UiDanger").ToBinding();
            card[!Border.CornerRadiusProperty] = this.GetResourceObservable("UiCornerRadius").ToBinding();

            Child = card;
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; ConfirmAndClose(); }
                else if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            };
        }

        public static void Show(Panel host, InputRouter router, string message, SoftKeyId? triggerKey, Action onConfirm)
        {
            var ov = new ConfirmOverlay(host, router, message, triggerKey, onConfirm);
            host.Children.Add(ov);
            router.PushModal(ov);
            Dispatcher.UIThread.Post(() => ov.Focus(), DispatcherPriority.Input);
        }

        public bool HandleAction(string action)
        {
            if (action.Equals("ENTER", StringComparison.OrdinalIgnoreCase) ||
                (_repeatKeyName != null && action.Equals(_repeatKeyName, StringComparison.OrdinalIgnoreCase)))
            {
                ConfirmAndClose();
                return true;
            }
            if (action.Equals("ESC", StringComparison.OrdinalIgnoreCase) ||
                action.Equals("BACK", StringComparison.OrdinalIgnoreCase))
            {
                Close();
                return true;
            }
            return true;
        }

        private void ConfirmAndClose() { Close(); _onConfirm(); }
        private void Close() { _router.PopModal(this); _host.Children.Remove(this); }
    }
}
