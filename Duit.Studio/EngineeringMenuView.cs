using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Duit;

namespace UISeeker
{
    public sealed partial class EngineeringMenuView : Border
    {
        private readonly InstrumentState _state;
        private readonly IDeviceTransport _transport;
        private readonly Action _onClose;
        private readonly StackPanel _rowsPanel = new() { Spacing = 4 };
        private readonly List<(string Tag, TextBox Input, TextBlock LiveVal)> _regRows = new();
        private readonly DispatcherTimer _waveTimer = new();
        private readonly CheckBox _chkWave = new() { Content = "Генератор синуса (0..250):", FontSize = 11, Foreground = SolidColorBrush.Parse("#38BDF8") };
        private readonly ComboBox _cbWaveTag = new() { Width = 130 };
        private readonly CheckBox _chkLinkLoss = new() { Content = "Обрыв связи", FontSize = 11, Foreground = SolidColorBrush.Parse("#FF8A65") };
        private readonly TextBlock _lblConnStatus = new() { FontSize = 11, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#69F0AE"), VerticalAlignment = VerticalAlignment.Center };
        private double _phase;

        public EngineeringMenuView(InstrumentState state, IDeviceTransport transport, Action onClose)
        {
            _state = state;
            _transport = transport;
            _onClose = onClose;

            bool isAppa = ThemeManager.CurrentSkin == UiSkin.AppaLcd; Background = SolidColorBrush.Parse(isAppa ? "#8EA69B" : "#0E1217");
            BorderBrush = SolidColorBrush.Parse(isAppa ? "#2A3B34" : "#00E676");
            BorderThickness = new Thickness(2);
            CornerRadius = new CornerRadius(6);
            Padding = new Thickness(10);

            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };

            var header = new DockPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            // 8-битный пиксельный гаечный ключ (ступенчатый контур)
            titleRow.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M14 2h4v2h2v4h-2v2h-2v2h-2v2h-2v2h-2v2H8v2H4v-2H2v-4h2v-2h2v-2h2V8h2V6h2V4h2V2z"), Fill = SolidColorBrush.Parse(isAppa ? "#0A4B8F" : "#00E676"), Width = 16, Height = 16, Stretch = Stretch.Uniform });
            titleRow.Children.Add(new TextBlock { Text = "ИНЖЕНЕРНОЕ МЕНЮ И ДРАЙВЕР MODBUS RTU / TCP", FontWeight = FontWeight.Bold, FontSize = 12, Foreground = SolidColorBrush.Parse(isAppa ? "#111916" : "#00E676"), VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(titleRow);
            var btnClose = new Button { Content = "✕ Закрыть", Background = SolidColorBrush.Parse("#8B1E1E"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right };
            btnClose.Click += (_, _) => { _waveTimer.Stop(); _onClose(); };
            DockPanel.SetDock(btnClose, Dock.Right);
            header.Children.Add(btnClose);
            root.Children.Add(header);

            var drvBar = BuildDriverBar();
            Grid.SetRow(drvBar, 1);
            root.Children.Add(drvBar);

            var simBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 2, 0, 6) };
            _chkLinkLoss.IsCheckedChanged += (_, _) =>
            {
                if (_transport is SwitchableDeviceTransport swt) swt.Emulator.SimulateLinkLoss = _chkLinkLoss.IsChecked == true;
            };
            simBar.Children.Add(_chkWave);
            simBar.Children.Add(_cbWaveTag);
            simBar.Children.Add(_chkLinkLoss);
            Grid.SetRow(simBar, 2);
            root.Children.Add(simBar);

            var box = new Border { Background = SolidColorBrush.Parse(isAppa ? "#789085" : "#13171D"), BorderBrush = SolidColorBrush.Parse("#2C3440"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6), Child = new ScrollViewer { Content = _rowsPanel } };
            Grid.SetRow(box, 3);
            root.Children.Add(box);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
            var tbNewTag = new TextBox { Width = 130, PlaceholderText = "Имя тега" };
            var tbNewVal = new TextBox { Width = 70, PlaceholderText = "Знач." };
            var btnAddTag = new Button { Content = "+ Тег вручную", Background = SolidColorBrush.Parse("#0A4B8F"), Foreground = Brushes.White, FontSize = 11 };
            btnAddTag.Click += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(tbNewTag.Text) && double.TryParse(tbNewVal.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                {
                    _state.SetTag(tbNewTag.Text.Trim(), v);
                    BuildRegisterRows();
                }
            };
            footer.Children.Add(tbNewTag); footer.Children.Add(tbNewVal); footer.Children.Add(btnAddTag);
            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            Child = root;
            BuildRegisterRows();

            _waveTimer.Interval = TimeSpan.FromMilliseconds(80);
            _waveTimer.Tick += (_, _) =>
            {
                RefreshLiveValues();
                if (_chkWave.IsChecked == true && _cbWaveTag.SelectedItem is string targetTag)
                {
                    _phase += 0.15;
                    _state.SetTag(targetTag, Math.Round(125.0 + 115.0 * Math.Sin(_phase), 2));
                }
            };
            _waveTimer.Start();
        }
    }
}
