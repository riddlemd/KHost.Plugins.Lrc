using System.Text;
using KHost.Common.Lyrics;
using Microsoft.Extensions.Logging;

namespace KHost.Plugins.Lrc.Tests;

public sealed class LrcLyricsProviderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("khost-lrc-test-").FullName;
    private readonly LrcLyricsProvider _provider = new();

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Touch(string name, string content = "")
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void ASongWithAnLrcBesideIt_IsClaimed()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[00:01.00]Words");

        Assert.True(_provider.CanProvide(song));
    }

    [Fact]
    public void AVideoSong_IsClaimedToo()
    {
        var song = Touch("Song.mp4");
        Touch("Song.lrc", "[00:01.00]Words");

        Assert.True(_provider.CanProvide(song));
    }

    [Fact]
    public void ASongWithNoLrc_IsNotClaimed()
        => Assert.False(_provider.CanProvide(Touch("Song.mp3")));

    // A CD+G song's words are its picture; drawing an .lrc over it would show them twice.
    [Fact]
    public void TheAudioHalfOfAnMp3PlusG_IsNotClaimed()
    {
        var song = Touch("Song.mp3");
        Touch("Song.cdg");
        Touch("Song.lrc", "[00:01.00]Words");

        Assert.False(_provider.CanProvide(song));
    }

    [Fact]
    public void ACdgOrZip_IsNotClaimed()
    {
        Touch("Song.lrc", "[00:01.00]Words");

        Assert.False(_provider.CanProvide(Touch("Song.cdg")));
        Assert.False(_provider.CanProvide(Touch("Song.zip")));
    }

    [Fact]
    public void AnotherPluginsContainer_IsNotClaimed()
    {
        Touch("Song.lrc", "[00:01.00]Words");

        Assert.False(_provider.CanProvide(Touch("Song.kfn")));
    }

    [Fact]
    public async Task TheWordsComeFromTheLrc()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[00:01.00]<00:01.00>Hello <00:01.50>world<00:02.00>");

        var lyrics = await _provider.GetTimedLyricsAsync(song);

        Assert.NotNull(lyrics);
        Assert.Equal("Hello world", string.Concat(lyrics.Pages[0].Lines[0].Syllables.Select(s => s.Text)));
    }

    [Fact]
    public async Task AnLrcWithNoTimedLines_GivesNull()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[ar:Somebody]\njust text");

        Assert.Null(await _provider.GetTimedLyricsAsync(song));
    }

    [Fact]
    public async Task AnEmptyLrc_GivesNull()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc");

        Assert.Null(await _provider.GetTimedLyricsAsync(song));
    }

    // Decoding itself is KHost.Common's; this holds that the provider hands it the file's bytes.
    [Fact]
    public async Task AUtf16Lrc_IsRead()
    {
        var song = Touch("Song.mp3");
        File.WriteAllBytes(Path.Combine(_dir, "Song.lrc"), [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("[00:01.00]Café")]);

        var lyrics = await _provider.GetTimedLyricsAsync(song);

        Assert.Equal("Café", lyrics!.Pages[0].Lines[0].Syllables[0].Text);
    }

    [Fact]
    public async Task AnLrcPastTheSizeLimit_GivesNull()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[00:01.00]Words\n" + new string('x', (int)LyricSidecar.DefaultLargestBytes));

        Assert.Null(await _provider.GetTimedLyricsAsync(song));
    }

    // A file the host cannot read is a song without words, not an error the host has to handle.
    [Fact]
    public async Task AnLrcThatCannotBeRead_GivesNull_AndLogsAWarning()
    {
        var logger = new ListLogger<LrcLyricsProvider>();
        var provider = new LrcLyricsProvider(logger);
        var song = Touch("Song.mp3");
        var lrc = Touch("Song.lrc", "[00:01.00]Words");

        using (new FileStream(lrc, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(await provider.GetTimedLyricsAsync(song));
        }

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(song));
    }

    [Fact]
    public async Task Cancelling_IsNotSwallowed()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[00:01.00]Words");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _provider.GetTimedLyricsAsync(song, new CancellationToken(canceled: true)));
    }
}
