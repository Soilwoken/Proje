# Nyx

**Nyx is in beta and can make mistakes.** It may pick the wrong genre or theme, match a different recording, or show words out of sync. If something looks off, [open an issue](https://github.com/Soilwoken/Nyx/issues) with the song title, artist, and what you saw.

Nyx is a Windows lyric visualizer. Words appear in time with the music and form an animated trail across the screen. The selected theme shapes the background, lettering, markers, and connections. Gothic roses grow along thorned stems. Jazz uses brass bells, and synthwave uses a neon sun.

## Run on Windows

Install the .NET 10 SDK, download and extract the project, and open PowerShell in the folder containing Nyx.csproj. Run the following command.

```powershell
dotnet run --project Nyx.csproj
```

Start a song in Spotify and open Nyx. Synced lyric availability and genre matches vary by recording.

## Build the installer

From the project folder, run the packaging script.

```powershell
.\packaging\Publish-Nyx.ps1
```

The script creates `bin\Nyx-Setup.exe` and publishes a release to `bin\updates`. Install it once and open Nyx from Start. On the build PC, under the account that published the release, the launcher checks that local folder for updates.

## Project page

The static site is in `docs/index.html` and can also be opened directly. To publish it with GitHub Pages, select **Settings → Pages → Deploy from a branch**, then choose the branch containing the project and the **/docs** folder.
