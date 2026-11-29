using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private Control BuildCompactGridContainer(Control bar)
        {
            var dock = new DockPanel();
            DockPanel.SetDock(bar, Dock.Top);
            dock.Children.Add(bar);

            DockPanel.SetDock(_widgetPropsBox, Dock.Bottom);
            dock.Children.Add(_widgetPropsBox);

            _gridScrollViewer.Height = double.NaN;
            _gridScrollViewer.Content = _visualGridPreview;
            dock.Children.Add(_gridScrollViewer);
            return dock;
        }
    }
}
