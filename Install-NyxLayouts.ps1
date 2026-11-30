$ErrorActionPreference='Stop'
$zip=Join-Path $PSScriptRoot 'bin\Nyx-Spotify.zip'
if (!(Test-Path -LiteralPath $zip)) { & (Join-Path $PSScriptRoot 'spicetify\Install-Nyx.ps1'); return }
$target=Join-Path $env:APPDATA 'spicetify\CustomApps\nyx'
Expand-Archive -LiteralPath $zip -DestinationPath $target -Force
& spicetify apply
if ($LASTEXITCODE) { throw 'Spotify could not apply the updated Nyx app.' }
