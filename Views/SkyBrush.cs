using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nyx;

internal static class SkyBrush
{
    internal static Brush Create(SkyBackground background)
    {
        if (background == SkyBackground.Black)
            return Brushes.Black;

        var (center, middle, edge) = background switch
        {
            SkyBackground.Midnight => ("#142943", "#0B1422", "#080E18"),
            SkyBackground.Wine => ("#351721", "#190D16", "#100911"),
            _ => ("#241632", "#100C19", "#0D0A13")
        };
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.52, 0.46),
            GradientOrigin = new Point(0.52, 0.46),
            RadiusX = 0.70,
            RadiusY = 0.80
        };
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(center), 0));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(middle), 0.74));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(edge), 1));
        brush.Freeze();
        return brush;
    }

    internal static ImageBrush? LoadImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            using var stream = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 1920;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();

            // Let the night sky show through so white lyrics stay readable on bright photos.
            var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill, Opacity = 0.38 };
            brush.Freeze();
            return brush;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            return null;
        }
    }
}
