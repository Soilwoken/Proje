param([switch]$WindowsOnly)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$themes = @"
[
  {
    "Name": "Post-rock / bowed strings", "Genres": "post rock|instrumental post rock|cinematic post rock", "Artists": "explosions in the sky|godspeed you black emperor",
    "Sky": "#243747", "Edge": "#101924", "Accent": "#a4bdcc", "Light": "#ffe3ac",
    "Shape": "M-10 4 Q-11 -2 -6 -4 L4 -6 L9 -11 L12 -9 L8 -3 L-2 4 Q-4 10 -9 9Z",
    "Detail": "M-7 3 L7 -6 M-6 5 L8 -5 M-3 -1 L0 3", "Inlay": "M-9 4 Q-8 1 -6 1 L-7 5Z",
    "Link": "M0 1 Q8 -3 16 0 T32 1 M0 3 Q8 -1 16 2 T32 3", "LinkDetail": "M6 0 L12 -5 M7 1 L13 -4",
    "Scene": "M0 48 L16 34 27 38 45 18 64 38 78 29 100 42 M0 52 L22 44 35 47 55 32 74 45 100 39 M9 57 Q32 48 51 54 T98 55",
    "Font": "Palatino Linotype", "FontWeight": 400, "Italic": true
  },
  {
    "Name": "Math rock / tapped frets", "Genres": "math rock|midwest math rock|instrumental math rock", "Artists": "toe|don caballero",
    "Sky": "#193d38", "Edge": "#102622", "Accent": "#9ee2c2", "Light": "#ffd072",
    "Shape": "M-11 -6 L8 -10 L12 6 L-7 10Z", "Detail": "M-7 -6 L-4 8 M-1 -8 L2 7 M5 -9 L8 6 M-10 -1 L10 -5 M-9 4 L11 0",
    "Inlay": "M1 -2 L3 -4 L5 -2 L3 0Z",
    "Link": "M0 0 H5 V-3 H11 V2 H18 V-1 H24 V3 H29 V0 H32", "LinkDetail": "M2 3 H5 M12 -1 H15 M20 -4 H23 M29 3 H32",
    "Scene": "M2 52 H20 V38 H34 V26 H49 V42 H62 V16 H77 V32 H96 M2 55 H23 V42 H37 V30 H46 M66 52 V21 H73 V36 H96",
    "Font": "Consolas", "FontWeight": 600, "Italic": false
  }
]
"@
function Merge-Catalog($json) {
    $entries = New-Object System.Collections.ArrayList
    foreach ($item in (ConvertFrom-Json -InputObject $json)) {
        foreach ($theme in @($item)) {
            if (!$theme.Name -or ($theme.Genres -isnot [string])) { throw 'Invalid lyric theme record.' }
            if ($theme.Name -notin $entries.Name) { [void]$entries.Add($theme) }
        }
    }
    foreach ($theme in (ConvertFrom-Json -InputObject $themes)) {
        if ($theme.Name -notin $entries.Name) { [void]$entries.Add($theme) }
    }
    return ConvertTo-Json -InputObject ($entries.ToArray()) -Depth 8
}
$catalog = Join-Path $project 'Themes\SongThemes.json'
[IO.File]::WriteAllText($catalog,(Merge-Catalog ([IO.File]::ReadAllText($catalog))))
$settings = Join-Path $project 'Settings\NyxSettings.cs'
$code = [IO.File]::ReadAllText($settings)
if (!$code.Contains('PostRock, MathRock')) {
    if (!$code.Contains('Hyperpop, LofiHipHop')) { throw 'Unrecognized desktop catalog version.' }
    [IO.File]::WriteAllText($settings,$code.Replace('Hyperpop, LofiHipHop','Hyperpop, LofiHipHop, PostRock, MathRock'))
}
& (Join-Path $project 'packaging\Publish-Nyx.ps1')
if (!$WindowsOnly) {
    $file = Join-Path $env:APPDATA 'spicetify\CustomApps\nyx\index.js'
    $js = [IO.File]::ReadAllText($file)
    $pattern = [regex]'(?s)(const nyxCatalog\s*=\s*)(\[.*?\])(?=\s*;\s*const nyxDesigns)'
    $match = $pattern.Match($js)
    if (!$match.Success) { throw 'Could not locate the installed Spotify theme catalog.' }
    $catalogGroup = $match.Groups[2]
    $updated = $js.Remove($catalogGroup.Index,$catalogGroup.Length).Insert($catalogGroup.Index,(Merge-Catalog $catalogGroup.Value))
    if ($updated -ne $js) {
        $temp = $file + '.nyx-new'
        [IO.File]::WriteAllText($temp,$updated)
        [IO.File]::Replace($temp,$file,$file+'.nyx-backup')
    }
    & spicetify apply
    if ($LASTEXITCODE) { throw 'Spicetify could not apply the updated catalog.' }
}
