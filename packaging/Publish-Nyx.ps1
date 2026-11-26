$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$bin = Join-Path $project 'bin'
$feed = Join-Path $bin 'updates'
$release = [DateTime]::UtcNow.Ticks
$stage = Join-Path $project "obj\package-$release"
$payload = Join-Path $stage 'app'
New-Item -Type Directory -Force $feed,$payload | Out-Null
& dotnet publish (Join-Path $project Nyx.csproj) -c Release -o $payload -p:DebugType=None -p:DebugSymbols=false --ignore-failed-sources
if ($LASTEXITCODE) { throw 'Nyx publish failed.' }
Copy-Item (Join-Path $project 'Essentia\setup.sh') (Join-Path $payload 'Essentia\setup.sh') -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = Join-Path $stage "$release.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $archive)
$hash = (Get-FileHash $archive -Algorithm SHA256).Hash
$metadata = Join-Path $stage 'build.txt'
@($release,$env:COMPUTERNAME,[Security.Principal.WindowsIdentity]::GetCurrent().User.Value,$feed) | Set-Content -Encoding UTF8 $metadata
$setup = Join-Path $stage 'Nyx-Setup.exe'
$source = Join-Path $stage 'Setup.cs'
Copy-Item (Join-Path $PSScriptRoot 'Setup.cs.txt') $source
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$setup" "/resource:$archive,payload" "/resource:$metadata,build" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll $source
if ($LASTEXITCODE) { throw 'Nyx Setup build failed.' }
Copy-Item $archive $feed
Copy-Item $setup (Join-Path $bin 'Nyx-Setup.exe') -Force
$next = Join-Path $feed "$release.tmp"
@($release,$hash) | Set-Content -Encoding ASCII $next
$latest = Join-Path $feed 'latest.txt'
if (Test-Path $latest) { [IO.File]::Replace($next,$latest,(Join-Path $stage 'previous.txt')) }
else { [IO.File]::Move($next,$latest) }
Write-Output (Join-Path $bin 'Nyx-Setup.exe')
