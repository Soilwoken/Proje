using System.Net;
using System.Net.Http;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Nyx;

internal sealed record GenreResult(LyricTheme? Theme, string Status, bool Retryable = false);

internal static class SongGenreLookup
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly SemaphoreSlim Gate = new(1);
    private static readonly Dictionary<(string, double, string), GenreResult> Cache = new();
    private static long nextMb;
    private const string Mb = "https://musicbrainz.org/ws/2/";
    private static readonly Dictionary<string,LyricTheme> Aliases = SongThemes.All
        .SelectMany((t,i) => t.Genres.Split('|').Select(g => (Name: Key(g), Theme: (LyricTheme)i)))
        .GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.First().Theme);
    static SongGenreLookup() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("NyxLyrics/1.0");

    internal static string Key(string? value) => Regex.Replace((value ?? "").Normalize(System.Text.NormalizationForm.FormKC)
        .ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
    internal static string TrackKey(string artist,string title,string album) =>
        string.Join("|",Key(artist),Key(title),Key(album));
    private static string Quote(string value) => "\"" + value.Replace("\\","\\\\").Replace("\"","\\\"") + "\"";
    private static IEnumerable<JsonNode> Rows(JsonNode? node) => (node as JsonArray)?.OfType<JsonNode>() ?? [];
    private sealed class GenreVotes : Dictionary<LyricTheme,double>
    {
        internal bool Inferred { get; init; }
    }

    // Nearest catalog phrase using binary word-vector cosine similarity. Require a
    // complete phrase so "classic" alone cannot imply either rock or classical.
    private static LyricTheme? Infer(string name)
    {
        var words = name.Split(' ');
        if (words.Length is < 2 or > 5 || words.Any(w => w is "not" or "no" or "never" or "anti" or "non"))
            return null;
        string padded = " " + name + " ";
        var scores = new Dictionary<LyricTheme,double>();
        foreach (var (phrase, theme) in Aliases)
        {
            if (!padded.Contains(" " + phrase + " ", StringComparison.Ordinal)) continue;
            if (!phrase.Contains(' ') && words.Any(w => w != phrase && !GenreModifiers.Contains(w) && !Aliases.ContainsKey(w)))
                continue;
            var score = Math.Sqrt((double)phrase.Split(' ').Distinct().Count() / words.Distinct().Count());
            scores[theme] = Math.Max(scores.GetValueOrDefault(theme),score);
        }
        var top = scores.OrderByDescending(p=>p.Value).Take(2).ToArray();
        return top.Length > 0 && top[0].Value >= 0.70 && top[0].Value - top.ElementAtOrDefault(1).Value >= 0.12
            ? top[0].Key : null;
    }

    private static readonly HashSet<string> GenreModifiers = new(
        "modern traditional melodic atmospheric instrumental contemporary experimental progressive underground symphonic orchestral acoustic electric vocal fusion revival neo alternative classic chamber psychedelic minimal technical avant garde".Split(' '));

    private static GenreVotes Votes(JsonNode? tags)
    {
        var unique = new Dictionary<string,double>();
        foreach (var tag in Rows(tags))
        {
            var name = Key(tag["name"]?.ToString());
            if (!double.TryParse(tag["count"]?.ToString() ?? "1",out var weight) || weight <= 0) continue;
            unique[name] = Math.Max(weight,unique.GetValueOrDefault(name));
        }
        bool infer = !unique.Keys.Any(Aliases.ContainsKey);
        var result = new GenreVotes { Inferred = infer };
        foreach (var (name, weight) in unique)
        {
            LyricTheme? match = Aliases.TryGetValue(name,out var exact) ? exact : infer ? Infer(name) : null;
            if (match is {} theme) result[theme] = result.GetValueOrDefault(theme) + weight;
        }
        double total = result.Values.Sum();
        foreach (var theme in result.Keys.ToArray()) result[theme] /= total;
        return result;
    }

    private static GenreResult? Decide(GenreVotes first, GenreVotes second,
        string label,bool artist = false)
    {
        var groups = new[]{first,second}.Where(g=>g.Count>0).ToArray();
        if (groups.Any(g=>!g.Inferred)) groups = groups.Where(g=>!g.Inferred).ToArray();
        else label += " · inferred from genre wording";
        var ranked = groups.SelectMany(g=>g).GroupBy(p=>p.Key).Select(g=>(Theme:g.Key,Weight:g.Sum(x=>x.Value)))
            .OrderByDescending(x=>x.Weight).ToArray();
        if (ranked.Length == 0) return null;
        double total = ranked.Sum(x=>x.Weight), share = ranked[0].Weight/total;
        if (share >= 0.5 && (ranked[0].Weight-ranked.ElementAtOrDefault(1).Weight)/total >= 0.15)
            return new(ranked[0].Theme,$"{label} · {Math.Round(100*share,MidpointRounding.AwayFromZero)}% of mapped tag weight");
        var broad = ranked.Where(x=>SongThemes.All[(int)x.Theme].Broad).ToArray();
        return artist && broad.Length==1 ? new(broad[0].Theme,label+" · mixed artist tags, broad match") : null;
    }

    internal static async Task<GenreResult> FindAsync(string artist,string title,string album,double duration,string apiKey,CancellationToken token,string? file = null)
    {
        if (Regex.IsMatch(title, @"(?:[\[(]|\s[-–—]\s)\s*night[\s-]?core(?:\s+(?:mix|edit|remix|version|cover))?\s*(?:[\])]|$)|^\s*night[\s-]?core\s+[-–—]\s+\S", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return new(LyricTheme.Nightcore,"Nightcore version label");
        await Task.Delay(650,token);
        GenreResult? audio = null;
        if (file != null)
        {
            audio = await EssentiaAudio.AnalyzeAsync(file,token);
            if (audio.Theme.HasValue || artist.Length==0 || title.Length==0) return audio;
        }
        await Gate.WaitAsync(token);
        try
        {
            var key = (TrackKey(artist,title,album),duration,apiKey);
            if (Cache.TryGetValue(key,out var cached)) return cached;
            var failures = new Dictionary<string,string>();
            async Task<JsonNode?> Read(string url,bool mb = false,string? source = null)
            {
                string service = source ?? (mb ? "MusicBrainz" : "Last.fm");
                if (failures.ContainsKey(service)) return null;
                if (mb)
                {
                    var wait = nextMb-Environment.TickCount64;
                    if (wait>0) await Task.Delay((int)wait,token);
                    nextMb = Environment.TickCount64+1100;
                }
                try
                {
                    using var response = await Client.GetAsync(url,token);
                    if (response.StatusCode==HttpStatusCode.NotFound) return null;
                    response.EnsureSuccessStatusCode();
                    var data = JsonNode.Parse(await response.Content.ReadAsStringAsync(token));
                    if (data?["error"] is { } error && error.ToString()!="6") failures[service]="API "+error;
                    return data;
                }
                catch (Exception ex) when (!token.IsCancellationRequested && ex is
                    (HttpRequestException or OperationCanceledException or System.Text.Json.JsonException))
                {
                    failures[service] = ex is HttpRequestException {StatusCode: {} status} ? "HTTP "+(int)status : "unreachable";
                    return null;
                }
            }
            async Task<GenreVotes> Last(bool artistOnly)
            {
                if (apiKey.Length==0) return new();
                var method = artistOnly ? "artist.getTopTags" : "track.getTopTags";
                var url = $"https://ws.audioscrobbler.com/2.0/?method={method}&format=json&autocorrect=0&artist={Uri.EscapeDataString(artist)}&api_key={Uri.EscapeDataString(apiKey)}";
                if (!artistOnly) url += "&track="+Uri.EscapeDataString(title);
                return Votes((await Read(url))?["toptags"]?["tag"]);
            }
            var song = await Last(false);
            var result = Decide(song,new(),"Last.fm song tags");
            if (result is null || song.Count <= 1 || song.Inferred)
            {
                var query = $"recording:{Quote(title)} AND artist:{Quote(artist)}";
                var data = await Read(Mb+"recording/?fmt=json&limit=25&query="+Uri.EscapeDataString(query),true);
                bool Credit(JsonNode c) => Key((c["name"] ?? c["artist"]?["name"])?.ToString())==Key(artist);
                var matches = Rows(data?["recordings"]).Where(r=>Key(r["title"]?.ToString())==Key(title)
                    && Rows(r["artist-credit"]).Any(Credit)
                    && !(duration>0 && double.TryParse(r["length"]?.ToString(),out var ms) && ms>0 && Math.Abs(ms/1000-duration)>8)).ToArray();
                var albums = matches.Where(r=>album.Length>0 && Rows(r["releases"]).Any(a=>Key(a["title"]?.ToString())==Key(album))).ToArray();
                var pool = albums.Length>0 ? albums : matches;
                var recording = pool.Length==1 ? Votes((await Read(Mb+"recording/"+pool[0]["id"]+"?inc=genres&fmt=json",true))?["genres"]) : new();
                string Label(GenreVotes a,GenreVotes b) =>
                    string.Join(" + ",new[]{a.Count>0 && (!a.Inferred || b.Inferred || b.Count==0)?"Last.fm":null,
                        b.Count>0 && (!b.Inferred || a.Inferred || a.Count==0)?"MusicBrainz":null}.OfType<string>());
                result = Decide(song,recording,Label(song,recording)+" song tags");
                if (result is null && pool.Length==1 && Guid.TryParse(pool[0]["id"]?.ToString(),out var mbid))
                {
                    var archive = await Read($"https://acousticbrainz.org/api/v1/{mbid}/high-level",source:"AcousticBrainz");
                    var prediction = archive?["highlevel"]?["genre_rosamerica"];
                    string? style = prediction?["value"]?.ToString() switch
                    {
                        "cla"=>"classical","dan"=>"dance","hip"=>"hip hop","jaz"=>"jazz","pop"=>"pop","rhy"=>"r b","roc"=>"rock",_=>null
                    };
                    if (style!=null && prediction?["probability"] is JsonValue v && v.TryGetValue<double>(out var score) && score is >= 0.65 and <= 1)
                        result = new(Aliases[style],$"Essentia archive · {style} · {score:P0} model score");
                }
                if (result is null)
                {
                    var artistTags = await Last(true);
                    var ids = matches.SelectMany(r=>Rows(r["artist-credit"])).Where(Credit)
                        .Select(c=>c["artist"]?["id"]?.ToString()).OfType<string>().ToHashSet();
                    if (ids.Count==0)
                    {
                        var artists = await Read(Mb+"artist/?fmt=json&limit=25&query="+Uri.EscapeDataString("artist:"+Quote(artist)),true);
                        foreach (var a in Rows(artists?["artists"]))
                            if (Key(a["name"]?.ToString())==Key(artist) && a["id"] is {} id) ids.Add(id.ToString());
                    }
                    var mbArtist = ids.Count==1 ? Votes((await Read(Mb+"artist/"+ids.Single()+"?inc=genres&fmt=json",true))?["genres"]) : new();
                    result = Decide(artistTags,mbArtist,Label(artistTags,mbArtist)+" artist fallback",true);
                }
            }
            if (result is null)
            {
                var matches = SongThemes.All.Where(t=>t.Artists.Split('|').Any(a=>a.Length>0 && Key(a)==Key(artist))).ToArray();
                if (matches.Length==1) return new((LyricTheme)Array.IndexOf(SongThemes.All,matches[0]),"Offline artist match · "+artist);
                if (failures.GetValueOrDefault("MusicBrainz") == "HTTP 503")
                    return new(null,"MusicBrainz temporarily unavailable · showing Starlight",true);
                return new(null,string.Join(" · ",failures.Select(p=>p.Key+" "+p.Value).Concat(audio is null ? Array.Empty<string>() : new[]{audio.Status}).Append("No clear genre match")));
            }
            if (failures.Count==0)
            {
                if (Cache.Count>=512) Cache.Clear();
                Cache[key]=result;
            }
            return result;
        }
        finally { Gate.Release(); }
    }

}
