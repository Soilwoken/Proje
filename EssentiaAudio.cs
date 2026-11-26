using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Nyx;

internal static class EssentiaAudio
{
    private static readonly Dictionary<(string,long,long),GenreResult> Cache = new();
    private static readonly Dictionary<string,LyricTheme> Styles = SongThemes.All
        .SelectMany((t,i)=>t.Genres.Split('|').Select(g=>(Tag:SongGenreLookup.Key(g), Theme:(LyricTheme)i)))
        .GroupBy(p=>p.Tag).ToDictionary(g=>g.Key,g=>g.First().Theme);

    internal static async Task<GenreResult> AnalyzeAsync(string path,CancellationToken token)
    {
        try
        {
            var info = new FileInfo(path);
            var key = (info.FullName,info.Length,info.LastWriteTimeUtc.Ticks);
            lock (Cache) if (Cache.TryGetValue(key,out var cached)) return cached;
            var start = new ProcessStartInfo("wsl.exe") { UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardOutput=true, RedirectStandardError=true };
            foreach (var arg in new[]{"--cd",Path.Combine(AppContext.BaseDirectory,"Essentia"),"--exec",
                "sh","-c","exec \"$HOME/.local/share/nyx-essentia/venv/bin/python\" analyze.py \"$1\"","nyx",info.FullName})
                start.ArgumentList.Add(arg);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            try { await Task.WhenAll(process.WaitForExitAsync(timeout.Token),output,errors); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree:true);
                throw;
            }
            if (process.ExitCode!=0) return new(null,"Essentia unavailable · check WSL setup and audio file");
            using var json = JsonDocument.Parse(await output);
            var scores = new Dictionary<LyricTheme,double>();
            double total = 0;
            foreach (var row in json.RootElement.EnumerateArray())
            {
                var label = row.GetProperty("style").GetString()!.Split("---");
                var style = SongGenreLookup.Key(label[^1]);
                if (label[0]=="Classical" && style is "modern" or "contemporary") style="contemporary classical";
                if (label[0]=="Electronic" && style=="hardcore") style="hardcore techno";
                double score = row.GetProperty("score").GetDouble();
                total += score;
                if (Styles.TryGetValue(style,out var theme)) scores[theme]=scores.GetValueOrDefault(theme)+score;
            }
            var ranked = scores.OrderByDescending(p=>p.Value).ToArray();
            if (ranked.Length==0 || ranked[0].Value<0.2 || ranked[0].Value/total<0.45 ||
                (ranked[0].Value-ranked.ElementAtOrDefault(1).Value)/total<0.12)
                return new(null,"Essentia · mixed or unsupported styles");
            var result = new GenreResult(ranked[0].Key,"Essentia Discogs400 · local audio");
            lock (Cache) { if (Cache.Count>=512) Cache.Clear(); Cache[key]=result; }
            return result;
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is (IOException or Win32Exception
            or UnauthorizedAccessException or OperationCanceledException or JsonException or InvalidOperationException))
        {
            return new(null,"Essentia audio analysis unavailable");
        }
    }
}
