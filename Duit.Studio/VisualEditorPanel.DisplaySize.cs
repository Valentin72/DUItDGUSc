using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private readonly ComboBox _cbRes = new() { Width = 100, FontSize = 11, ItemsSource = new[] { "1280×800" , "1024×600", "800×480", "800×600", "480×480", "480×272" } };
        private readonly TextBox _tbScreenW = new() { Width = 46, FontSize = 11 };
        private readonly TextBox _tbScreenH = new() { Width = 46, FontSize = 11 };
        private readonly TextBox _tbDevName = new() { Width = 95, FontSize = 11, PlaceholderText = "Прибор" };
        private readonly TextBox _tbHeaderTpl = new() { Width = 190, FontSize = 11, PlaceholderText = "Шапка: {Tag:F1}" };

        private Control BuildDisplaySizeSelector()
        {
            _cbRes.SelectionChanged += (_, _) =>
            {
                if (_isLoadingNode || _cbRes.SelectedItem is not string s) return;
                var p = s.Split('×');
                if (p.Length == 2 && int.TryParse(p.First(), out var w) && int.TryParse(p.Last(), out var h))
                {
                    _navigator.Config.ScreenWidth = w;
                    _navigator.Config.ScreenHeight = h;
                    _tbScreenW.Text = w.ToString();
                    _tbScreenH.Text = h.ToString();
                    RenderVisualGridPreview();
                }
            };

            _tbScreenW.TextChanged += (_, _) =>
            {
                if (!_isLoadingNode && int.TryParse(_tbScreenW.Text, out var w) && w >= 320)
                {
                    _navigator.Config.ScreenWidth = w;
                    RenderVisualGridPreview();
                }
            };
            _tbScreenH.TextChanged += (_, _) =>
            {
                if (!_isLoadingNode && int.TryParse(_tbScreenH.Text, out var h) && h >= 240)
                {
                    _navigator.Config.ScreenHeight = h;
                    RenderVisualGridPreview();
                }
            };
            _tbDevName.TextChanged += (_, _) =>
            {
                if (!_isLoadingNode) _navigator.Config.DeviceName = _tbDevName.Text ?? "";
            };
            _tbHeaderTpl.TextChanged += (_, _) =>
            {
                if (!_isLoadingNode) _navigator.Config.HeaderStatusTemplate = string.IsNullOrWhiteSpace(_tbHeaderTpl.Text) ? null : _tbHeaderTpl.Text;
            };

            var row = new WrapPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = StudioLoc.T(StudioLoc.T("Экран:", "Screen:"), "Screen:"), FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 2) });
            row.Children.Add(_cbRes);
            row.Children.Add(_tbScreenW);
            row.Children.Add(new TextBlock { Text = "×", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0) });
            row.Children.Add(_tbScreenH);
            row.Children.Add(new TextBlock { Text = " Прибор:", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 3, 2) });
            row.Children.Add(_tbDevName);
            row.Children.Add(new TextBlock { Text = " Шапка:", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 3, 2) });
            row.Children.Add(_tbHeaderTpl);
            return row;
        }

        private void SyncConfigMetaFields()
        {
            var cfg = _navigator.Config;
            _tbScreenW.Text = cfg.ScreenWidth.ToString();
            _tbScreenH.Text = cfg.ScreenHeight.ToString();
            _tbDevName.Text = cfg.DeviceName;
            _tbHeaderTpl.Text = cfg.HeaderStatusTemplate ?? "";

            string cur = $"{cfg.ScreenWidth}×{cfg.ScreenHeight}";
            var presets = (string[])_cbRes.ItemsSource!;
            _cbRes.SelectedItem = presets.Contains(cur) ? cur : null;
        }
    }
}
