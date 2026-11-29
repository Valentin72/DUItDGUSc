using System;
using System.Linq;
using Avalonia;

namespace UISeeker
{
    internal class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            var builder = BuildAvaloniaApp();

            if (OperatingSystem.IsLinux())
            {
                bool hasDisplay = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) ||
                                  !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
                if (!hasDisplay || args.Contains("--drm") || args.Contains("--fbdev"))
                {
                    // Вызываем StartLinuxDrm / StartLinuxFbDev через расширение Avalonia.LinuxFramebuffer (если подключено)
                    var extType = Type.GetType("Avalonia.LinuxFramebufferOutputExtensions, Avalonia.LinuxFramebuffer");
                    var drmMethod = extType?.GetMethod("StartLinuxDrm");
                    var fbMethod = extType?.GetMethod("StartLinuxFbDev");

                    if (!args.Contains("--fbdev") && drmMethod != null)
                    {
                        try { drmMethod.Invoke(null, new object?[] { builder, args, null, 1.0, null }); return; }
                        catch { }
                    }
                    if (fbMethod != null)
                    {
                        try { fbMethod.Invoke(null, new object?[] { builder, args, "/dev/fb0", 1.0, null }); return; }
                        catch { }
                    }
                }
            }

            builder.StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
    }
}
