# Legacy switch accepted for existing shortcuts. Streaming uses the Essentia archive.
param([switch]$WithGenreAI)
$ErrorActionPreference = 'Stop'

function Find-Spicetify {
    $command = Get-Command spicetify.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($path in @("$env:LOCALAPPDATA\Microsoft\WinGet\Links\spicetify.exe",
                        "$env:LOCALAPPDATA\spicetify\spicetify.exe")) {
        if (Test-Path -LiteralPath $path -PathType Leaf) { return $path }
    }
}

$cli = Find-Spicetify
if (!$cli) {
    & winget install --exact --id Spicetify.Spicetify --source winget
    if ($LASTEXITCODE -ne 0) { throw 'WinGet could not install Spicetify.' }
    $cli = Find-Spicetify
    if (!$cli) { throw 'Open a new PowerShell window and run this installer again so it can find Spicetify.' }
}

$config = (& $cli -c | Select-Object -Last 1)
if ($LASTEXITCODE -ne 0 -or !$config) { throw 'Could not locate the Spicetify configuration.' }
$config = $config.Trim()
if (![IO.Path]::IsPathRooted($config) -or [IO.Path]::GetFileName($config) -ne 'config-xpui.ini') {
    throw "Unexpected Spicetify config path: $config"
}
$destination = Join-Path (Split-Path -Parent $config) 'CustomApps\nyx'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$catalog = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Themes\SongThemes.json'))
$art = @{}
foreach ($design in (ConvertFrom-Json -InputObject $catalog)) {
    if ($design.Artwork) {
        $path = Join-Path "$PSScriptRoot\..\Artwork" $design.Artwork
        $art[$design.Artwork] = 'data:image/jpeg;base64,' + [Convert]::ToBase64String([IO.File]::ReadAllBytes($path))
    }
}
$artJson = ConvertTo-Json -InputObject $art -Compress
$renderer = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'nyx\index.js'))
[IO.File]::WriteAllText((Join-Path $destination 'index.js'), "const nyxArtwork = $artJson; const nyxCatalog = $catalog;`n$renderer")
foreach ($file in @('manifest.json','style.css')) {
    Copy-Item -LiteralPath (Join-Path "$PSScriptRoot\nyx" $file) -Destination $destination -Force
}
& $cli config custom_apps nyx
if ($LASTEXITCODE -ne 0) { throw 'Spicetify could not register the Nyx sidebar page.' }
& $cli backup apply
if ($LASTEXITCODE -ne 0) { throw 'Spicetify could not apply the app. Check its message above, then rerun this installer.' }
Write-Host 'Nyx is installed. Open Spotify and select Nyx from the sidebar.'
