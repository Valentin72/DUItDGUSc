using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace UISeeker
{
    public static class Icons
    {
        // 8-битные ступенчатые контуры (сетка 16x16)
        public const string Theme   = "M4 2h8v2h2v8h-2v2H4v-2H2V4h2V2zm2 2v8h6V4H6zm2 2h2v4H8V6z";
        public const string Gear    = "M6 1h4v2h2v2h2v4h-2v2h-2v2H6v-2H4v-2H2V5h2V3h2V1zm1 4v4h2V5H7z";
        public const string Remote  = "M6 1h4v4h4v4h-4v4H6V9H2V5h4V1zm1 5v2h2V6H7z";
        public const string Wrench  = "M10 1h4v2h2v4h-2v2h-2v2h-2v2H8v2H4v-2H2v-4h2V9h2V7h2V5h2V3h2V1z";
        public const string Help    = "M4 2h8v2h2v4h-2v2H9v2H7V8h3V6H6v2H4V4h2V2zm3 11h2v2H7v-2z";
        public const string Sliders = "M2 3h12v2H2V3zm3-2h2v6H5V1zm-3 8h12v2H2V9zm7-2h2v6H9V7z";

        public static StackPanel Label(string pathData, string text, double size = 13, string? colorHex = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform
            };
            if (!string.IsNullOrEmpty(colorHex))
                icon.Fill = SolidColorBrush.Parse(colorHex);
            sp.Children.Add(icon);
            if (!string.IsNullOrEmpty(text))
                sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }
    }
}
