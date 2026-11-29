using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Duit.Windows;

namespace UISeeker
{
    public partial class App : Application
    {
        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
                var args = desktop.Args ?? Array.Empty<string>();
                bool deviceOnly = args.Any(a => a.Equals("--device", StringComparison.OrdinalIgnoreCase) || a.Equals("--kiosk", StringComparison.OrdinalIgnoreCase));

                var deviceWin = new MainWindow();
                desktop.MainWindow = deviceWin;

                if (deviceOnly)
                {
                    deviceWin.Show();
                    deviceWin.ToggleFullscreenMode();
                }
                else
                {
                    deviceWin.Position = new PixelPoint(40, 40);
                    deviceWin.Show();

                    var wb = new WorkbenchWindow(deviceWin);
                    deviceWin.AttachWorkbench(wb);
                    wb.Closed += (_, _) => deviceWin.AttachWorkbench(null!);
                    wb.Show();
                }
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}