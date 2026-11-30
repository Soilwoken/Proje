param(
    [string]$SpicetifyInstaller = (Join-Path $PSScriptRoot '..\spicetify\Install-Nyx.ps1')
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $SpicetifyInstaller -PathType Leaf)) {
    throw 'Missing Nyx Spicetify package. Supply -SpicetifyInstaller with the path to its Install-Nyx.ps1.'
}
$installer = Get-Item -LiteralPath $SpicetifyInstaller
foreach ($file in 'index.js','manifest.json','style.css') {
    if (!(Test-Path -LiteralPath (Join-Path $installer.DirectoryName "nyx\$file") -PathType Leaf)) {
        throw "Missing nyx\$file beside the Spicetify installer."
    }
}
$project = Split-Path $PSScriptRoot
& (Join-Path $PSScriptRoot 'Publish-Nyx.ps1')
$setup = Start-Process (Join-Path $project 'bin\Nyx-Setup.exe') -PassThru -Wait
$release = Get-Content (Join-Path $project 'bin\updates\latest.txt') -TotalCount 1
$installed = Join-Path $env:LOCALAPPDATA 'Programs\Nyx\release.id'
if ($setup.ExitCode -ne 0 -or !(Test-Path $installed) -or (Get-Content $installed -TotalCount 1) -ne $release) {
    throw 'Desktop update did not finish.'
}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installer.FullName
if ($LASTEXITCODE -ne 0) { throw 'Spicetify update failed.' }
