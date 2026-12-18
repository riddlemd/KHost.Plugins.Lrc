# LRC Lyrics for KHost

A KHost plugin that shows the words from an `.lrc` file beside a song: put `Song.lrc` next to
`Song.mp3` (or any plain audio or video file KHost plays) and the words scroll on the screen as
two rolling lines, lit as they are sung.

- Plain LRC (`[mm:ss.xx]` per line): each line is swept across the time it has.
- Enhanced LRC (`<mm:ss.xx>` per word) and the ESLyric variant (`[mm:ss.xxx]` between words):
  each word lights at its own time.
- Several stamps on one line (`[00:12.00][01:30.00]`), `[offset:]` and `[length:]` are read.
- A CD+G song (`.cdg` beside it) is left alone: its words are already in its picture.

Needs KHost 2.6.0 or later.

## Building

```
dotnet test
dotnet build src/KHost.Plugins.Lrc -c Release
```

The plugin is `manifest.json`, `KHost.Plugins.Lrc.dll` and `KHost.Plugins.Lrc.deps.json` from the
Release output.

## Licence

MIT
