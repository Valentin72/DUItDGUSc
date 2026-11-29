using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private Control BuildFooterBar()
        {
            var rightFooter = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 5, Margin = new Thickness(0, 6, 0, 0) };
            var btnOpen = new Button { Content = StudioIcons.Label(StudioIcons.Folder, "Загрузить", 13), FontSize = 11, Padding = new Thickness(8, 4) };
            btnOpen.Click += async (_, _) => await OpenJsonAsync();
            var btnSaveAs = new Button { Content = StudioIcons.Label(StudioIcons.SaveAs, "Сохранить как", 13), FontSize = 11, Padding = new Thickness(8, 4) };
            btnSaveAs.Click += async (_, _) => await SaveJsonAsAsync();
            var btnSave = new Button { Content = StudioIcons.Label(StudioIcons.SaveAs, "Сохранить и выйти", 13), FontSize = 11, Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, Padding = new Thickness(10, 4) };
            btnSave.Click += (_, _) => { ApplyScreenChanges(); _configService.Save(_navigator.Config); _onClose(); };
            rightFooter.Children.Add(btnOpen);
            rightFooter.Children.Add(btnSaveAs);
            rightFooter.Children.Add(btnSave);
            return rightFooter;
        }
    }
}
