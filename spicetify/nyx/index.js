const nyxDesigns = new Map(nyxCatalog.map(entry => [entry.Name, {
    ...entry,
    artwork: nyxArtwork[entry.Artwork],
    outline: new Path2D(entry.Shape),
    etching: new Path2D(entry.Detail),
    scenery: new Path2D(entry.Scene),
    inlay: new Path2D(entry.Inlay),
    link: new Path2D(entry.Link),
    linkDetail: new Path2D(entry.LinkDetail)
}]));

const nyxExact = new Map();
const nyxPalette = {
    Violet: ["#291a37", "#0e0b16"],
    Midnight: ["#182d47", "#080d16"],
    Wine: ["#391b2a", "#110a10"],
    Black: ["#050505", "#000"]
};
const nyxEase = value => {
    const x = Math.max(0, Math.min(1, value));
    return x * x * (3 - 2 * x);
};

function nyxParseExact(text) {
    const words = [];
    for (const [index, raw] of text.split(/\r?\n/).entries()) {
        const line = raw.trim();
        if (!line || line.startsWith("#")) continue;
        const match = /^(\d+(?:\.\d+)?)\s+(\S+)$/u.exec(line);
        const start = match && Number(match[1]);
        if (!match || !Number.isFinite(start) || (words.length && start < words[words.length - 1].start))
            throw Error("Check line " + (index + 1) + ". Use ascending seconds and one word per line.");
        words.push({start, text: match[2]});
    }
    if (!words.length) throw Error("The timing file contains no words.");
    return words;
}

function nyxEstimate(lrc, duration) {
    const lines = [];
    const offset = Number(lrc.match(/^\s*\[offset:([+-]?\d+)\]/im)?.[1] || 0) / 1000;
    for (const raw of lrc.split(/\r?\n/)) {
        const prefix = raw.trim().match(/^(?:\[\d+:[0-5]\d(?:\.\d+)?\])+/);
        if (!prefix) continue;
        const words = raw.trim().slice(prefix[0].length).trim().split(/\s+/).filter(Boolean);
        for (const m of prefix[0].matchAll(/\[(\d+):([\d.]+)\]/g))
            lines.push({start: Math.max(0, Number(m[1]) * 60 + Number(m[2]) - offset), words});
    }
    lines.sort((a,b) => a.start - b.start);
    return lines.flatMap(({start, words}, i) => {
        const end = Math.min(lines[i+1]?.start ?? Infinity, duration || Infinity, start + words.length * 0.45);
        return end <= start ? [] : words.map((text, j) => ({start: start + (end-start)*j/words.length, text}));
    });
}

function nyxLayout(words, uri, width, height, sessionSeed) {
    let seed = sessionSeed;
    for (const ch of uri) seed = Math.imul(seed, 31) + ch.charCodeAt(0);
    function random() {
        seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
        return seed / 4294967296;
    }
    const points = [];
    const capacity = width < 180 || height < 120 ? 1 : width < 400 || height < 240 ? 2 : 4;
    const side = Math.max(18, width * 0.10) + 5;
    const xMargin = Math.min(side, width / 2);
    const top = Math.min(21, height / 2);
    const spaceY = Math.max(0, height - top - 51);
    let first = 0;
    for (const [i, word] of words.entries()) {
        first = Math.max(first, i - capacity + 1);
        while (first < i && word.start - words[first].start >= 4) first++;
        let x, y, clear;
        for (let attempt = 0; ; attempt++) {
            x = xMargin + random() * (width - 2 * xMargin);
            y = top + random() * spaceY;
            clear = true;
            for (let j = first; j < i; j++) {
                if (Math.abs(x - points[j][0]) < 2 * side && Math.abs(y - points[j][1]) < 74) {
                    clear = false;
                    break;
                }
            }
            if (clear) break;
            // Retire the oldest footprint when the remaining area is too tight.
            if (attempt % 32 === 31) first++;
        }
        const nextGap = words[i+1] ? words[i+1].start - word.start :
            (i ? word.start - words[i-1].start : 0.5);
        const duration = Math.max(0.08, Math.min(1.65, nextGap * 0.85));
        points.push([x, y, duration, first]);
    }
    return points;
}

function nyxAfter(list, value, key) {
    let lo = 0, hi = list.length;
    while (lo < hi) {
        const mid = Math.floor((lo + hi) / 2);
        if (list[mid][key] <= value) lo = mid + 1;
        else hi = mid;
    }
    return lo;
}

const nyxPetal = new Path2D("M -1,1 C -4,0 -10,-4 -9,-9 C -9,-13 -6,-15 -3,-14 C 0,-13 3,-17 7,-14 C 12,-11 9,-6 6,-4 C 3,-2 0,-2 -1,1 Z");
const nyxFold = new Path2D("M -8,-10 C -7,-14 -4,-14 -2,-13 C 1,-12 4,-16 7,-13 C 4,-14 3,-11 0,-11 C -3,-11 -5,-14 -8,-10 Z");
const nyxSpiral = new Path2D("M -3,1 C -4,-3 2,-5 4,-1 C 5,2 1,4 -1,2 C -3,0 0,-2 1,0");
const nyxThorn = new Path2D("M -3,0 Q 0,-2 -2,-6 L -5,-11 Q 2,-8 4,0 Z");
const nyxCalyx = new Path2D("M-2 6 Q-9 8 -14 13 Q-12 5 -6 1Z M5 4 Q10 3 15 6 Q11 10 3 8Z M0 7 L-2 16 4 9Z");

function nyxLink(ctx, x, y, dx, dy, growth, design) {
    const inset = 9;
    const span = Math.hypot(dx, dy) - 2 * inset;
    if (span <= 0 || growth <= 0) return;
    const repeats = Math.max(1, Math.round(span / 32));
    const visible = repeats * 32 * growth;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(Math.atan2(dy, dx));
    ctx.translate(inset, 0);
    ctx.scale(span / (repeats * 32), 1);
    ctx.beginPath();
    ctx.rect(0, -9, visible, 18);
    ctx.clip();
    for (let offset = 0; offset < visible; offset += 32) {
        ctx.lineWidth = 1.35;
        ctx.strokeStyle = design.Accent;
        ctx.stroke(design.link);
        ctx.lineWidth = 0.95;
        ctx.strokeStyle = design.Light;
        ctx.stroke(design.linkDetail);
        ctx.translate(32, 0);
    }
    ctx.restore();
}

function nyxStem(ctx, x, y, dx, dy, growth) {
    const length = Math.hypot(dx, dy);
    if (!length || !growth) return;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(Math.atan2(dy, dx));
    ctx.beginPath();
    ctx.rect(-2, -24, length * growth + 2, 48);
    ctx.clip();
    ctx.strokeStyle = "#789277";
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.bezierCurveTo(length / 3, -16, length * 2 / 3, 16, length, 0);
    ctx.stroke();
    ctx.fillStyle = "#98a786";
    for (const t of [0.25, 0.50, 0.75]) {
        const sprout = nyxEase((growth - t) / 0.24);
        if (!sprout) continue;
        const base = 48 * t * (1 - t) * (2 * t - 1);
        ctx.save();
        ctx.translate(length * t, base);
        ctx.scale(sprout, (t === 0.5 ? -1 : 1) * sprout);
        ctx.fill(nyxThorn);
        ctx.restore();
    }
    ctx.restore();
}

function nyxRose(ctx, x, y, bloom, silver) {
    ctx.save();
    ctx.translate(x, y);
    ctx.save();
    ctx.scale(0.35 + 0.65 * bloom, 0.35 + 0.65 * bloom);
    ctx.fillStyle = "#789277";
    ctx.fill(nyxCalyx);
    ctx.restore();
    const colors = silver ? ["#5b476d", "#907ba4", "#c5b1d3", "#f4e5fa"] :
        ["#681833", "#a52c50", "#da5978", "#ffb2ba"];
    for (let ring = 0; ring < 3; ring++) {
        const open = nyxEase((bloom - ring * 0.09) / (1 - ring * 0.09));
        const scale = (1 - ring * 0.28) * (0.32 + 0.68 * open);
        const count = 7 - ring;
        for (let i = 0; i < count; i++) {
            ctx.save();
            ctx.rotate(i * 2 * Math.PI / count + ring * 0.79 + 0.24 * open);
            ctx.scale(scale * (0.7 + 0.3 * open), scale);
            ctx.fillStyle = colors[ring];
            ctx.fill(nyxPetal);
            ctx.fillStyle = colors[ring + 1];
            ctx.fill(nyxFold);
            ctx.restore();
        }
    }
    ctx.scale(0.5 + 0.5 * bloom, 0.5 + 0.5 * bloom);
    ctx.lineWidth = 0.95;
    ctx.strokeStyle = colors[0];
    ctx.stroke(nyxSpiral);
    ctx.restore();
}

const nyxPhraseStarts = new WeakMap();
function nyxKaraoke(ctx, width, height, words, active, time, design) {
    if (active < 0 || time - words[active].start >= 4) return;
    let starts = nyxPhraseStarts.get(words);
    if (!starts) {
        starts = [];
        let first = 0;
        words.forEach((w,i) => {
            if (i-first >= 8 || (i && w.start-words[i-1].start >= 1.25)) first=i;
            starts.push(first);
        });
        nyxPhraseStarts.set(words,starts);
    }
    const first = starts[active], max = width*0.85;
    const size = Math.min(43,Math.max(18,width/25));
    ctx.save();
    ctx.font = (design.Italic ? "italic " : "") + design.FontWeight + " " + size + 'px "' + design.Font + '", sans-serif';
    ctx.textAlign = "left";
    ctx.textBaseline = "middle";
    const gap = ctx.measureText(" ").width;
    const rows = [];
    let row = {width:0,items:[]};
    for (let i=first;i<words.length && starts[i]===first;i++) {
        const w = Math.min(max,ctx.measureText(words[i].text).width);
        if (row.items.length && row.width+gap+w>max) {
            rows.push(row);
            row={width:0,items:[]};
        }
        if (row.items.length) row.width+=gap;
        row.items.push({i,x:row.width});
        row.width+=w;
    }
    rows.push(row);
    const step = Math.min(size*1.35,height/(rows.length+1));
    ctx.globalAlpha = 1-nyxEase((time-words[active].start-2.65)/1.35);
    ctx.fillStyle="rgba(16,13,24,0.86)";
    ctx.fillRect(width*.05,(height-step*rows.length)/2-step*.15,width*.9,step*(rows.length+.3));
    rows.forEach((line,r) => line.items.forEach(({i,x}) => {
        ctx.fillStyle=i===active ? "#ffdb96" : i<active ? "#f8edff" : "#bcb1c7";
        ctx.fillText(words[i].text,(width-line.width)/2+x,height/2+(r-(rows.length-1)/2)*step,max);
    }));
    ctx.restore();
}
function nyxPaint(ctx, width, height, words, points, time, motif, showArt = false, layout = "Constellation") {
    ctx.clearRect(0, 0, width, height);
    const design = nyxDesigns.get(motif);
    if (!showArt) {
        ctx.save();
        ctx.save();
        ctx.scale(width / 100, height / 60);
        ctx.globalAlpha = 0.17;
        ctx.lineWidth = 0.34;
        ctx.strokeStyle = design.Accent;
        ctx.stroke(design.scenery);
        ctx.restore();
        ctx.fillStyle = design.Accent;
        for (let i = 1; i <= 110; i++) {
            const x = Math.sin(i * 43) * 9371;
            const y = Math.sin(i * 59) * 7259;
            ctx.globalAlpha = 0.22 + (i % 5) * 0.05;
            ctx.fillRect(width * (x - Math.floor(x)), height * (y - Math.floor(y)), 1.4, 1.4);
        }
        ctx.restore();
    }
    const count = nyxAfter(words, time, "start");
    if (layout === "Karaoke") return nyxKaraoke(ctx,width,height,words,count-1,time,design);
    if (layout === "Echo" || layout === "Curtain") {
        if (!count) return;
        const word = words[count - 1];
        const age = time - word.start;
        if (age >= 4) return;
        const progress = nyxEase(age / 0.24);
        const opacity = 1 - nyxEase((age - 2.65) / 1.35);
        ctx.save();
        ctx.font = (design.Italic ? "italic " : "") + design.FontWeight + " " + Math.min(80,Math.max(26,width/13)) + 'px "' + design.Font + '", sans-serif';
        ctx.textAlign = "center";
        ctx.textBaseline = "middle";
        ctx.fillStyle = design.Light;
        if (layout === "Echo") {
            for (let copy = 3; copy >= 1; copy--) {
                const spacing = copy * (4 + 7 * progress);
                ctx.globalAlpha = opacity * 0.32 / copy;
                ctx.fillText(word.text,width/2-spacing,height/2+spacing,width*0.78);
            }
        } else {
            ctx.beginPath();
            ctx.rect(width*(1-progress)/2,0,width*progress,height);
            ctx.clip();
        }
        ctx.globalAlpha = opacity;
        ctx.fillText(word.text,width/2,height/2,width*0.78);
        ctx.restore();
        return;
    }
    const first = Math.max(count ? points[count-1][3] : 0, nyxAfter(words, time - 4, "start"));
    const roses = motif === "Gothic roses" || motif === "Moonlit roses";
    ctx.save();
    ctx.textAlign = "center";
    const size = Math.min(25, Math.max(15, width / 38));
    ctx.font = (design.Italic ? "italic " : "") + design.FontWeight + " " + size + 'px "' + design.Font + '", "Segoe UI", sans-serif';
    for (let i = first; i < count; i++) {
        const age = time - words[i].start;
        const lineGrowth = nyxEase(age / points[i][2]);
        const growth = 0.4 + 0.6 * nyxEase(age / Math.min(0.22, points[i][2]));
        const [x, y] = points[i];
        const fade = 1 - nyxEase((age - 2.65) / 1.35);
        if (i > first) {
            const [ax, ay] = points[i-1];
            ctx.globalAlpha = 0.8 * (1 - nyxEase((time - words[i-1].start - 2.65) / 1.35));
            if (motif !== "Gothic roses") nyxLink(ctx, ax, ay, x - ax, y - ay, lineGrowth, design);
            if (roses) nyxStem(ctx, ax, ay, x - ax, y - ay, lineGrowth);
        }
        ctx.globalAlpha = fade * growth;
        if (roses) nyxRose(ctx, x, y, nyxEase(age / points[i][2]), motif === "Moonlit roses");
        else {
            ctx.save();
            ctx.translate(x, y);
            ctx.scale(0.55 + growth * 0.45, 0.55 + growth * 0.45);
            ctx.fillStyle = design.Accent;
            ctx.fill(design.outline);
            ctx.strokeStyle = design.Edge;
            ctx.lineWidth = 1.2;
            ctx.stroke(design.outline);
            ctx.stroke(design.etching);
            ctx.fillStyle = design.Light;
            ctx.fill(design.inlay);
            ctx.restore();
        }
        ctx.fillStyle = "#fff0fa";
        ctx.fillText(words[i].text, x, Math.min(height - 3, y + (roses ? 39 : 31)), width * 0.20);
    }
    ctx.restore();
}

const nyxGenreCache = new Map();
const nyxKey = value => String(value || "").normalize("NFKC").toLowerCase().replace(/[^\p{L}\p{N}]+/gu," ").trim();
const nyxAliases = new Map(nyxCatalog.flatMap(theme => theme.Genres.split("|").map(tag => [nyxKey(tag),theme.Name])));
let nyxNextMb = 0;

const nyxGenreModifiers = new Set("modern traditional melodic atmospheric instrumental contemporary experimental progressive underground symphonic orchestral acoustic electric vocal fusion revival neo alternative classic chamber psychedelic minimal technical avant garde".split(" "));
function nyxInferGenre(name) {
    const words = name.split(" ");
    if (words.length < 2 || words.length > 5 || words.some(w => ["not","no","never","anti","non"].includes(w))) return null;
    const scores = new Map(), length = new Set(words).size;
    for (const [phrase,theme] of nyxAliases) {
        if (!(" "+name+" ").includes(" "+phrase+" ")) continue;
        if (!phrase.includes(" ") && words.some(w=>w!==phrase && !nyxGenreModifiers.has(w) && !nyxAliases.has(w))) continue;
        const score = Math.sqrt(new Set(phrase.split(" ")).size / length);
        scores.set(theme,Math.max(scores.get(theme) || 0,score));
    }
    const top = [...scores].sort((a,b)=>b[1]-a[1]);
    return top.length && top[0][1]>=0.70 && top[0][1]-(top[1]?.[1] || 0)>=0.12 ? top[0][0] : null;
}

function nyxVotes(tags) {
    const unique = new Map();
    for (const tag of tags || []) {
        const name = nyxKey(tag.name), weight = Number(tag.count ?? 1);
        if (weight > 0) unique.set(name, Math.max(weight, unique.get(name) || 0));
    }
    const votes = new Map();
    votes.inferred = ![...unique.keys()].some(name=>nyxAliases.has(name));
    let total = 0;
    for (const [name,weight] of unique) {
        const theme = nyxAliases.get(name) || (votes.inferred && nyxInferGenre(name));
        if (!theme) continue;
        votes.set(theme,(votes.get(theme) || 0) + weight);
        total += weight;
    }
    for (const [theme,weight] of votes) votes.set(theme,weight/total);
    return votes;
}

function nyxDecide(groups, source, artist = false) {
    const direct = groups.filter(group=>group.size && !group.inferred);
    if (direct.length) groups = direct;
    else source += " · inferred from genre wording";
    const totals = new Map();
    for (const group of groups) for (const [name,weight] of group)
        totals.set(name,(totals.get(name) || 0) + weight);
    const ranked = [...totals].sort((a,b)=>b[1]-a[1]);
    if (!ranked.length) return null;
    const total = ranked.reduce((sum,row)=>sum+row[1],0);
    const winner = ranked[0], share = winner[1]/total, margin = (winner[1]-(ranked[1]?.[1] || 0))/total;
    if (share >= 0.5 && margin >= 0.15)
        return {theme:winner[0],status:source+" · "+Math.round(100*share)+"% of mapped tag weight"};
    const broad = ranked.filter(([name])=>nyxDesigns.get(name).Broad);
    if (artist && broad.length === 1)
        return {theme:broad[0][0],status:source+" · mixed artist tags, broad match"};
    return null;
}

function nyxGenreSources(a,b) {
    return [a.size && (!a.inferred || b.inferred || !b.size) && "Last.fm",
        b.size && (!b.inferred || a.inferred || !a.size) && "MusicBrainz"].filter(Boolean).join(" + ");
}

async function nyxGenreRequest(url, options, signal, milliseconds) {
    const controller = new AbortController();
    const cancel = () => controller.abort();
    signal.addEventListener("abort",cancel,{once:true});
    const timer = setTimeout(cancel,milliseconds);
    try {
        if (signal.aborted) throw Error("Cancelled");
        const response = await fetch(url,{...options,signal:controller.signal});
        if (!response.ok) throw Error("HTTP "+response.status);
        return await response.json();
    } catch (error) {
        if (controller.signal.aborted && !signal.aborted) throw Error("Request timed out");
        throw error;
    } finally {
        clearTimeout(timer);
        signal.removeEventListener("abort",cancel);
    }
}

function nyxArchiveTheme(data) {
    const prediction = data?.highlevel?.genre_rosamerica;
    const styles = {cla:"classical",dan:"dance",hip:"hip hop",jaz:"jazz",pop:"pop",rhy:"r b",roc:"rock"};
    const style = styles[prediction?.value], score = prediction?.probability;
    if (!style || !Number.isFinite(score) || score < 0.65 || score > 1) return null;
    return {theme:nyxAliases.get(style),status:"Essentia archive · "+style+" · "+Math.round(score*100)+"% model score"};
}

function nyxOfflineArtist(artist) {
    const matches = nyxCatalog.filter(t=>t.Artists.split("|").some(a=>a && nyxKey(a)===nyxKey(artist)));
    return matches.length===1 ? {theme:matches[0].Name,status:"Offline artist match · "+artist} : null;
}

async function nyxLookupGenre(track, signal, apiKey) {
    if (/(?:[\[(]|\s[-–—]\s)\s*night[\s-]?core(?:\s+(?:mix|edit|remix|version|cover))?\s*(?:[\])]|$)|^\s*night[\s-]?core\s+[-–—]\s+\S/i.test(track.title))
        return {theme:nyxAliases.get("nightcore"),status:"Nightcore version label"};
    const key = JSON.stringify([track.uri,track.artist,track.title,track.album,track.duration,apiKey]);
    if (nyxGenreCache.has(key)) return nyxGenreCache.get(key);
    const wait = ms => new Promise(resolve=>setTimeout(resolve,ms));
    await wait(650);
    const failures = new Map();
    async function read(url, mb = false, service = mb ? "MusicBrainz" : "Last.fm") {
        if (signal.aborted) throw Error("Cancelled");
        if (failures.has(service)) return {};
        if (mb) {
            const start = Math.max(Date.now(),nyxNextMb);
            nyxNextMb = start+1100;
            await wait(Math.max(0,start-Date.now()));
        }
        if (signal.aborted) throw Error("Cancelled");
        try {
            const data = await nyxGenreRequest(url,{},signal,5000);
            if (data.error && Number(data.error)!==6) throw Error("API "+Number(data.error));
            return data;
        } catch (error) {
            if (signal.aborted) throw error;
            if (error.message !== "HTTP 404") failures.set(service, /^(HTTP|API) \d+$/.test(error.message)?error.message:"unreachable");
            return {};
        }
    }
    async function last(artist) {
        if (!apiKey) return new Map();
        const params = new URLSearchParams({method:artist?"artist.getTopTags":"track.getTopTags",artist:track.artist,
            api_key:apiKey,format:"json",autocorrect:"0"});
        if (!artist) params.set("track",track.title);
        const data = await read("https://ws.audioscrobbler.com/2.0/?"+params);
        return nyxVotes(data.toptags?.tag);
    }
    const quote = s => '"' + s.replace(/["\\]/g,"\\$&") + '"';
    const mbUrl = "https://musicbrainz.org/ws/2/";
    const song = await last(false);
    const source = "Last.fm song tags";
    let result = nyxDecide([song],source);
    // A single mapped theme may represent only one tag. Check the recording before committing.
    if (!result || song.size <= 1 || song.inferred) {
        const query = "recording:"+quote(track.title)+" AND artist:"+quote(track.artist);
        const search = await read(mbUrl+"recording/?"+new URLSearchParams({query,fmt:"json",limit:"25"}),true);
        const matches = (search.recordings || []).filter(row=>nyxKey(row.title)===nyxKey(track.title)
            && row["artist-credit"]?.some(c=>nyxKey(c.name || c.artist?.name)===nyxKey(track.artist))
            && !(track.duration && row.length && Math.abs(row.length/1000-track.duration)>8));
        const albums = matches.filter(row=>track.album && row.releases?.some(r=>nyxKey(r.title)===nyxKey(track.album)));
        const pool = albums.length ? albums : matches;
        let recording = new Map();
        if (pool.length === 1) {
            const data = await read(mbUrl+"recording/"+encodeURIComponent(pool[0].id)+"?inc=genres&fmt=json",true);
            recording = nyxVotes(data.genres);
        }
        result = nyxDecide([song,recording], nyxGenreSources(song,recording)+" song tags");
        if (!result && pool.length === 1 && /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(pool[0].id)) {
            const archived = await read("https://acousticbrainz.org/api/v1/"+pool[0].id+"/high-level",false,"AcousticBrainz");
            result = nyxArchiveTheme(archived);
        }
        if (!result) {
            const artist = await last(true);
            const ids = new Set(matches.flatMap(row=>row["artist-credit"].filter(c=>nyxKey(c.name || c.artist?.name)===nyxKey(track.artist)).map(c=>c.artist.id)));
            if (!ids.size) {
                const data = await read(mbUrl+"artist/?"+new URLSearchParams({query:"artist:"+quote(track.artist),fmt:"json",limit:"25"}),true);
                for (const a of data.artists || []) if (nyxKey(a.name)===nyxKey(track.artist)) ids.add(a.id);
            }
            let mbArtist = new Map();
            if (ids.size === 1) {
                const data = await read(mbUrl+"artist/"+encodeURIComponent([...ids][0])+"?inc=genres&fmt=json",true);
                mbArtist = nyxVotes(data.genres);
            }
            const label = nyxGenreSources(artist,mbArtist)+" artist fallback";
            result = nyxDecide([artist,mbArtist],label,true);
        }
    }
    if (!result) {
        const offline = nyxOfflineArtist(track.artist);
        if (offline) return offline;
        if (failures.get("MusicBrainz")==="HTTP 503")
            return {status:"MusicBrainz temporarily unavailable · showing Starlight",retryable:true};
        return {status:[...Array.from(failures,([name,why])=>name+" "+why),"No clear genre match"].join(" · ")};
    }
    if (!failures.size) {
        if (nyxGenreCache.size >= 512) nyxGenreCache.clear();
        nyxGenreCache.set(key,result);
    }
    return result;
}

function NyxPage() {
    const R = Spicetify.React, h = R.createElement;
    const player = Spicetify.Player;
    const canvas = R.useRef(null);
    const [track, setTrack] = R.useState(null);
    const [auto, setAuto] = R.useState(null);
    const [revision, refresh] = R.useReducer(n => n+1, 0);
    const [notice, setNotice] = R.useState("");
    const [settings, showSettings] = R.useState(false);
    const [theme, setTheme] = R.useState(() => localStorage.getItem("nyx.theme") || "Match lyric theme");
    const [rate, setRate] = R.useState(() => Number(localStorage.getItem("nyx.rate")) || 0);
    const [image, setImage] = R.useState(() => localStorage.getItem("nyx.image") || "");
    const [selection, setMotif] = R.useState(() => {
        const saved = localStorage.getItem("nyx.motif");
        if (saved === "Shoegaze / moths") return "Shoegaze / pedalboard";
        if (saved === "Alt R&B / midnight glass") return "Alt R&B / vocal booth";
        return nyxDesigns.has(saved) ? saved : "Auto";
    });
    const [catalog, setCatalog] = R.useState(null);
    const [retry, retryGenre] = R.useReducer(n=>n+1,0);
    const [apiKey,setApiKey] = R.useState(() => localStorage.getItem("nyx.lastfm") || "");
    const lookupKey = track ? JSON.stringify([track.uri, track.artist, track.title, track.album, track.duration]) : "";
    const pinKey = "nyx.pick." + (track?.uri || lookupKey);
    const savedPick = track && localStorage.getItem(pinKey);
    const pinned = nyxDesigns.has(savedPick) ? savedPick : null;
    const currentLookup = catalog?.key === lookupKey ? catalog : null;
    const motif = selection === "Auto" ? (pinned || currentLookup?.theme || "Starlight") : selection;
    R.useEffect(() => {
        if (pinned || selection !== "Auto" || !track?.artist || !track.title) return;
        const control = new AbortController();
        const provisional = nyxOfflineArtist(track.artist);
        setCatalog({key:lookupKey,theme:provisional?.theme,status:"Checking recording…"});
        let timer;
        async function lookup(canRetry) {
            try {
                const result = await nyxLookupGenre(track,control.signal,apiKey);
                if (control.signal.aborted) return;
                const retrying = canRetry && result.retryable;
                setCatalog({key:lookupKey,...result,status:result.status+(retrying ? " · retrying in 15 s" : "")});
                if (retrying) timer = setTimeout(()=>lookup(false),15000);
            } catch {
                if (!control.signal.aborted) setCatalog({key:lookupKey,status:"Catalog unavailable"});
            }
        }
        lookup(true);
        return () => { clearTimeout(timer); control.abort(); };
    }, [selection,lookupKey,pinned,apiKey,retry]);
    const [layout,setLayout] = R.useState(() => localStorage.getItem("nyx.layout") || "Constellation");
    const art = theme === "Match lyric theme" && nyxDesigns.get(motif).artwork;
    const uri = track?.uri || "";
    R.useEffect(() => {
        function read() {
            const item = player.data?.item;
            const meta = item?.metadata || {};
            const next = /^spotify:(track|local):/.test(item?.uri || "") ? {
                uri: item.uri, title: item.name || meta.title || "",
                artist: item.artists?.[0]?.name || meta.artist_name || item.artist?.name || "",
                album: item.album?.name || meta.album_title || "",
                duration: Math.round(player.getDuration()/1000) || 0
            } : null;
            setTrack(old => old?.uri === next?.uri && old?.title === next?.title &&
                old?.artist === next?.artist && old?.duration === next?.duration && old?.album === next?.album ? old : next);
        }
        read();
        player.addEventListener("songchange",read);
        const timer = setInterval(read,1000);
        return () => { clearInterval(timer); player.removeEventListener("songchange",read); };
    }, []);
    R.useEffect(() => {
        setNotice("");
        if (!track?.title || !track.artist || nyxExact.has(uri)) return;
        const control = new AbortController();
        const query = new URLSearchParams({track_name:track.title, artist_name:track.artist});
        if (track.album) query.set("album_name",track.album);
        if (track.duration > 0 && track.duration <= 3600) query.set("duration",String(track.duration));
        setAuto({uri,words:[],status:"Looking up lyrics…"});
        async function lookup() {
            try {
                const res = await fetch("https://lrclib.net/api/get?" + query, {
                    signal:control.signal, headers:{"X-User-Agent":"Nyx/1.0"}
                });
                if (res.status !== 404 && !res.ok) throw Error("Lyrics lookup unavailable");
                const data = res.ok ? await res.json() : {};
                const words = nyxEstimate(data.syncedLyrics || "",track.duration);
                if (!control.signal.aborted) setAuto({uri,words,status:words.length ?
                    "LRCLIB · estimated word timings" : "No synced lyrics found. Load word timings to follow this song."});
            } catch (err) {
                if (!control.signal.aborted) setAuto({uri,words:[],status:"Could not reach LRCLIB. You can still load word timings."});
            }
        }
        lookup();
        return () => control.abort();
    }, [track]);
    const exact = nyxExact.get(uri);
    const words = R.useMemo(() => exact || (auto?.uri === uri && auto.words) || [], [uri,auto,revision]);
    const [sessionSeed] = R.useState(() => Math.floor(Math.random() * 4294967296));
    R.useEffect(() => {
        const node = canvas.current, ctx = node.getContext("2d");
        let id, points, lastFrame = -Infinity, lastTime, oldWidth, oldHeight, oldDpi;
        function frame(now) {
            id = requestAnimationFrame(frame);
            if (rate && now-lastFrame+0.5 < 1000/rate) return;
            const {width,height} = node.getBoundingClientRect();
            const dpi = window.devicePixelRatio || 1;
            const time = player.getProgress()/1000 || 0;
            if (!width || !height) return;
            if (width === oldWidth && height === oldHeight && dpi === oldDpi && time === lastTime) return;
            if (width !== oldWidth || height !== oldHeight || dpi !== oldDpi) {
                points = nyxLayout(words, uri, width, height, sessionSeed);
                node.width = Math.round(width*dpi); node.height = Math.round(height*dpi);
                ctx.setTransform(dpi,0,0,dpi,0,0);
            }
            oldWidth=width; oldHeight=height; oldDpi=dpi; lastTime=time; lastFrame=now;
            nyxPaint(ctx,width,height,words,points,time,motif,!!art,layout);
        }
        id=requestAnimationFrame(frame);
        return () => cancelAnimationFrame(id);
    }, [words,uri,sessionSeed,rate,motif,art,layout]);
    async function loadFile(event) {
        const file = event.target.files?.[0];
        event.target.value = "";
        if (!file || !uri) return;
        try {
            nyxExact.set(uri,nyxParseExact(await file.text()));
            refresh(); setNotice("");
        } catch (err) { setNotice(err.message); }
    }
    async function loadImage(event) {
        const file = event.target.files?.[0];
        event.target.value = "";
        if (!file) return;
        try {
            const bmp = await createImageBitmap(file);
            const buffer = document.createElement("canvas");
            const ratio = Math.min(1,1600/Math.max(bmp.width,bmp.height));
            buffer.width=Math.max(1,Math.round(bmp.width*ratio)); buffer.height=Math.max(1,Math.round(bmp.height*ratio));
            buffer.getContext("2d").drawImage(bmp,0,0,buffer.width,buffer.height);
            bmp.close();
            const url=buffer.toDataURL("image/jpeg",0.8);
            localStorage.setItem("nyx.image",url); localStorage.setItem("nyx.theme","Image");
            setImage(url); setTheme("Image"); setNotice("");
        } catch { setNotice("Could not save this background image."); }
    }
    const design = nyxDesigns.get(motif);
    const palette = nyxPalette[theme] || [design.Sky, design.Edge];
    const background = art ? 'linear-gradient(#09081345,#09081365),url("' + art + '") center / cover' : theme === "Image" && image ? 'linear-gradient(#0e0918a6,#0e0918a6),url("' + image + '") center / cover' :
        "radial-gradient(ellipse at 52% 46%," + palette.join(",") + ")";
    return h("section",{className:"nyx-page"},
        h("header",null,h("h1",null,"Nyx"),h("button",{onClick:()=>showSettings(!settings),"aria-expanded":settings},"Settings")),
        settings && h("div",{className:"nyx-controls"},
            selection === "Auto" && track && h("p",null,"Auto · " + (pinned ? "Saved for this song" : currentLookup?.status || (track.artist && track.title ? "Looking up…" : "Missing track details"))),
            h("label",null,"Lyric layout ",h("select",{value:layout,onChange:e=>{
                setLayout(e.target.value); localStorage.setItem("nyx.layout",e.target.value);
            }},["Constellation","Echo","Curtain","Karaoke"].map(v=>h("option",{key:v,value:v},v)))),
            h("label",null,"Lyric theme ",h("select",{value:selection,onChange:e=>{
                setMotif(e.target.value); localStorage.setItem("nyx.motif",e.target.value);
            }},["Auto",...nyxDesigns.keys()].map(v=>h("option",{key:v,value:v},v === "Auto" ? "Auto · " + motif : v)))),
            selection==="Auto" && track && !pinned && h("button",{onClick:()=>{nyxGenreCache.delete(JSON.stringify([track.uri,track.artist,track.title,track.album,track.duration,apiKey])); retryGenre();}},"Recheck genre"),
            h("label",null,"Last.fm API key (optional) ",h("input",{type:"password",defaultValue:apiKey,onBlur:e=>{
                const value=e.target.value.trim(); localStorage.setItem("nyx.lastfm",value); setApiKey(value);
            }})),
            track && h("label",null,"Auto pick for this song ",h("select",{value:pinned || "",onChange:e=>{
                if (e.target.value) localStorage.setItem(pinKey,e.target.value); else localStorage.removeItem(pinKey);
                setMotif("Auto"); localStorage.setItem("nyx.motif","Auto"); refresh();
            }},["",...nyxDesigns.keys()].map(v=>h("option",{key:v,value:v},v || "Look up genre")))),
            h("label",null,"Sky ",h("select",{value:theme,onChange:e=>{
                setTheme(e.target.value); localStorage.setItem("nyx.theme",e.target.value);
            }},["Match lyric theme",...Object.keys(nyxPalette),...(image?["Image"]:[])].map(v=>h("option",{key:v},v)))),
            h("label",null,"Background image ",h("input",{type:"file",accept:"image/*",onChange:loadImage})),
            h("label",null,"Animation rate ",h("select",{value:rate,onChange:e=>{
                setRate(Number(e.target.value)); localStorage.setItem("nyx.rate",e.target.value);
            }},[0,24,30,60,90,120,144,165,240,360,500].map(v=>h("option",{key:v,value:v},v ? v+" Hz" : "Follow display"))))),
        h("canvas",{ref:canvas,style:{background},"aria-label":"Nyx lyric constellations"}),
        h("footer",null,h("div",null,h("strong",null,track ? track.title+" · "+track.artist : "Play a song in Spotify"),
            h("p",{"aria-live":"polite"},notice || (exact ? "Custom word timings" : auto?.uri===uri ? auto.status : ""))),
            track && h("label",null,"Load word timings ",h("input",{type:"file",accept:".txt,text/plain",onChange:loadFile}))));
}

function render() {
    return Spicetify.React.createElement(NyxPage);
}
