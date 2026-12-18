using System.Text;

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

    [Fact]
    public void Decode_ReadsUtf8_WithOrWithoutAMark()
    {
        var text = "[00:01.00]Café";
        Assert.Equal(text, LrcLyricsProvider.Decode(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(text, LrcLyricsProvider.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)]));
    }

    [Fact]
    public void Decode_ReadsUtf16_WhenMarked()
    {
        var text = "[00:01.00]Café";
        Assert.Equal(text, LrcLyricsProvider.Decode([0xFF, 0xFE, .. Encoding.Unicode.GetBytes(text)]));
    }

    [Fact]
    public void Decode_FallsBackToLatin1_ForOlderFiles()
    {
        var latin1 = Encoding.Latin1.GetBytes("[00:01.00]Café");

        Assert.Equal("[00:01.00]Café", LrcLyricsProvider.Decode(latin1));
    }
}
