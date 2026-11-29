using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public static class InstrumentOverlays
    {
        private const string OverlayTag = "InstrumentModalOverlay";
        private static SoftKeyId? _pendingKey;
        private static Action? _pendingConfirm;
        private static Action? _closeCurrent;
        private static DateTime _openedAtUtc;

        public static bool HasActiveOverlay(Panel host) =>
            host.Children.OfType<Control>().Any(c => c.Name == OverlayTag);

        public static bool HandleSoftKeyWhileOpen(Panel host, SoftKeyId key)
        {
            if (!HasActiveOverlay(host)) return false;

            // Повторное нажатие той же самой кнопки (с защитой от дребезга 180 мс) -> подтверждаем!
            if (_pendingKey == key && _pendingConfirm != null && (DateTime.UtcNow - _openedAtUtc).TotalMilliseconds > 180)
            {
                var act = _pendingConfirm;
                _closeCurrent?.Invoke();
                act();
            }
            return true;
        }

        public static void ShowConfirm(Panel host, string message, Action onConfirm, SoftKeyId? triggerKey = null)
        {
            if (HasActiveOverlay(host)) return;

            var backdrop = new Border { Name = OverlayTag, Background = SolidColorBrush.Parse("#B0000000"), Focusable = true };
            var card = new Border
            {
                Width = 400, Padding = new Thickness(18),
                Background = SolidColorBrush.Parse("#161E27"),
                BorderBrush = SolidColorBrush.Parse("#F59E0B"), BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };

            void Close()
            {
                host.Children.Remove(backdrop);
                _pendingKey = null;
                _pendingConfirm = null;
                _closeCurrent = null;
            }

            _pendingKey = triggerKey;
            _pendingConfirm = onConfirm;
            _closeCurrent = Close;
            _openedAtUtc = DateTime.UtcNow;

            string keyHint = triggerKey.HasValue ? $" / снова [{triggerKey}]" : "";

            var sp = new StackPanel { Spacing = 14 };
            sp.Children.Add(new TextBlock { Text = "⚠ ПОДТВЕРЖДЕНИЕ ДЕЙСТВИЯ", FontWeight = FontWeight.Bold, FontSize = 13, Foreground = SolidColorBrush.Parse("#F59E0B"), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = message, FontSize = 15, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });

            var btnYes = new Button { Content = $"✔ Подтвердить [Enter{keyHint}]", Background = SolidColorBrush.Parse("#2E7D32"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, Padding = new Thickness(14, 7) };
            var btnNo = new Button { Content = "✕ Отмена [Esc]", Background = SolidColorBrush.Parse("#7F1D1D"), Foreground = Brushes.White, Padding = new Thickness(14, 7) };
            btnYes.Click += (_, _) => { Close(); onConfirm(); };
            btnNo.Click += (_, _) => Close();

            backdrop.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; Close(); onConfirm(); }
                else if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 12 };
            row.Children.Add(btnYes); row.Children.Add(btnNo);
            sp.Children.Add(row);

            card.Child = sp; backdrop.Child = card;
            backdrop.ZIndex = 999; Grid.SetColumn(backdrop, 0); Grid.SetRow(backdrop, 0); Grid.SetColumnSpan(backdrop, 20); Grid.SetRowSpan(backdrop, 20);
            host.Children.Add(backdrop);
            backdrop.Focus();
        }

        public static void ShowNumpad(Panel host, string title, double initial, double min, double max, Action<double> onApply)
        {
            if (HasActiveOverlay(host)) return;

            var backdrop = new Border { Name = OverlayTag, Background = SolidColorBrush.Parse("#B0000000"), Focusable = true };
            string buf = initial.ToString(CultureInfo.InvariantCulture);
            var display = new TextBox { Text = buf, FontSize = 22, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Right, IsReadOnly = true, Background = SolidColorBrush.Parse("#0B0F12"), Foreground = SolidColorBrush.Parse("#00E676") };
            var errLbl = new TextBlock { Text = $"Диапазон: {min} .. {max}", FontSize = 11, Foreground = SolidColorBrush.Parse("#90A4AE"), HorizontalAlignment = HorizontalAlignment.Center };

            void Close()
            {
                host.Children.Remove(backdrop);
                _pendingKey = null;
                _pendingConfirm = null;
                _closeCurrent = null;
            }
            _closeCurrent = Close;

            var grid = new Grid { RowDefinitions = new RowDefinitions("*,*,*,*"), ColumnDefinitions = new ColumnDefinitions("*,*,*"), Margin = new Thickness(0, 6, 0, 6) };
            string[] keys = { "7", "8", "9", "4", "5", "6", "1", "2", "3", "−", "0", "." };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys.GetValue(i)?.ToString() ?? "";
                var b = new Button { Content = k, FontSize = 18, FontWeight = FontWeight.Bold, Margin = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
                b.Click += (_, _) =>
                {
                    if (k == "−") buf = buf.StartsWith("-") ? buf.Substring(1) : "-" + buf;
                    else if (k == "." && !buf.Contains('.')) buf += ".";
                    else if (k != ".") buf = (buf == "0" ? k : buf + k);
                    display.Text = buf;
                };
                Grid.SetRow(b, i / 3); Grid.SetColumn(b, i % 3);
                grid.Children.Add(b);
            }

            var btnBack = new Button { Content = "⌫", FontSize = 16, Padding = new Thickness(12, 6) };
            btnBack.Click += (_, _) => { if (buf.Length > 0) buf = buf.Substring(0, buf.Length - 1); display.Text = string.IsNullOrEmpty(buf) ? "0" : buf; };

            var btnOk = new Button { Content = "✔ Ввод", Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, Padding = new Thickness(14, 6) };
            btnOk.Click += (_, _) =>
            {
                if (double.TryParse(display.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double val) && val >= min && val <= max)
                {
                    Close();
                    onApply(val);
                }
                else errLbl.Text = $"⚠ Вне диапазона [{min} .. {max}]!";
            };

            var btnCancel = new Button { Content = "Отмена", Padding = new Thickness(10, 6) };
            btnCancel.Click += (_, _) => Close();

            backdrop.KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };

            var actRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 8 };
            actRow.Children.Add(btnBack); actRow.Children.Add(btnOk); actRow.Children.Add(btnCancel);

            var sp = new StackPanel { Spacing = 6 };
            sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, FontSize = 13, Foreground = SolidColorBrush.Parse("#38BDF8"), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(display);
            sp.Children.Add(errLbl);
            grid.Height = 190;
            sp.Children.Add(grid);
            sp.Children.Add(actRow);

            var card = new Border { Width = 300, Padding = new Thickness(14), Background = SolidColorBrush.Parse("#161E27"), BorderBrush = SolidColorBrush.Parse("#38BDF8"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = sp };
            backdrop.Child = card;
            backdrop.ZIndex = 999; Grid.SetColumn(backdrop, 0); Grid.SetRow(backdrop, 0); Grid.SetColumnSpan(backdrop, 20); Grid.SetRowSpan(backdrop, 20);
            host.Children.Add(backdrop);
            backdrop.Focus();
        }
    }
}
