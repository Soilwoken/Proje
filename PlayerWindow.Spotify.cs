using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace Nyx;

public partial class PlayerWindow
{
    private readonly LrcLibClient lyricService = new();
    private readonly Dictionary<SpotifyTrack, TimedWord[]> automaticTimings = new();
    private readonly Dictionary<SpotifyTrack, TimedWord[]> exactTimings = new();
    private CancellationTokenSource? spotifySession;
    private CancellationTokenSource? lyricLookup;
    private SpotifySnapshot? spotifyPlayback;
    private SpotifyTrack? spotifyTrack;
    private string? spotifyFigureKey;
    private string spotifyHint = "";

    private async void SpotifyClick(object sender, RoutedEventArgs e)
    {
        bool disconnect = spotifySession is not null;
        ResetSource([], "");
        if (disconnect)
        {
            StatusText.Text = "";
            StageHint.Text = "Play the demo or open a song";
            return;
        }

        var session = new CancellationTokenSource();
        spotifySession = session;
        SpotifyButton.Content = "Stop _Spotify";
        StatusText.Text = "Spotify";
        spotifyHint = "Looking for the Spotify desktop app…";
        frameTimer.Start();

        try
        {
            await SpotifyMediaSession.FollowAsync(UpdateSpotify, session.Token);
        }
        catch (OperationCanceledException) when (session.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or IOException or JsonException)
        {
            if (ReferenceEquals(spotifySession, session))
            {
                ResetSource([], "");
                StageHint.Text = "Could not connect to Windows media controls";
                StatusText.Text = ex.Message;
                StatusText.ToolTip = ex.Message;
            }
        }
        finally
        {
            session.Dispose();
        }
    }

    private void UpdateSpotify(SpotifySnapshot snapshot)
    {
        if (snapshot.Track != spotifyTrack)
            SetSongTheme(snapshot.Artist, snapshot.Title, snapshot.Album, snapshot.DurationSeconds);
        spotifyPlayback = snapshot;
        SpotifyTrack? track = snapshot.Track;
        if (track == spotifyTrack)
        {
            if (track is null)
                spotifyHint = "Play a song in the Spotify desktop app";
            return;
        }

        lyricLookup?.Cancel();
        lyricLookup = null;
        spotifyTrack = track;
        spotifyFigureKey = track is null ? null : $"{track.Artist} / {track.Title} / {track.Album}";
        words = [];
        TimingButton.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;

        if (track is null)
        {
            StatusText.Text = "Spotify";
            spotifyHint = "Play a song in the Spotify desktop app";
        }
        else if (exactTimings.TryGetValue(track, out var exact))
        {
            SetSpotifyLyrics(exact, "Custom word timings");
        }
        else if (automaticTimings.TryGetValue(track, out var automatic))
        {
            SetSpotifyLyrics(automatic, "LRCLIB · estimated word timing");
        }
        else
        {
            StatusText.Text = SpotifyStatus("Looking up lyrics");
            spotifyHint = "Looking up lyrics in LRCLIB…";
            _ = LoadSpotifyLyricsAsync(track, snapshot.DurationSeconds);
        }
    }

    private async Task LoadSpotifyLyricsAsync(SpotifyTrack track, double duration)
    {
        using var lookup = new CancellationTokenSource();
        lyricLookup = lookup;
        try
        {
            TimedWord[] found = await lyricService.FindAsync(track, duration, lookup.Token);
            if (lookup.IsCancellationRequested)
                return;

            if (found.Length > 0)
                automaticTimings[track] = found;
            SetSpotifyLyrics(found, "LRCLIB · estimated word timing");
        }
        catch (OperationCanceledException) when (lookup.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or JsonException)
        {
            if (!lookup.IsCancellationRequested)
            {
                spotifyHint = "Could not reach LRCLIB. You can still load word timings.";
                StatusText.Text = SpotifyStatus("Lyrics lookup failed");
            }
        }
        finally
        {
            if (ReferenceEquals(lyricLookup, lookup))
                lyricLookup = null;
        }
    }

    private void TimingClick(object sender, RoutedEventArgs e)
    {
        SpotifyTrack? track = spotifyTrack;
        if (track is null)
            return;

        var picker = new OpenFileDialog
        {
            Title = $"Choose word timings for {track.Title}",
            Filter = "Word timing files (*.txt)|*.txt"
        };
        if (picker.ShowDialog(this) != true)
            return;

        TimedWord[] exact;
        try
        {
            exact = LyricTimeline.Read(picker.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            MessageBox.Show(this, ex.Message, "Could not read word timings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        exactTimings[track] = exact;
        // Spotify can advance to the next song while the file picker is open.
        if (track == spotifyTrack)
        {
            lyricLookup?.Cancel();
            SetSpotifyLyrics(exact, "Custom word timings");
        }
    }

    private void SetSpotifyLyrics(TimedWord[] timeline, string source)
    {
        words = timeline;
        StatusText.Text = SpotifyStatus(timeline.Length == 0 ? "No synced lyrics" : source);
        spotifyHint = timeline.Length == 0
            ? "No synced lyrics found. Load word timings to use this track."
            : "Waiting for the first word…";
    }

    private string SpotifyStatus(string detail) => $"{spotifyTrack?.Title} · {spotifyTrack?.Artist} · {detail}";

    private void RenderSpotifyFrame()
    {
        bool hasTimeline = spotifyPlayback is { Track: not null, HasTimeline: true };
        TimeSpan position = hasTimeline ? spotifyPlayback!.Position : TimeSpan.Zero;
        Sky.ShowFrame(hasTimeline ? words : [], position, spotifyFigureKey);
        ClockText.Text = position.ToString(@"mm\:ss\.f");
        if (spotifyTrack is not null && !hasTimeline)
        {
            StageHint.Text = "Spotify has not shared its playback position. Try seeking in Spotify.";
            StageHint.Visibility = Visibility.Visible;
        }
        else
        {
            StageHint.Text = spotifyHint;
            StageHint.Visibility = words.Length == 0 || position < words[0].Start
                ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void StopFollowingSpotify()
    {
        var session = spotifySession;
        spotifySession = null;
        session?.Cancel();
        lyricLookup?.Cancel();
        lyricLookup = null;
        spotifyPlayback = null;
        spotifyTrack = null;
        spotifyFigureKey = null;
        SpotifyButton.Content = "_Spotify";
        TimingButton.Visibility = Visibility.Collapsed;
    }
}
