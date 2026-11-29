using Avalonia.Interactivity;

namespace UISeeker
{
    public partial class MainWindow
    {
        private void OnHelpMainClick(object? sender, RoutedEventArgs? e) => new UserGuideWindow().Show();
    }
}
