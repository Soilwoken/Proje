using System.Globalization;
using System.IO;

namespace Nyx;

internal sealed record TimedWord(TimeSpan Start, string Text);

internal static class LyricTimeline
{
    public const string FileFilter = "Timed lyrics (*.txt, *.lrc, *.srt)|*.txt;*.lrc;*.srt|All files|*.*";

    public static TimedWord[] Read(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is ".lrc" or ".srt")
        {
            string lyrics = File.ReadAllText(path);
            var timed = extension == ".lrc" ? LrcWordTiming.Estimate(lyrics, 0) : ReadSubtitles(lyrics);
            if (timed.Length == 0) throw new FormatException("No timed lyrics found in this file.");
            return timed;
        }
        var words = new List<TimedWord>();
        int lineNumber = 0;
        foreach (string rawLine in File.ReadLines(path))
        {
            lineNumber++;
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            int separator = line.IndexOfAny([' ', '\t']);
            if (separator < 0 ||
                !double.TryParse(line.AsSpan(0, separator), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out double seconds) ||
                !double.IsFinite(seconds) || seconds < 0 || seconds >= TimeSpan.MaxValue.TotalSeconds)
            {
                throw new FormatException($"Line {lineNumber} needs a timestamp in seconds and one word, like 1.25 moon.");
            }

            string word = line[(separator + 1)..].Trim();
            if (word.Any(char.IsWhiteSpace))
                throw new FormatException($"Line {lineNumber} has more than one word. Give each word its own line.");

            TimeSpan start = TimeSpan.FromSeconds(seconds);
            if (words.Count > 0 && start < words[^1].Start)
                throw new FormatException($"Line {lineNumber} comes before the previous word. Put timestamps in ascending order.");

            words.Add(new TimedWord(start, word));
        }

        if (words.Count == 0)
            throw new FormatException("The timing file has no words. Add one timestamp and word per line.");

        return [.. words];
    }

    private static TimedWord[] ReadSubtitles(string lyrics)
    {
        var words = new List<TimedWord>();
        foreach (string block in System.Text.RegularExpressions.Regex.Split(lyrics.ReplaceLineEndings("\n").Trim(), @"\n[ \t]*\n+"))
        {
            string[] lines = block.Split('\n');
            int i = int.TryParse(lines[0], out _) ? 1 : 0;
            if (i >= lines.Length) throw new FormatException("Missing subtitle cue.");
            var times = lines[i].Split("-->", StringSplitOptions.TrimEntries);
            const string format = @"hh\:mm\:ss\,fff";
            if (times.Length != 2 ||
                !TimeSpan.TryParseExact(times[0], format, CultureInfo.InvariantCulture, out var start) ||
                !TimeSpan.TryParseExact(times[1], format, CultureInfo.InvariantCulture, out var end) || end <= start)
                throw new FormatException("Expected an SRT cue such as 00:00:01,000 --> 00:00:03,000.");
            var caption = System.Text.RegularExpressions.Regex.Replace(string.Join(" ", lines.Skip(i + 1)), "</?(?:b|i|u)>", "");
            string[] tokens = caption.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            for (int j = 0; j < tokens.Length; j++)
                words.Add(new(start + (end - start) * ((double)j / tokens.Length), tokens[j]));
        }
        return words.OrderBy(word => word.Start).ToArray();
    }
    // Find the first word after the playback position, including when playback jumps.
    public static int CountThrough(IReadOnlyList<TimedWord> words, TimeSpan position)
    {
        int low = 0;
        int high = words.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (words[middle].Start <= position)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }
}
