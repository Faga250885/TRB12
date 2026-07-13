# TRB12 (Tekken Rank Bar 12)

A floating Windows widget that shows your live Tekken 8 match history — rival name,
character, points won/lost, and result — right on top of the game. Data comes from
[wank.wavu.wiki](https://wank.wavu.wiki/).

Only visible while Tekken 8 is running (or always, if you prefer), sits flush with the
bottom of the screen above everything else, and needs no login or API key.

## Features

- Live match chips (rival, character, points delta, W/L/D) pulled from wank.wavu.wiki
- Session bar: player name, current rating, time since Tekken 8 launched, and points
  won/lost in the current session
- "Only over Tekken 8" or "Always show" display modes
- Adjustable size (Small/Medium/Large), opacity, and refresh interval
- Switch tracked player from the in-app search (same lookup as wank.wavu.wiki)
- Optional "Start with Windows" toggle
- Tray icon with the full menu (right-click, or left-click the logo in the bar)

## Install

1. Download the latest `TRB12.exe` from [Releases](../../releases/latest).
2. Run it. No .NET install required — it's self-contained.
3. Right-click the bar (or the tray icon) to open the menu and pick your player via
   **Change Player...**.

Windows may show a SmartScreen warning for unsigned executables — click **More info →
Run anyway**. The source is public here if you'd rather build it yourself (below).

## Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and Windows.

```powershell
dotnet publish src/Tekken8Widget -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The executable is produced at
`src/Tekken8Widget/bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/Tekken8Widget.exe`.

## Notes

- Detects Tekken 8 by its process name (`Polaris-Win64-Shipping`, the Unreal Engine
  executable) — if a future patch renames it, update `GameProcessName` in
  `MainWindow.xaml.cs`.
- Match data is scraped from wank.wavu.wiki's public pages; this project isn't affiliated
  with wavu.wiki or Bandai Namco.

## License

MIT — see [LICENSE](LICENSE).
