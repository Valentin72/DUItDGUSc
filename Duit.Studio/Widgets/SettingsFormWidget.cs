using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit.Widgets
{
    public class SettingsFormWidget : Border, IInstrumentWidget
    {
        private InstrumentState _state = null!;
        private readonly List<(Border Box, TextBlock Val)> _fields = new();

        public string WidgetTitle => "Форма уставок (ПОДАЧА / РЕЖИМ)";
        public Control View => this;

        public SettingsFormWidget()
        {
            Background = SolidColorBrush.Parse("#13171D");
            BorderBrush = SolidColorBrush.Parse("#37474F");
            BorderThickness = new Thickness(1.5);
            CornerRadius = new CornerRadius(5);
            Margin = new Thickness(3);
            Padding = new Thickness(12);

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };

            var leftCol = new StackPanel { Spacing = 8 };
            leftCol.Children.Add(new TextBlock { Text = "ПОДАЧА / ПАРАМЕТРЫ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#4CC2FF"), FontSize = 12 });
            leftCol.Children.Add(CreateFieldRow("U макс / Порог", "100.0", "В"));
            leftCol.Children.Add(CreateFieldRow("Шаг U / Шаг I", "5.0", "В"));
            leftCol.Children.Add(CreateFieldRow("U контр. / Возврат", "80.0", "В"));
            grid.Children.Add(leftCol);

            var rightCol = new StackPanel { Spacing = 8 };
            rightCol.Children.Add(new TextBlock { Text = "РЕЖИМ ИСТОЧНИКА", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#4CC2FF"), FontSize = 12 });
            rightCol.Children.Add(CreateFieldRow("Выдержка", "0.5", "с"));
            rightCol.Children.Add(CreateFieldRow("Макс. ток", "5.00", "А"));
            rightCol.Children.Add(CreateFieldRow("Повторов N", "3", "шт"));
            Grid.SetColumn(rightCol, 2);
            grid.Children.Add(rightCol);

            Child = grid;
        }

        private Grid CreateFieldRow(string label, string initVal, string unit)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,85,28"), Height = 34 };
            row.Children.Add(new TextBlock { Text = $"▸ {label}", VerticalAlignment = VerticalAlignment.Center, Foreground = SolidColorBrush.Parse("#E0E6ED"), FontSize = 13 });

            var valTxt = new TextBlock { Text = initVal, FontFamily = new FontFamily("Consolas"), FontSize = 16, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
            var box = new Border { Background = SolidColorBrush.Parse("#1E2833"), BorderBrush = SolidColorBrush.Parse("#323B46"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(4), Child = valTxt };
            Grid.SetColumn(box, 1);
            row.Children.Add(box);

            var unitTxt = new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), Foreground = SolidColorBrush.Parse("#80CBC4"), FontSize = 12 };
            Grid.SetColumn(unitTxt, 2);
            row.Children.Add(unitTxt);

            _fields.Add((box, valTxt));
            return row;
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) => _state = state;

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            if (_fields.Count < 6) return;
            _fields[0].Val.Text = _state.PsuTargetVoltage.ToString("0.0");
            _fields[4].Val.Text = _state.PsuTargetCurrent.ToString("0.00");

            for (int i = 0; i < _fields.Count; i++)
            {
                bool active = i == _state.SelectedSlotIndex;
                _fields[i].Box.Background = SolidColorBrush.Parse(active ? "#005A9E" : "#1E2833");
                _fields[i].Box.BorderBrush = SolidColorBrush.Parse(active ? "#4CC2FF" : "#323B46");
            }
        }
    }
}
