using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Duit;

namespace UISeeker
{
    public sealed class DesktopDesignerWindow : Window
    {
        public DesktopDesignerWindow(ConfigService configService, MenuNavigator navigator, Action onClosedCallback)
        {
            Title = "UISeeker Studio — Дизайнер экранов и виджетов (ПК)";
            Width = 1380;
            Height = 820;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = SolidColorBrush.Parse("#0B0F12");

            var editor = new VisualEditorPanel(configService, navigator, () =>
            {
                onClosedCallback();
                Close();
            }, isDesktopDockMode: true);

            Content = editor;
            Closed += (_, _) => onClosedCallback();
        }
    }
}
