using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Nyx;

public partial class PlayerWindow
{
    private const int DisplayChangedMessage = 0x007E;
    private NyxSettings settings = NyxSettings.Load();
    private nint displayMonitor;
    private readonly Dictionary<LyricTheme, ImageBrush> artwork = new();

    private LyricTheme songTheme = LyricTheme.Starlight;

    private CancellationTokenSource? genreRequest;
    private string genreStatus = "Missing track details";
    private string songArtist = "", songTitle = "", songAlbum = "";
    private double songDuration;
    private string? CurrentTrackKey => songArtist.Length > 0 && songTitle.Length > 0 ? SongGenreLookup.TrackKey(songArtist,songTitle,songAlbum) : null;
    private string? songFile;
    private void SetSongTheme(string? artist, string? title, string? album, double duration = 0,string? file = null)
    {
        songFile = file;
        songDuration = duration;
        songArtist = artist ?? "";
        songTitle = title ?? "";
        songAlbum = album ?? "";
        RefreshSongTheme();
    }

    private void RefreshSongTheme()
    {
        genreRequest?.Cancel();
        songTheme = LyricTheme.Starlight;
        genreStatus = "Missing track details";
        if (settings.Theme == LyricTheme.Auto && (songFile!=null || (songArtist.Length > 0 && songTitle.Length > 0)))
        {
            if (CurrentTrackKey is {} trackKey && settings.SongPicks?.TryGetValue(trackKey, out var pick) == true && (int)pick >= 0 && Enum.IsDefined(pick))
            {
                songTheme = pick;
                genreStatus = "Saved for this song";
            }
            else _ = FindCatalogThemeAsync();
        }
        ApplyTheme();
    }

    private async Task FindCatalogThemeAsync()
    {
        using var request = new CancellationTokenSource();
        genreRequest = request;
        genreStatus = "Looking up recording…";
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var result = await SongGenreLookup.FindAsync(songArtist, songTitle, songAlbum, songDuration, settings.LastFmKey ?? "", request.Token,songFile);
                request.Token.ThrowIfCancellationRequested();
                songTheme = result.Theme ?? LyricTheme.Starlight;
                bool retry = result.Retryable && attempt == 0;
                genreStatus = result.Status + (retry ? " · retrying in 15 s" : "");
                ApplyTheme();
                if (!retry) break;
                await Task.Delay(15000, request.Token);
            }
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            if (!request.IsCancellationRequested)
            {
                genreStatus = "Catalog unavailable";
                ApplyTheme();
            }
        }
        finally { if (genreRequest == request) genreRequest = null; }
    }

    private void InitializeSettings()
    {
        ApplySky(settings.Background == SkyBackground.Image ? SkyBrush.LoadImage(settings.ImagePath) : null);
        SourceInitialized += (_, _) =>
        {
            ((HwndSource)PresentationSource.FromVisual(this)!).AddHook(OnWindowMessage);
            UpdateRefreshRate(force: true);
        };
        LocationChanged += (_, _) => UpdateRefreshRate(force: false);
        SizeChanged += (_, _) => UpdateRefreshRate(force: false);
    }

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(settings, DisplayRefreshRate.Read(GetDisplayMonitor()), CurrentTrackKey) { Owner = this };
        if (dialog.ShowDialog() != true)
            return;

        settings = dialog.Result;
        RefreshSongTheme();
        ApplySky(dialog.BackgroundImage);
        UpdateRefreshRate(force: true);
        try
        {
            settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Your settings were applied for this session. Nyx couldn't save them for next time.",
                "Nyx Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ApplySky(ImageBrush? image)
    {
        SkyImage.Background = image;
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        Sky.LyricLayout = settings.Layout;
        Sky.Theme = settings.Theme == LyricTheme.Auto ? songTheme : settings.Theme;
        var design = SongThemes.All[(int)Sky.Theme];
        Sky.ToolTip = settings.Theme == LyricTheme.Auto ? $"Auto · {design.Name}" : design.Name;
        Sky.HasArtwork = settings.Background == SkyBackground.Themed && design.Artwork is not null;
        if (Sky.HasArtwork && !artwork.ContainsKey(Sky.Theme))
        {
            var uri = new Uri($"pack://application:,,,/Artwork/{design.Artwork}");
            var brush = new ImageBrush(new System.Windows.Media.Imaging.BitmapImage(uri)) { Stretch = Stretch.UniformToFill };
            brush.Freeze();
            artwork.Add(Sky.Theme, brush);
        }
        ThemeArt.Background = Sky.HasArtwork ? artwork[Sky.Theme] : null;
        AutoGenreStatus.Text = settings.Theme == LyricTheme.Auto ? "Auto · " + genreStatus : "";
        Sky.InvalidateVisual();
        SkyStage.Background = settings.Background == SkyBackground.Themed
            ? new RadialGradientBrush((Color)ColorConverter.ConvertFromString(design.Sky),
                (Color)ColorConverter.ConvertFromString(design.Edge))
            : SkyBrush.Create(settings.Background);
    }

    private nint GetDisplayMonitor()
    {
        nint handle = new WindowInteropHelper(this).Handle;
        return handle == 0 ? 0 : DisplayRefreshRate.MonitorFor(handle);
    }

    private void UpdateRefreshRate(bool force)
    {
        if (settings.RefreshRate is int manual)
        {
            frameTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / manual);
            return;
        }

        nint monitor = GetDisplayMonitor();
        if (!force && monitor == displayMonitor)
            return;

        displayMonitor = monitor;
        int rate = DisplayRefreshRate.Read(monitor) ?? NyxSettings.DefaultRate;
        frameTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / rate);
    }

    private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == DisplayChangedMessage)
            UpdateRefreshRate(force: true);

        return 0;
    }
}
