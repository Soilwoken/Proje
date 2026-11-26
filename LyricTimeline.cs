using System.Globalization;
using System.IO;

namespace Nyx;

internal sealed record TimedWord(TimeSpan Start, string Text);

internal static class LyricTimeline
{
    public static TimedWord[] Read(string path)
    {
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
