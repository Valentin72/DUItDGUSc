using System;
using System.Collections.Generic;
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
        private PaletteWidgetItem? _selectedPaletteItem;
        private string _activeCategory = "Все";
        private readonly ComboBox _cbCompactWidget = new() { Width = 220 };
        private readonly StackPanel _catTabsPanel = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
        private readonly WrapPanel _paletteWrap = new() { Orientation = Orientation.Horizontal };
        private readonly Grid _visualGridPreview = new() { Margin = new Thickness(2) };
        private readonly ScrollViewer _gridScrollViewer = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        private readonly CheckBox _chkVirtualCanvas = new() { Content = "SCRL", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), [ToolTip.TipProperty] = "FIX / SCRL: Свободный прокручиваемый холст за рамками дисплея" };
        private readonly StackPanel _widgetPropsBox = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 4, 0, 0) };
        private WidgetPlacementConfig? _selectedWidget;

        private Control BuildGridPreviewArea()
        {
            var btnOpenStudio = new Button { Content = StudioIcons.Label(StudioIcons.Puzzle, "Студия блоков", 13), FontSize = 10.5, Padding = new Thickness(7, 2), Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White };
            btnOpenStudio.Click += (_, _) =>
            {
            };
            var btnSaveWidget = new Button { Content = StudioIcons.Label(StudioIcons.Puzzle, "В виджет YAML", 13), FontSize = 10.5, Padding = new Thickness(7, 2), Background = SolidColorBrush.Parse("#111916"), Foreground = Brushes.Black };
            btnSaveWidget.Click += (_, _) => OpenSaveCompositeWidgetDialog();

            _chkVirtualCanvas.IsCheckedChanged += (_, _) =>
            {
                bool virt = _chkVirtualCanvas.IsChecked == true;
                _numRows.Maximum = virt ? 12 : 4;
                _numCols.Maximum = virt ? 12 : 4;
                RenderVisualGridPreview();
            };

            if (!_isDesktopDockMode)
            {
                var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 4) };
                bar.Children.Add(new TextBlock { Text = "Виджет:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11 });
                bar.Children.Add(_cbCompactWidget);
                bar.Children.Add(_chkVirtualCanvas);
                bar.Children.Add(btnOpenStudio); bar.Children.Add(btnSaveWidget);

                RebuildPaletteCards();
                return BuildCompactGridContainer(bar);
            }

            var split = new Grid { ColumnDefinitions = new ColumnDefinitions("295,10,*") };

            var leftSidebar = new DockPanel();
            var sideHeader = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 4) };
            sideHeader.Children.Add(new TextBlock { Text = "ПАЛИТРА ВИДЖЕТОВ", FontWeight = FontWeight.Bold, FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
            sideHeader.Children.Add(_catTabsPanel);
            DockPanel.SetDock(sideHeader, Dock.Top);
            leftSidebar.Children.Add(sideHeader);

            var sideFooter = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
            sideFooter.Children.Add(btnOpenStudio); sideFooter.Children.Add(btnSaveWidget);
            DockPanel.SetDock(sideFooter, Dock.Bottom);
            leftSidebar.Children.Add(sideFooter);

            var paletteScroll = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = _paletteWrap };
            leftSidebar.Children.Add(new Border { Background = SolidColorBrush.Parse("#8EA69B"), BorderBrush = SolidColorBrush.Parse("#8EA69B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(4), Child = paletteScroll });
            split.Children.Add(leftSidebar);

            var rightArea = new DockPanel();
            var canvasTop = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 0, 0, 4) };
            canvasTop.Children.Add(new TextBlock { Text = "ХОЛСТ ЭКРАНА (кликните по ячейке для вставки)", FontWeight = FontWeight.Bold, FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), VerticalAlignment = VerticalAlignment.Center });
            canvasTop.Children.Add(_chkVirtualCanvas);
            DockPanel.SetDock(canvasTop, Dock.Top);
            rightArea.Children.Add(canvasTop);

            DockPanel.SetDock(_widgetPropsBox, Dock.Bottom);
            rightArea.Children.Add(_widgetPropsBox);

            _gridScrollViewer.Height = double.NaN;
            _gridScrollViewer.Content = _visualGridPreview;
            rightArea.Children.Add(_gridScrollViewer);

            Grid.SetColumn(rightArea, 2);
            split.Children.Add(rightArea);

            RebuildPaletteCards();
            return split;
        }
    }
}
