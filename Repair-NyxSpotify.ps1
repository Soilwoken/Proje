param([string]$AppDirectory = (Join-Path $env:APPDATA 'spicetify\CustomApps\nyx'), [switch]$PackageOnly)
$ErrorActionPreference='Stop'
$file=Join-Path $AppDirectory 'index.js'
$js=[IO.File]::ReadAllText($file)
$match=[regex]::Match($js,'(?s)const nyxCatalog\s*=\s*(\[.*?\])(?=\s*;\s*const nyxDesigns)')
if (!$match.Success) { throw 'Could not find the Nyx theme catalog.' }
$group=$match.Groups[1]
$items=New-Object System.Collections.ArrayList
foreach ($entry in (ConvertFrom-Json -InputObject $group.Value)) {
    foreach ($theme in @($entry)) {
        if (!$theme.Name -or ($theme.Genres -isnot [string]) -or ($theme.Shape -isnot [string])) { throw 'Unrecognized theme data. The repair stopped before writing.' }
        if ($theme.Name -notin $items.Name) { [void]$items.Add($theme) }
    }
}
$catalog=ConvertTo-Json -InputObject ($items.ToArray()) -Depth 8
$fixed=$js.Remove($group.Index,$group.Length).Insert($group.Index,$catalog)
if ($fixed -ne $js) {
    $temp=$file+'.repair-new'
    [IO.File]::WriteAllText($temp,$fixed)
    [IO.File]::Replace($temp,$file,$file+'.repair-backup')
}
Write-Output "Verified $($items.Count) Nyx theme records."
if (!$PackageOnly) {
    & spicetify apply
    if ($LASTEXITCODE) { throw 'Spicetify could not apply the repaired app.' }
}
