using KHost.Abstractions.Models;
using KHost.Abstractions.Services;
using KHost.Common.Lyrics;

namespace KHost.Plugins.Lrc;

/// <summary>Hands KHost the words from an .lrc file sitting beside a song (<c>song.mp3</c> +
/// <c>song.lrc</c>).</summary>
/// <remarks>Only plain audio and video files are claimed. A CD+G song's words are its picture, so
/// an .lrc beside one (or beside the audio half of an MP3+G pair) is left alone rather than drawn
/// over it.</remarks>
public sealed class LrcLyricsProvider : ITimedLyricsProvider
{
    /// <param name="plugin">Unused. Taken so an older host, which always hands an extension its
    /// plugin's context, can build this; a current host hands it only to a constructor that asks.</param>
    public LrcLyricsProvider(IPluginContext plugin)
    {
    }

    /// <summary>For tests: the context is never read.</summary>
    internal LrcLyricsProvider()
    {
    }

    /// <inheritdoc />
    /// <remarks>Asked of every song the host reads words for, so it only looks for the file.</remarks>
    public bool CanProvide(string filePath) => LyricSidecar.Find(filePath, ".lrc") is not null;

    /// <inheritdoc />
    public async Task<TimedLyrics?> GetTimedLyricsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (LyricSidecar.Find(filePath, ".lrc") is not { } lrc) return null;

        var bytes = await LyricSidecar.ReadAsync(lrc, cancellationToken: cancellationToken).ConfigureAwait(false);
        return bytes is null ? null : LrcLayout.Lay(LrcParser.Parse(LyricText.Decode(bytes)));
    }
}
