# Nyx

**Nyx is in beta and can make mistakes.** It may pick the wrong genre or theme, match a different recording, or show words out of sync. If something looks off, [open an issue](https://github.com/Soilwoken/Nyx/issues) with the song title, artist, and what you saw.

Nyx is a Windows lyric visualizer. Words appear in time with the music and form an animated trail across the screen. The selected theme shapes the background, lettering, markers, and connections. Gothic roses grow along thorned stems. Jazz uses brass bells, and synthwave uses a neon sun.

## Examples

### Watch a lyric trail grow

Choose **Settings → Lyric theme → Gothic roses**, set **Sky background** to **Match lyric theme**, and click **Apply**. Then click **Demo**. The demo runs silently, so you can try it before connecting Spotify.

Watch the first three words: **“Even”** appears at **0.4 seconds**, **“the”** at **0.8**, and **“silence”** at **1.2**. Each word gets a rose, and a thorned stem connects it to the previous bloom. Switch to another theme and replay the demo to see how the same words look.

| Gothic roses | Jazz / brass bells | Synthwave / neon sun |
| --- | --- | --- |
| ![Gothic roses background artwork](Artwork/theme-01.jpg) | ![Jazz background artwork](Artwork/theme-13.jpg) | ![Synthwave background artwork](Artwork/theme-09.jpg) |
| Blooming roses mark each word. | Brass bells mark the lyric trail. | Each word lands on a neon sun. |

### Correct a theme for one song

Suppose a jazz recording gets a metal theme. While Nyx is following that song in Spotify, open **Settings**, set **Lyric theme** to **Auto (follow song)**, and choose **Jazz / brass bells** under **Auto pick for this song**. Click **Apply**. Nyx remembers that choice for the recording and keeps choosing themes automatically for other tracks.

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

## Restore after reinstalling Windows

Install the .NET 10 SDK and the Spotify desktop client. Download and extract this repository, open PowerShell in the folder containing Nyx.csproj, and run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\packaging\Update-Both.ps1
```

This builds the Windows installer and installs the Nyx Spotify custom app through Spicetify. Open Spotify and sign in before applying the custom app. For optional local audio genre inference, restore your WSL distribution or run `Essentia/setup.sh` inside WSL. Personal settings, API keys and Spotify sign-in data are separate from this source backup.