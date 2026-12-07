# Lords of the Fallen Quest Tracker

A Windows app that tracks every NPC questline and all three endings (Radiance, Inferno, Umbral) in Lords of the Fallen (2023). It shows the steps one at a time with spoiler hiding, keeps a separate playthrough for each save slot, and reads your game saves to tick off progress automatically.

Fan-made. Not affiliated with Hexworks or CI Games.

## How it works

- **The page** (`Quest Tracker.html`) is a single self-contained HTML file. It holds the quest data, the UI, and a save parser. The parser decompresses the game's UE5 `.sav` files in the browser and reads the quest flags and tag containers.
- **The app** (`source/`) is a small WinForms + WebView2 host. It does three things:
  - serves the page at `https://tracker.local/`
  - serves the save folder (`%LOCALAPPDATA%\LOTF2\Saved\SaveGames`) read-only at `https://saves.tracker.local/`
  - watches that folder and tells the page to re-sync when the game saves

  Saves are only ever read, never written.
- The same page also works on its own in a browser, where you pick the save folder by hand.

## Layout

| Path | What it is |
| --- | --- |
| `page/template.html` | Page source: UI, rendering, save parser, sync rules |
| `page/quests.json` | NPC questlines and their steps |
| `page/endings.json` | Endings, missable items and tips |
| `page/build.ps1` | Builds `Quest Tracker.html` from the three files above |
| `Quest Tracker.html` | Built page (committed, because the app project links it) |
| `source/` | The WebView2 app (C#, .NET) |
| `icon.ico` | App icon |

## Building

Rebuild the page after you change anything in `page/`:

```powershell
powershell -ExecutionPolicy Bypass -File page\build.ps1
```

Build the app for this PC. This needs the .NET desktop runtime:

```powershell
cd source; dotnet publish -c Release -r win-x64 --self-contained false -o ..\App
```

Build a no-install version to share. This bundles .NET (about 50 MB):

```powershell
cd source; dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ..\dist
```

`App/`, `dist/`, build output and zips are ignored by git.
