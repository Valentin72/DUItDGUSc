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
        private void RebuildPaletteCards()
        {
            var allItems = WidgetPaletteCatalog.GetAllItems();
            if (_selectedPaletteItem == null && allItems.Count > 0) _selectedPaletteItem = allItems.First();

            if (!_isDesktopDockMode)
            {
                _cbCompactWidget.ItemsSource = allItems;
                _cbCompactWidget.DisplayMemberBinding = new Avalonia.Data.Binding("RussianTitle");
                _cbCompactWidget.SelectedItem = allItems.FirstOrDefault(x => x.Key == _selectedPaletteItem?.Key) ?? allItems.FirstOrDefault();
                _cbCompactWidget.SelectionChanged += (_, _) =>
                {
                    if (_cbCompactWidget.SelectedItem is PaletteWidgetItem p) _selectedPaletteItem = p;
                };
                return;
            }

            _catTabsPanel.Children.Clear();
            foreach (var c in new[] { "Все", StudioLoc.T(StudioLoc.T("Базовые", "Basic"), "Basic"), StudioLoc.T("Приборы", "Instruments") })
            {
                bool act = _activeCategory == c;
                var b = new Button { Content = c, FontSize = 10, Padding = new Thickness(5, 2), Background = SolidColorBrush.Parse(act ? "#8EA69B" : "#789085"), Foreground = act ? Brushes.Black : SolidColorBrush.Parse("#111916") };
                string catCopy = c;
                b.Click += (_, _) => { _activeCategory = catCopy; RebuildPaletteCards(); };
                _catTabsPanel.Children.Add(b);
            }

            _paletteWrap.Children.Clear();
            var items = _activeCategory == "Все" ? allItems : allItems.Where(i => i.Category == _activeCategory).ToList();

            foreach (var item in items)
            {
                bool isSel = _selectedPaletteItem?.Key == item.Key;
                var card = new Border { Width = 132, Height = 48, Margin = new Thickness(2), Padding = new Thickness(5, 3), Background = SolidColorBrush.Parse(isSel ? "#8EA69B" : "#8EA69B"), BorderBrush = SolidColorBrush.Parse(isSel ? "#111916" : (item.IsComposite ? "#111916" : "#8EA69B")), BorderThickness = new Thickness(isSel ? 1.8 : 1), CornerRadius = new CornerRadius(4), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*") };
                var icon = WidgetPaletteCatalog.CreateSvgPreview(item.SvgPathData, item.AccentHex, 19);
                icon.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(icon);

                var txt = new TextBlock { Text = item.RussianTitle, FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
                Grid.SetColumn(txt, 1);
                row.Children.Add(txt);
                card.Child = row;

                var itemCopy = item;
                card.PointerPressed += (_, _) => { _selectedPaletteItem = itemCopy; RebuildPaletteCards(); };
                _paletteWrap.Children.Add(card);
            }
        }
    }
}
