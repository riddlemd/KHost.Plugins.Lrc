using System.Text;
using KHost.Abstractions.Models;
using KHost.Abstractions.Services;
using KHost.Common.Media;

namespace KHost.Plugins.Lrc;

/// <summary>Hands KHost the words from an .lrc file sitting beside a song (<c>song.mp3</c> +
/// <c>song.lrc</c>).</summary>
/// <remarks>Only plain audio and video files are claimed. A CD+G song's words are its picture, so
/// an .lrc beside one (or beside the audio half of an MP3+G pair) is left alone rather than drawn
/// over it.</remarks>
public sealed class LrcLyricsProvider : ITimedLyricsProvider
{
    /// <summary>A lyrics file is a few kilobytes; anything past this is not one.</summary>
    internal const long LargestFile = 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly HashSet<string> PlainMedia = new(
        MediaFormats.AudioExtensions.Concat(MediaFormats.VideoExtensions),
        StringComparer.OrdinalIgnoreCase);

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
    public bool CanProvide(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !PlainMedia.Contains(Path.GetExtension(filePath)))
            return false;

        if (MediaFormats.FindKaraokeGraphics(filePath) is not null)
            return false;

        return FindLrc(filePath) is not null;
    }

    /// <inheritdoc />
    public async Task<TimedLyrics?> GetTimedLyricsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (FindLrc(filePath) is not { } lrc) return null;

        var info = new FileInfo(lrc);
        if (info.Length is 0 or > LargestFile) return null;

        var bytes = await File.ReadAllBytesAsync(lrc, cancellationToken).ConfigureAwait(false);
        return LrcLayout.Lay(LrcParser.Parse(Decode(bytes)));
    }

    /// <summary>The .lrc beside <paramref name="mediaPath"/>, matching its name in any case.</summary>
    internal static string? FindLrc(string mediaPath)
    {
        var exact = Path.ChangeExtension(mediaPath, ".lrc");
        if (File.Exists(exact)) return exact;

        // Windows and macOS disks already match names in any case. Only a case-sensitive one
        // (Linux) can hold Song.LRC beside Song.mp3, and only there is the folder listed.
        if (!OperatingSystem.IsLinux()) return null;

        var directory = Path.GetDirectoryName(mediaPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return null;

        var stem = Path.GetFileNameWithoutExtension(mediaPath);
        return Directory.EnumerateFiles(directory, stem + ".*", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive })
            .FirstOrDefault(f => string.Equals(Path.GetExtension(f), ".lrc", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>UTF-8 (with or without a byte-order mark) or UTF-16 when marked; anything else is
    /// read as Latin-1, which is what older Western tools wrote.</summary>
    internal static string Decode(byte[] bytes)
    {
        if (bytes is [0xEF, 0xBB, 0xBF, ..]) return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes is [0xFE, 0xFF, ..]) return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try { return StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }
}
