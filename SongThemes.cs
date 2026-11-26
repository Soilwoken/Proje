using System.Text.Json;
using System.Windows.Media;

namespace Nyx;

internal sealed record SongTheme(string Name, string Genres, string Artists, string Sky, string Edge,
    string Accent, string Shape, string Detail, string Scene, string Light, string Inlay,
    string Link, string LinkDetail, string? Artwork, bool Broad = false,
    string Font = "Georgia", int FontWeight = 400, bool Italic = false)
{
    internal Typeface LyricTypeface { get; } = new(new FontFamily(Font + ", Segoe UI"),
        Italic ? System.Windows.FontStyles.Italic : System.Windows.FontStyles.Normal,
        System.Windows.FontWeight.FromOpenTypeWeight(FontWeight), System.Windows.FontStretches.Normal);
    internal Geometry Outline { get; } = Parse(Shape);
    internal Geometry Etching { get; } = Parse(Detail);
    internal Geometry Highlight { get; } = Parse(Inlay);
    internal Geometry Scenery { get; } = Parse(Scene);
    internal SolidColorBrush Ink { get; } = Brush(Accent);
    internal SolidColorBrush Enamel { get; } = Brush(Light);
    internal Pen DetailPen { get; } = new(Brush(Edge), 1.2);
    internal Pen ScenePen { get; } = new(Brush(Accent), 0.34);
    internal Drawing LinkTile { get; } = MakeTile(Link, LinkDetail, Accent, Light);

    // One 32-unit repeat of the material between words, centered on its local x-axis.
    private static Drawing MakeTile(string link, string detail, string color, string light)
    {
        var tile = new DrawingGroup();
        using (var dc = tile.Open())
        {
            dc.DrawGeometry(null, new Pen(Brush(color), 1.35), Parse(link));
            dc.DrawGeometry(null, new Pen(Brush(light), 0.95), Parse(detail));
        }
        tile.Freeze();
        return tile;
    }
    private static Geometry Parse(string path)
    {
        var geometry = path.Length == 0 ? Geometry.Empty : Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}

internal static class SongThemes
{
    internal static readonly SongTheme[] All = Load();

    private static SongTheme[] Load()
    {
        using var stream = typeof(SongThemes).Assembly.GetManifestResourceStream("Nyx.SongThemes.json")!;
        return JsonSerializer.Deserialize<SongTheme[]>(stream)!;
    }
}
