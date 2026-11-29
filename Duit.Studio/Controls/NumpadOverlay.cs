using System;
using System.Globalization;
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
    /// Модальная панель ввода числа, работающая 100% без мыши:
    /// регистрируется в InputRouter, принимает цифры/точку/Backspace/Enter/Esc
    /// с аппаратной I2C-панели, клавиатуры ПК и кликов мышью.
    /// </summary>
    public sealed class NumpadOverlay : Border, IModalInputReceiver
    {
        private readonly Panel _host;
        private readonly InputRouter _router;
        private readonly double _min;
        private readonly double _max;
        private readonly Action<double> _onApply;

        private readonly TextBlock _displayText;
        private readonly TextBlock _hintText;

        private string _buffer;
        private bool _replaceOnFirstDigit = true;

        private NumpadOverlay(
            Panel host,
            InputRouter router,
            string title,
            double initial,
            double min,
            double max,
            string unit,
            Action<double> onApply)
        {
            _host = host;
            _router = router;
            _min = min;
            _max = max;
            _onApply = onApply;
            _buffer = initial.ToString("0.###", CultureInfo.InvariantCulture);

            Name = "UISeekerNumpadOverlay";
            Background = SolidColorBrush.Parse("#B8000000");
            Focusable = true;
            ZIndex = 1000;
            Grid.SetRowSpan(this, 20);
            Grid.SetColumnSpan(this, 20);

            _displayText = new TextBlock
            {
                Text = _buffer,
                FontSize = 28,
                FontWeight = FontWeight.Bold,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _displayText[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiLcdValue").ToBinding();

            var displayBox = new Border
            {
                Padding = new Thickness(12, 8),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(2),
                Child = new DockPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = unit,
                            FontSize = 16,
                            FontWeight = FontWeight.SemiBold,
                            Margin = new Thickness(8, 0, 0, 0),
                            VerticalAlignment = VerticalAlignment.Center,
                            [DockPanel.DockProperty] = Dock.Right
                        },
                        _displayText
                    }
                }
            };
            displayBox[!Border.BackgroundProperty] = this.GetResourceObservable("UiLcdBg").ToBinding();
            displayBox[!Border.BorderBrushProperty] = this.GetResourceObservable("UiBorderFocus").ToBinding();

            _hintText = new TextBlock
            {
                Text = $"Диапазон: {min} .. {max} {unit}  |  Enter — ввод, Esc — отмена",
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _hintText[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiTextSecondary").ToBinding();

            var grid = new Grid
            {
                RowDefinitions = new RowDefinitions("46,46,46,46"),
                ColumnDefinitions = new ColumnDefinitions("*,*,*"),
                Margin = new Thickness(0, 8, 0, 8)
            };

            string[] keys = { "7", "8", "9", "4", "5", "6", "1", "2", "3", "MINUS", "0", "DOT" };
            string[] labels = { "7", "8", "9", "4", "5", "6", "1", "2", "3", "±", "0", "." };
            for (int i = 0; i < keys.Length; i++)
            {
                string act = keys[i];
                var btn = new Button
                {
                    Content = labels[i],
                    FontSize = 18,
                    FontWeight = FontWeight.Bold,
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                btn.Click += (_, _) => HandleAction(act);
                Grid.SetRow(btn, i / 3);
                Grid.SetColumn(btn, i % 3);
                grid.Children.Add(btn);
            }

            var btnBack = new Button { Content = "⌫ Стереть", Padding = new Thickness(12, 8) };
            btnBack.Click += (_, _) => HandleAction("BACKSPACE");

            var btnOk = new Button { Content = "✔ Применить", FontWeight = FontWeight.Bold, Padding = new Thickness(16, 8) };
            btnOk[!Button.BackgroundProperty] = this.GetResourceObservable("UiAccent").ToBinding();
            btnOk.Foreground = Brushes.White;
            btnOk.Click += (_, _) => HandleAction("ENTER");

            var btnCancel = new Button { Content = "Отмена", Padding = new Thickness(12, 8) };
            btnCancel.Click += (_, _) => HandleAction("ESC");

            var actRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 8
            };
            actRow.Children.Add(btnBack);
            actRow.Children.Add(btnOk);
            actRow.Children.Add(btnCancel);

            var titleLbl = new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            titleLbl[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiAccentText").ToBinding();

            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(titleLbl);
            body.Children.Add(displayBox);
            body.Children.Add(_hintText);
            body.Children.Add(grid);
            body.Children.Add(actRow);

            var card = new Border
            {
                Width = 340,
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = body
            };
            card[!Border.BackgroundProperty] = this.GetResourceObservable("UiBgCard").ToBinding();
            card[!Border.BorderBrushProperty] = this.GetResourceObservable("UiBorderFocus").ToBinding();

            Child = card;
            KeyDown += OnPhysicalKeyDown;
        }

        public static void Show(
            Panel host,
            InputRouter router,
            string title,
            double initial,
            double min,
            double max,
            Action<double> onApply,
            string unit = "")
        {
            var overlay = new NumpadOverlay(host, router, title, initial, min, max, unit, onApply);
            host.Children.Add(overlay);
            router.PushModal(overlay);
            Dispatcher.UIThread.Post(() => overlay.Focus(), DispatcherPriority.Input);
        }

        public bool HandleAction(string action)
        {
            if (action.Length == 1 && char.IsDigit(action[0]))
            {
                if (_replaceOnFirstDigit || _buffer == "0")
                {
                    _buffer = action;
                    _replaceOnFirstDigit = false;
                }
                else
                {
                    _buffer += action;
                }
                UpdateDisplay();
                return true;
            }

            switch (action.ToUpperInvariant())
            {
                case "DOT":
                case ".":
                    if (_replaceOnFirstDigit) { _buffer = "0."; _replaceOnFirstDigit = false; }
                    else if (!_buffer.Contains('.')) _buffer += ".";
                    UpdateDisplay();
                    return true;

                case "MINUS":
                case "-":
                    _replaceOnFirstDigit = false;
                    _buffer = _buffer.StartsWith("-") ? _buffer.Substring(1) : "-" + _buffer;
                    UpdateDisplay();
                    return true;

                case "BACKSPACE":
                    _replaceOnFirstDigit = false;
                    _buffer = _buffer.Length > 1 ? _buffer.Substring(0, _buffer.Length - 1) : "0";
                    UpdateDisplay();
                    return true;

                case "ENTER":
                    TryCommit();
                    return true;

                case "ESC":
                case "BACK":
                    Close();
                    return true;

                default:
                    return true; // Блокируем случайные нажатия фонового экрана пока открыт Numpad
            }
        }

        public bool HandleEncoder(int delta)
        {
            if (!double.TryParse(_buffer, NumberStyles.Any, CultureInfo.InvariantCulture, out double cur))
                cur = _min;
            double step = (_max - _min) <= 10 ? 0.1 : 1.0;
            cur = Math.Clamp(cur + delta * step, _min, _max);
            _buffer = cur.ToString("0.###", CultureInfo.InvariantCulture);
            _replaceOnFirstDigit = false;
            UpdateDisplay();
            return true;
        }

        private void OnPhysicalKeyDown(object? sender, KeyEventArgs e)
        {
            string? act = e.Key switch
            {
                Key.D0 or Key.NumPad0 => "0",
                Key.D1 or Key.NumPad1 => "1",
                Key.D2 or Key.NumPad2 => "2",
                Key.D3 or Key.NumPad3 => "3",
                Key.D4 or Key.NumPad4 => "4",
                Key.D5 or Key.NumPad5 => "5",
                Key.D6 or Key.NumPad6 => "6",
                Key.D7 or Key.NumPad7 => "7",
                Key.D8 or Key.NumPad8 => "8",
                Key.D9 or Key.NumPad9 => "9",
                Key.OemPeriod or Key.Decimal => "DOT",
                Key.OemMinus or Key.Subtract => "MINUS",
                Key.Back => "BACKSPACE",
                Key.Enter => "ENTER",
                Key.Escape => "ESC",
                _ => null
            };
            if (act != null)
            {
                e.Handled = true;
                HandleAction(act);
            }
        }

        private void UpdateDisplay()
        {
            _displayText.Text = string.IsNullOrEmpty(_buffer) ? "0" : _buffer;
        }

        private void TryCommit()
        {
            if (double.TryParse(_buffer, NumberStyles.Any, CultureInfo.InvariantCulture, out double val)
                && val >= _min && val <= _max)
            {
                Close();
                _onApply(val);
            }
            else
            {
                _hintText.Text = $"⚠ Вне диапазона [{_min} .. {_max}]!";
                _hintText[!TextBlock.ForegroundProperty] = this.GetResourceObservable("UiDanger").ToBinding();
            }
        }

        private void Close()
        {
            _router.PopModal(this);
            _host.Children.Remove(this);
        }
    }
}
