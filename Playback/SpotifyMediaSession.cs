using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Nyx;

internal sealed record SpotifyTrack(string Title, string Artist, string Album);

internal sealed record SpotifySnapshot(
    string? Title, string? Artist, string? Album, bool Playing, double Rate,
    double PositionSeconds, double DurationSeconds, DateTimeOffset Updated, string? Error, string? Genre = null)
{
    public SpotifyTrack? Track => string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Artist)
        ? null : new(Title, Artist, Album ?? "");

    public bool HasTimeline => Updated.Year > 1601 || DurationSeconds > 0 || PositionSeconds > 0;

    public TimeSpan Position
    {
        get
        {
            double seconds = PositionSeconds;
            if (Playing && Updated.Year > 1601)
                seconds += Math.Max(0, (DateTimeOffset.UtcNow - Updated).TotalSeconds) * Rate;

            return TimeSpan.FromSeconds(Math.Clamp(seconds, 0, DurationSeconds > 0 ? DurationSeconds : 86400));
        }
    }
}

internal static class SpotifyMediaSession
{
    public static async Task FollowAsync(Action<SpotifySnapshot> update, CancellationToken cancellationToken)
    {
        using Stream script = typeof(SpotifyMediaSession).Assembly
            .GetManifestResourceStream("Nyx.SpotifyMediaSession.ps1")
            ?? throw new InvalidOperationException("The Windows media helper is missing.");
        using var reader = new StreamReader(script);

        // Windows PowerShell provides the built-in WinRT projection for the media session API.
        string executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        string command = Convert.ToBase64String(Encoding.Unicode.GetBytes(reader.ReadToEnd()));
        var start = new ProcessStartInfo(executable)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        foreach (string argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", command })
            start.ArgumentList.Add(argument);

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the Windows media helper.");
        try
        {
            while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
            {
                SpotifySnapshot? snapshot = JsonSerializer.Deserialize<SpotifySnapshot>(line);
                if (snapshot?.Error is { } error)
                    throw new InvalidOperationException(error);
                if (snapshot is not null)
                    update(snapshot);
            }

            throw new InvalidOperationException("The Windows media helper stopped.");
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }
    }
}
