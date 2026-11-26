using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Nyx;

internal sealed class LrcLibClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly SemaphoreSlim RequestGate = new(1);
    private static DateTimeOffset nextRequest;

    public async Task<TimedWord[]> FindAsync(SpotifyTrack track, double duration, CancellationToken token)
    {
        string query = $"track_name={Uri.EscapeDataString(track.Title)}&artist_name={Uri.EscapeDataString(track.Artist)}";
        if (!string.IsNullOrWhiteSpace(track.Album))
            query += $"&album_name={Uri.EscapeDataString(track.Album)}";
        if (duration is >= 1 and <= 3600)
            query += $"&duration={Math.Round(duration).ToString(CultureInfo.InvariantCulture)}";

        await RequestGate.WaitAsync(token);
        try
        {
            TimeSpan delay = nextRequest - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, token);

            using var request = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net/api/get?" + query);
            request.Headers.UserAgent.ParseAdd("Nyx/1.0");
            using var response = await Http.SendAsync(request, token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return [];

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retry = response.Headers.RetryAfter;
                var wait = retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow) ?? TimeSpan.FromMinutes(1);
                nextRequest = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(Math.Max(1, wait.TotalSeconds) + Random.Shared.NextDouble());
            }

            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            return json.RootElement.TryGetProperty("syncedLyrics", out var synced) && synced.ValueKind == JsonValueKind.String
                ? LrcWordTiming.Estimate(synced.GetString()!, duration)
                : [];
        }
        finally
        {
            var earliestRequest = DateTimeOffset.UtcNow.AddMilliseconds(500);
            if (nextRequest < earliestRequest)
                nextRequest = earliestRequest;
            RequestGate.Release();
        }
    }
}

internal static class LrcWordTiming
{
    private static readonly Regex Timestamp = new(@"\G\[(\d{1,4}):([0-5]\d(?:\.\d{1,3})?)\]");
    private static readonly Regex Offset = new(@"(?im)^\s*\[offset:([+-]?\d+)\]");

    public static TimedWord[] Estimate(string lyrics, double duration)
    {
        var offset = Offset.Match(lyrics);
        int.TryParse(offset.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int milliseconds);
        var lines = new SortedDictionary<double, string[]>();
        using var reader = new StringReader(lyrics);
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            var timestamps = Timestamp.Matches(line);
            if (timestamps.Count == 0)
                continue;

            var words = line[(timestamps[^1].Index + timestamps[^1].Length)..]
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            foreach (Match stamp in timestamps)
            {
                double start = 60 * double.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture)
                    + double.Parse(stamp.Groups[2].Value, CultureInfo.InvariantCulture)
                    - milliseconds / 1000.0;
                if (duration <= 0 || start < duration)
                    lines.TryAdd(Math.Max(0, start), words);
            }
        }

        var result = new List<TimedWord>();
        var sorted = lines.ToArray();
        for (int i = 0; i < sorted.Length; i++)
        {
            var (start, words) = sorted[i];
            if (words.Length == 0)
                continue;

            // Limit the estimate across instrumental gaps. A blank timestamp can mark the end of a line.
            double end = start + words.Length * 0.45;
            if (i + 1 < sorted.Length)
                end = Math.Min(end, sorted[i + 1].Key);
            if (duration > 0)
                end = Math.Min(end, duration);

            for (int word = 0; word < words.Length; word++)
                result.Add(new(TimeSpan.FromSeconds(start + (end - start) * word / words.Length), words[word]));
        }

        return [.. result];
    }
}
