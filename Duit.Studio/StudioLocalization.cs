using System;
using System.IO;

namespace Duit
{
    public static class StudioLoc
    {
        public static bool IsEn { get; private set; }
        public static event Action? LanguageChanged;

        static StudioLoc()
        {
            var f = Path.Combine(AppContext.BaseDirectory, "config", "lang.txt");
            if (File.Exists(f) && File.ReadAllText(f).Trim().Equals("en", StringComparison.OrdinalIgnoreCase))
                IsEn = true;
        }

        public static void Toggle()
        {
            IsEn = !IsEn;
            var dir = Path.Combine(AppContext.BaseDirectory, "config");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "lang.txt"), IsEn ? "en" : "ru");
            LanguageChanged?.Invoke();
        }

        public static string T(string ru, string en) => IsEn ? en : ru;
    }
}