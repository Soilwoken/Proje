using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Nyx;

public partial class PlayerWindow : Window
{
    private static readonly TimedWord[] DemoWords =
    [
        new(TimeSpan.FromSeconds(0.4), "Even"),
        new(TimeSpan.FromSeconds(0.8), "the"),
        new(TimeSpan.FromSeconds(1.2), "silence"),
        new(TimeSpan.FromSeconds(1.75), "has"),
        new(TimeSpan.FromSeconds(2.1), "a"),
        new(TimeSpan.FromSeconds(2.5), "thousand"),
        new(TimeSpan.FromSeconds(3.0), "stars"),
        new(TimeSpan.FromSeconds(5.1), "Follow"),
        new(TimeSpan.FromSeconds(5.5), "their"),
        new(TimeSpan.FromSeconds(5.9), "light"),
        new(TimeSpan.FromSeconds(6.3), "through"),
        new(TimeSpan.FromSeconds(6.85), "night"),
        new(TimeSpan.FromSeconds(8.9), "Let"),
        new(TimeSpan.FromSeconds(9.3), "the"),
        new(TimeSpan.FromSeconds(9.7), "sky"),
        new(TimeSpan.FromSeconds(10.15), "sing"),
        new(TimeSpan.FromSeconds(10.65), "home")
    ];

    private readonly Stopwatch demoClock = new();
    private readonly DispatcherTimer frameTimer;
    private TimedWord[] words = [];
    private MediaPlayer? player;
    private string sourceName = "";
    private bool finished;

    public PlayerWindow()
    {
        InitializeComponent();
        frameTimer = new DispatcherTimer(DispatcherPriority.Render);
        frameTimer.Tick += (_, _) => RenderFrame();
        InitializeSettings();
    }

    private void DemoClick(object sender, RoutedEventArgs e)
    {
        ResetSource(DemoWords, "Silent demo");
        StartPlayback();
    }

    private void OpenSongClick(object sender, RoutedEventArgs e)
    {
        var audio = new OpenFileDialog
        {
            Title = "Choose a song",
            Filter = "Audio files|*.mp3;*.wav;*.wma;*.m4a;*.aac|All files|*.*"
        };
        if (audio.ShowDialog(this) != true)
            return;

        var lyrics = new OpenFileDialog
        {
            Title = "Choose the word timing file",
            InitialDirectory = Path.GetDirectoryName(audio.FileName),
            Filter = "Word timing files (*.txt)|*.txt"
        };
        if (lyrics.ShowDialog(this) != true)
            return;

        TimedWord[] loadedWords;
        try
        {
            loadedWords = LyricTimeline.Read(lyrics.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            MessageBox.Show(this, ex.Message, "Could not read word timings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ResetSource(loadedWords, Path.GetFileNameWithoutExtension(audio.FileName));
        ReadFileTheme(audio.FileName);
        StageHint.Text = "Opening audio…";
        StatusText.Text = sourceName;
        player = new MediaPlayer();
        player.MediaOpened += (media, _) =>
        {
            if (ReferenceEquals(media, player))
                StartPlayback();
        };
        player.MediaEnded += (media, _) =>
        {
            if (ReferenceEquals(media, player))
                FinishPlayback();
        };
        player.MediaFailed += (media, failure) =>
        {
            if (ReferenceEquals(media, player))
                ShowAudioError(failure.ErrorException);
        };
        try
        {
            player.Open(new Uri(audio.FileName));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        {
            ShowAudioError(ex);
        }
    }

    private void ShowAudioError(Exception error)
    {
        ResetSource([], "");
        StageHint.Text = "Could not play this audio file";
        StatusText.Text = error.Message;
        StatusText.ToolTip = error.Message;
    }

    private void ReadFileTheme(string fileName)
    {
        // Windows' property handlers expose tags for the audio formats installed on this PC.
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null) { SetSongTheme(null,sourceName,null,file:fileName); return; }
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic folder = shell.NameSpace(Path.GetDirectoryName(fileName));
            dynamic item = folder.ParseName(Path.GetFileName(fileName));
            string Tag(string key) => item.ExtendedProperty(key) switch
            {
                string value => value,
                string[] values => string.Join(" ", values),
                _ => ""
            };
            string title = Tag("System.Title");
            SetSongTheme(Tag("System.Music.Artist"),
                title.Length == 0 ? sourceName : title, Tag("System.Music.AlbumTitle"),
                double.TryParse(Convert.ToString(item.ExtendedProperty("System.Media.Duration")), out double ticks) ? ticks / TimeSpan.TicksPerSecond : 0,fileName);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
            or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException)
        {
            SetSongTheme(null,sourceName,null,file:fileName);
        }
    }

    private void PlayClick(object sender, RoutedEventArgs e)
    {
        if (frameTimer.IsEnabled)
        {
            player?.Pause();
            demoClock.Stop();
            frameTimer.Stop();
            PlayButton.Content = "_Play";
            StatusText.Text = sourceName + " · Paused";
            return;
        }

        if (finished)
            Rewind();
        StartPlayback();
    }

    private void RestartClick(object sender, RoutedEventArgs e)
    {
        Rewind();
        StartPlayback();
    }

    private void ResetSource(TimedWord[] timeline, string name)
    {
        StopFollowingSpotify();
        frameTimer.Stop();
        ClosePlayer();
        demoClock.Reset();
        words = timeline;
        sourceName = name;
        SetSongTheme(null, name, null);
        finished = false;
        PlayButton.IsEnabled = false;
        RestartButton.IsEnabled = false;
        PlayButton.Content = "_Play";
        ClockText.Text = "00:00.0";
        StatusText.ToolTip = null;
        Sky.ShowFrame([], TimeSpan.Zero);
        StageHint.Visibility = Visibility.Visible;
    }

    private void Rewind()
    {
        if (player is not null)
            player.Position = TimeSpan.Zero;

        demoClock.Reset();
        finished = false;
    }

    private void StartPlayback()
    {
        if (player is null)
            demoClock.Start();
        else
            player.Play();

        PlayButton.IsEnabled = true;
        RestartButton.IsEnabled = true;
        PlayButton.Content = "_Pause";
        StageHint.Text = "Waiting for the first word…";
        StatusText.Text = sourceName;
        frameTimer.Start();
        RenderFrame();
    }

    private void RenderFrame()
    {
        if (spotifySession is not null)
        {
            RenderSpotifyFrame();
            return;
        }

        // Read the audio playhead on each frame to keep the words in sync.
        TimeSpan position = player?.Position ?? demoClock.Elapsed;
        Sky.ShowFrame(words, position, ReferenceEquals(words, DemoWords) ? null : sourceName);
        ClockText.Text = position.ToString(@"mm\:ss\.f");
        StageHint.Visibility = position < words[0].Start ? Visibility.Visible : Visibility.Collapsed;

        if (player is null && (position - words[^1].Start).TotalSeconds >= ConstellationView.WordLifetimeSeconds)
            FinishPlayback();
    }

    private void FinishPlayback()
    {
        frameTimer.Stop();
        demoClock.Stop();
        finished = true;
        PlayButton.Content = "_Play";
        StatusText.Text = sourceName + " · Finished";
        Sky.ShowFrame([], TimeSpan.Zero);
        StageHint.Text = "Playback finished";
        StageHint.Visibility = Visibility.Visible;
    }

    private void ClosePlayer()
    {
        MediaPlayer? oldPlayer = player;
        player = null;
        oldPlayer?.Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        StopFollowingSpotify();
        frameTimer.Stop();
        ClosePlayer();
        genreRequest?.Cancel();
        base.OnClosed(e);
    }
}
