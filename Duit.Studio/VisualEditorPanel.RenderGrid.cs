using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Duit.Widgets;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private void RenderVisualGridPreview()
        {
            _visualGridPreview.Children.Clear();
            _visualGridPreview.RowDefinitions.Clear();
            _visualGridPreview.ColumnDefinitions.Clear();

            var layout = _navigator.CurrentNode.Layout;
            int rows = Math.Max(1, layout.Rows), cols = Math.Max(1, layout.Columns);
            bool virt = _chkVirtualCanvas.IsChecked == true;

            _visualGridPreview.Width = virt ? Math.Max(540, cols * 150) : double.NaN;
            double baseH = _isDesktopDockMode ? 540 : 230; _visualGridPreview.Height = virt ? Math.Max(baseH, rows * 95) : baseH;

            for (int r = 0; r < rows; r++) _visualGridPreview.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            for (int c = 0; c < cols; c++) _visualGridPreview.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int row = r, col = c;
                    var btnEmpty = new Button { Content = $"+ [{r},{c}]", FontSize = 10.5, Opacity = 0.65, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(2) };
                    btnEmpty.Click += (_, _) => PlaceWidgetAt(row, col);
                    Grid.SetRow(btnEmpty, r); Grid.SetColumn(btnEmpty, c);
                    _visualGridPreview.Children.Add(btnEmpty);
                }

            foreach (var w in layout.Widgets.ToList())
            {
                bool isSel = _selectedWidget == w;
                var card = new Border { Background = SolidColorBrush.Parse("#8EA69B"), BorderBrush = SolidColorBrush.Parse(isSel ? "#8EA69B" : "#111916"), BorderThickness = new Thickness(isSel ? 2 : 1.5), CornerRadius = new CornerRadius(4), Margin = new Thickness(2), Padding = new Thickness(4), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
                card.PointerPressed += (_, _) => { _selectedWidget = w; RenderVisualGridPreview(); RenderWidgetProps(); };

                var info = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock { Text = WidgetPaletteCatalog.GetRussianTitle(w.WidgetType), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916"), TextTrimming = TextTrimming.CharacterEllipsis });

                var ctrls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
                var bW = new Button { Content = $"Ш:{w.ColSpan}+", FontSize = 9.5, Padding = new Thickness(4, 1) };
                bW.Click += (_, _) => { w.ColSpan = w.ColSpan >= cols ? 1 : w.ColSpan + 1; RenderVisualGridPreview(); };
                var bH = new Button { Content = $"В:{w.RowSpan}+", FontSize = 9.5, Padding = new Thickness(4, 1) };
                bH.Click += (_, _) => { w.RowSpan = w.RowSpan >= rows ? 1 : w.RowSpan + 1; RenderVisualGridPreview(); };
                var bDel = new Button { Content = "✕", FontSize = 9.5, Padding = new Thickness(5, 1), Background = SolidColorBrush.Parse("#5A1D1D") };
                bDel.Click += (_, _) => { layout.Widgets.Remove(w); if (_selectedWidget == w) _selectedWidget = null; RenderVisualGridPreview(); RenderWidgetProps(); };

                ctrls.Children.Add(bW); ctrls.Children.Add(bH); ctrls.Children.Add(bDel);
                info.Children.Add(ctrls);
                card.Child = info;

                Grid.SetRow(card, Math.Clamp(w.Row, 0, rows - 1));
                Grid.SetColumn(card, Math.Clamp(w.Col, 0, cols - 1));
                Grid.SetRowSpan(card, Math.Max(1, w.RowSpan));
                Grid.SetColumnSpan(card, Math.Max(1, w.ColSpan));
                _visualGridPreview.Children.Add(card);
            }
            RenderWidgetProps();
        }
    }
}
