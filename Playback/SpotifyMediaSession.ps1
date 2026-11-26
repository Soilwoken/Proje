$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

try {
    Add-Type -AssemblyName System.Runtime.WindowsRuntime
    $managerType = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime]
    $mediaType = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType=WindowsRuntime]
    $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and
        $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
    } | Select-Object -First 1
    $managerTask = $asTask.MakeGenericMethod($managerType).Invoke($null, @($managerType::RequestAsync()))
    $manager = $managerTask.GetAwaiter().GetResult()
    $mediaAsTask = $asTask.MakeGenericMethod($mediaType)
} catch {
    [Console]::WriteLine('{"Error":"Windows media controls are unavailable."}')
    exit 1
}

while ($true) {
    try {
        $session = $manager.GetCurrentSession()
        if ($null -eq $session -or $session.SourceAppUserModelId -notlike '*Spotify*') {
            $session = $manager.GetSessions() | Where-Object { $_.SourceAppUserModelId -like '*Spotify*' } | Select-Object -First 1
        }
        if ($null -eq $session) {
            [Console]::WriteLine('{}')
        } else {
            $task = $mediaAsTask.Invoke($null, @($session.TryGetMediaPropertiesAsync()))
            $media = $task.GetAwaiter().GetResult()
            $info = $session.GetPlaybackInfo()
            $timeline = $session.GetTimelineProperties()
            $rate = 1.0
            if ($null -ne $info.PlaybackRate -and $info.PlaybackRate -gt 0) {
                $rate = [double]$info.PlaybackRate
            }
            $result = @{
                Title = $media.Title
                Artist = $media.Artist
                Album = $media.AlbumTitle
                Genre = ($media.Genres -join ", ")
                Playing = ($info.PlaybackStatus.ToString() -eq 'Playing')
                Rate = $rate
                PositionSeconds = $timeline.Position.TotalSeconds
                DurationSeconds = $timeline.EndTime.TotalSeconds
                Updated = $timeline.LastUpdatedTime.ToString('o')
            }
            [Console]::WriteLine(($result | ConvertTo-Json -Compress))
        }
    } catch {
        # A session can close while a snapshot is being read. Check again on the next poll.
        [Console]::WriteLine('{}')
    }
    Start-Sleep -Milliseconds 450
}
