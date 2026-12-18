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

    // ESLyric writes a word's stamp in square brackets between the words. They are word stamps,
    // as in Enhanced LRC, not text: drawn, they would read "一[00:01.400]二".
    [Fact]
    public async Task EsLyricStampsInsideALine_TimeTheWords_AndAreNotShown()
    {
        var song = Fixture("eslyric-inline-stamps.lrc");

        var lyrics = await _provider.GetTimedLyricsAsync(song);

        var lines = lyrics!.Pages.Select(p => p.Lines[0].Syllables).ToList();
        Assert.Equal(["一二三四", "One two three", "七 八", "五六"], lines.Select(l => string.Concat(l.Select(s => s.Text))));
        Assert.Equal(["一", "二", "三", "四"], lines[0].Select(s => s.Text));
        Assert.Equal([1.0, 1.4, 1.8, 2.2], lines[0].Select(s => Math.Round(s.StartSeconds, 3)));
        Assert.Equal(2.6, lines[0][^1].EndSeconds, 3);
        Assert.Equal(["One ", "two ", "three"], lines[1].Select(s => s.Text));
        Assert.Equal([3.0, 3.5, 4.0], lines[1].Select(s => Math.Round(s.StartSeconds, 3)));
    }

    // ESLyric stamps a space on its own and follows it with [00:00.000], which means "no time of
    // its own", not the song's start: read literally, a word lights before the line appears.
    [Fact]
    public async Task EsLyricZeroStampAfterASpace_StartsTheWordWhereTheSpaceDid_AndKeepsTheSpace()
    {
        var song = Fixture("eslyric-inline-stamps.lrc");

        var lyrics = await _provider.GetTimedLyricsAsync(song);

        var line = lyrics!.Pages[2].Lines[0].Syllables;
        Assert.Equal([("七 ", 5.0, 5.3), ("八", 5.3, 5.6)], line.Select(s => (s.Text, Math.Round(s.StartSeconds, 3), Math.Round(s.EndSeconds, 3))));
    }

    // Chinese and Japanese leave no spaces between words, so a plain line split at spaces is one
    // piece and lights all at once. Each character takes its share instead, so the chase moves.
    [Fact]
    public async Task APlainCjkLineWithNoSpaces_IsSweptCharacterByCharacter()
    {
        var song = Touch("Song.mp3");
        Touch("Song.lrc", "[00:10.00]一二三四\n[00:14.00]いちにさん\n[00:19.00]하나둘셋\n[00:22.00]Hi there\n[00:25.00]「一二」、三\n[00:28.00]夜にrunする\n[00:31.00]");

        var lyrics = await _provider.GetTimedLyricsAsync(song);

        var lines = lyrics!.Pages.Select(p => p.Lines[0].Syllables).ToList();
        Assert.Equal(["一", "二", "三", "四"], lines[0].Select(s => s.Text));
        Assert.Equal([10.0, 11.0, 12.0, 13.0], lines[0].Select(s => Math.Round(s.StartSeconds, 3)));
        Assert.Equal(14.0, lines[0][^1].EndSeconds, 3);
        Assert.Equal(["い", "ち", "に", "さ", "ん"], lines[1].Select(s => s.Text));
        Assert.Equal(["하", "나", "둘", "셋"], lines[2].Select(s => s.Text));
        // A line with spaces is still split at them.
        Assert.Equal(["Hi", " there"], lines[3].Select(s => s.Text));
        // Punctuation rides with the character it belongs to rather than taking time of its own.
        Assert.Equal(["「一", "二」、", "三"], lines[4].Select(s => s.Text));
        // A Latin word inside a CJK line stays whole.
        Assert.Equal(["夜", "に", "run", "す", "る"], lines[5].Select(s => s.Text));
    }

    /// <summary>The named fixture beside a song of the same name, as a user would have it.</summary>
    private string Fixture(string name)
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", name), Path.Combine(_dir, "Song.lrc"));
        return Touch("Song.mp3");
    }
}
