# MusicQuest

MusicQuest is a retro-styled Blazor music player for browsing, queuing, and playing MP3 files from a bundled server library or a browser-selected local folder. It includes a modern terminal skin, a classic Winamp-inspired skin, playlist state, equalizer controls, and canvas-based visualizers including Milkdrop-style presets.

## Features

- Blazor interactive server UI targeting .NET 10.
- Server-side MP3 library scanning from `wwwroot/music`.
- ID3 metadata and embedded cover extraction with TagLibSharp.
- Browser local-folder playback through JavaScript interop.
- Playlist, shuffle, repeat, volume, skin, visualizer, equalizer, and window layout persistence in browser storage.
- Modern and classic player interfaces.
- Static audio serving from `wwwroot`.

## Requirements

- .NET 10 SDK.
- A modern browser with Web Audio support.
- Optional: a local MP3 folder if you do not want to use bundled tracks.

## Quick Start

```powershell
dotnet restore
dotnet run --project MusicQuest.csproj
```

Open the URL printed by `dotnet run`, usually `https://localhost:<port>` or `http://localhost:<port>`.

## Project Layout

```text
Components/          Blazor layouts, routes, and pages
Components/Pages/    Main MusicQuest player UI and page logic
Models/              Player, track, playlist, visualizer, and storage models
Services/            Server-side music scanning and metadata extraction
wwwroot/             Static CSS, JavaScript, images, covers, and music files
Program.cs           ASP.NET Core host, services, and middleware
```

## Adding Music

Server-library tracks live under `wwwroot/music`.

```text
wwwroot/music/
  Rock/
    Example Track.mp3
  Lofi/
    Another Track.mp3
```

On startup, `MusicService` scans that folder recursively, reads MP3 metadata with TagLibSharp, and builds browser-safe URLs for each track. Embedded album art is extracted into `wwwroot/covers` when available.

For personal playback without adding files to the repository, use the in-app `Choose Folder` action. The browser grants access to that folder and MusicQuest stores enough state to restore the library where supported.

## Static Assets And Rights

The source code can be open sourced independently from the bundled audio and cover assets. Before publishing this repository publicly, confirm that every file under `wwwroot/music` and `wwwroot/covers` is either yours to publish or covered by a license that allows redistribution.

If you want the GitHub repository to be source-only, remove the bundled media from `wwwroot/music` and `wwwroot/covers` before the initial commit and keep a small placeholder file or setup note instead.

## Development

Build the project:

```powershell
dotnet build MusicQuest.sln
```

Run with hot reload:

```powershell
dotnet watch --project MusicQuest.csproj
```

Publish locally:

```powershell
dotnet publish MusicQuest.csproj -c Release
```

## Configuration

The app currently uses standard ASP.NET Core configuration files:

- `appsettings.json`
- `appsettings.Development.json`

Do not commit machine-specific secrets or publish-profile user files.

## License

The code is released under the MIT License. See [LICENSE](LICENSE).

Bundled music and cover assets may require their own rights or licensing decision; do not assume the MIT License covers third-party media unless you explicitly choose to license those files that way.
