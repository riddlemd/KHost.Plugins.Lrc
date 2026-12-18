<div align="center">

![KHost.Plugins.Lrc: Words from the .lrc](docs/assets/social-preview.png)

[![KHost 2.6+](https://img.shields.io/badge/KHost-2.6%2B-c8372d)](https://github.com/riddlemd/KHost)
[![KHost contracts 1.6](https://img.shields.io/badge/KHost-contracts%201.6-2f6f78)](https://github.com/riddlemd/KHost)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Platforms](https://img.shields.io/badge/platform-Windows%20%7C%20macOS%20%7C%20Linux-lightgrey)](https://github.com/riddlemd/KHost)
[![LRC / Enhanced LRC](https://img.shields.io/badge/LRC%20%2F%20Enhanced%20LRC-.lrc-4F9DA6)](https://en.wikipedia.org/wiki/LRC_(file_format))
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Install](#install) ·
[What it reads](#what-it-reads) ·
[Layout](#layout) ·
[Build from source](#build-from-source) ·
[License](#license)

</div>

---

A lyrics-format plugin for [KHost](https://github.com/riddlemd/KHost). It shows the words from an `.lrc` file beside a song: put `Song.lrc` next to
`Song.mp3` (or any plain audio or video file KHost plays) and the words scroll on the screen as
two rolling lines, lit as they are sung.

## Install

Needs KHost 2.6.0 or later.

**By hand:** unzip the [release](https://github.com/riddlemd/KHost.Plugins.Lrc/releases/latest) into its own folder
under KHost's `plugins/` directory, enable it on KHost's Plugins page, and restart KHost. The zip carries
`manifest.json`, the entry dll and its `.deps.json`, and never a copy of the KHost contract assemblies.

## What it reads

- `Song.lrc` beside `Song.mp3`, `Song.mp4` or any plain audio or video file KHost plays.
- **Plain LRC** (`[mm:ss.xx]` per line): each line is swept across the time it has, word by word by length.
- **Enhanced LRC** (`<mm:ss.xx>` per word) and the **ESLyric** variant (`[mm:ss.xxx]` between words): each word lights
  at its own time.
- **Japanese, Chinese and Korean** lines with no spaces are lit character by character, so the chase still moves
  across the line.
- Several stamps on one line (`[00:12.00][01:30.00]`), `[offset:]` and `[length:]`.
- Files are read as UTF-8 (with or without a byte-order mark) or UTF-16 with one, else as Latin-1. Files over 1 MB are
  skipped.
- A CD+G song (`.cdg` beside it) is left alone: its words are already in its picture.
- A file that cannot be read gives no lyrics and a warning in KHost's log; the song plays as it would without the
  plugin.

## Layout

Two rolling lines, centred: each line's box runs the screen's width and KHost centres the words in it, so nothing
guesses how wide they draw.

## Build from source

The plugin builds against the published contracts, `KHost.Abstractions` and `KHost.Common` 1.6.0, as NuGet packages.

```bash
dotnet test
dotnet build src/KHost.Plugins.Lrc -c Release
```

The plugin is `manifest.json`, `KHost.Plugins.Lrc.dll` and `KHost.Plugins.Lrc.deps.json` from
`src/KHost.Plugins.Lrc/bin/Release/net10.0/`.

## License

[MIT](LICENSE) © 2026 Michael Riddle
