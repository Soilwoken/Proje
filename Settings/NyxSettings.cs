using System.IO;
using System.Text.Json;

namespace Nyx;

internal enum SkyBackground { Violet, Midnight, Wine, Black, Image, Themed }
internal enum LyricLayout { Constellation, Spotlight, Karaoke, Echo, Curtain }

internal enum LyricTheme
{
    Auto = -1, Starlight, GothicRoses, MoonlitRoses, Punk, Emo, Grunge, Industrial, Metal,
    Shoegaze, Synthwave, Rave, Scene, Folk, Jazz, HipHop, Classical, AltRnB,
    AnatolianRock, Dub, Disco, Blues, Jungle, PostPunk, Flamenco, Chiptune, Rock, Pop, Alternative, Electronic,
    House, Techno, Country, Bluegrass, Soul, Funk, Reggae, Ska,
    DoomMetal, BlackMetal, ThrashMetal, DeathMetal, Metalcore, PopPunk, HardcorePunk, Darkwave,
    DreamPop, TripHop, Breakbeat, Trance, UkGarage, Dubstep, Trap, Salsa, Cumbia, Samba,
    BossaNova, Tango, Afrobeat, Highlife, Mariachi, Bhangra, KPop, Nightcore, Reggaeton, Bachata,
    BaileFunk, Dancehall, Gospel, Opera, Baroque, ContemporaryClassical, Hindustani, Carnatic,
    ArabicClassical, Arabesk, Afrobeats, Amapiano, Hyperpop, LofiHipHop, PostRock, MathRock
}

internal sealed record NyxSettings(SkyBackground Background = SkyBackground.Themed,
    string? ImagePath = null, int? RefreshRate = null, LyricTheme Theme = LyricTheme.Auto,
    string LastFmKey = "", Dictionary<string,LyricTheme>? SongPicks = null,
    LyricLayout Layout = LyricLayout.Constellation)
{
    internal const int MinRate = 24;
    internal const int MaxRate = 500;
    internal const int DefaultRate = 60;
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nyx", "settings.json");

    internal static bool IsManualRate(int rate) => rate is >= MinRate and <= MaxRate;

    internal static NyxSettings Load()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<NyxSettings>(File.ReadAllText(SettingsPath));
            if (saved is null)
                return new();

            return saved with
            {
                Theme = Enum.IsDefined(saved.Theme) ? saved.Theme : LyricTheme.Starlight,
                Background = Enum.IsDefined(saved.Background) ? saved.Background : SkyBackground.Violet,
                Layout = Enum.IsDefined(saved.Layout) ? saved.Layout : LyricLayout.Constellation,
                RefreshRate = saved.RefreshRate is int rate && IsManualRate(rate) ? rate : null
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    internal void Save()
    {
        string directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $"settings-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this));
            File.Move(temporaryPath, SettingsPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
