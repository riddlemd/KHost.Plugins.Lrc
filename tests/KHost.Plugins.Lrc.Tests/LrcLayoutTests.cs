using KHost.Abstractions.Models;

namespace KHost.Plugins.Lrc.Tests;

public class LrcLayoutTests
{
    private static LrcDocument Doc(string lrc) => LrcParser.Parse(lrc);

    [Fact]
    public void NoLines_GivesNoTiming()
        => Assert.Null(LrcLayout.Lay(Doc("[ar:Nobody]")));

    [Fact]
    public void Lines_TakeTheTopAndBottomSlotsInTurn()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:01.00]One\n[00:03.00]Two\n[00:05.00]Three"))!;

        var ys = lyrics.Pages.Select(p => p.Lines[0].Position!.Y).ToList();
        Assert.Equal(ys[0], ys[2]);
        Assert.True(ys[1] > ys[0]);
    }

    [Fact]
    public void ALine_AppearsOnlyOnceTheLineTwoBeforeItHasGone()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:01.00]One\n[00:02.00]Two\n[00:03.00]Three\n[00:04.00]Four"))!;

        var pages = lyrics.Pages;
        Assert.True(pages[2].ShowFromSeconds >= pages[0].ShowUntilSeconds);
        Assert.True(pages[3].ShowFromSeconds >= pages[1].ShowUntilSeconds);
    }

    [Fact]
    public void EveryLine_IsOnScreenBeforeItsFirstWord_AndUntilItsLast()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:01.00]One\n[00:02.00]Two\n[00:03.00]Three\n[00:04.00]Four\n[00:20.00]Five"))!;

        foreach (var page in lyrics.Pages)
        {
            var syllables = page.Lines[0].Syllables;
            Assert.True(page.ShowFromSeconds <= syllables[0].StartSeconds);
            Assert.True(page.ShowUntilSeconds >= syllables[^1].EndSeconds);
        }
    }

    [Fact]
    public void ALineNeverAppearsMoreThanTheShowAheadEarly()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:30.00]Late start"))!;

        Assert.Equal(30 - LrcLayout.ShowAheadSeconds, lyrics.Pages[0].ShowFromSeconds, 3);
    }

    // The display centres the words in the box once it knows how wide they draw; a guess here
    // would be furthest out for CJK, whose characters are near square.
    [Fact]
    public void EveryLine_GetsTheSameFullWidthBox_InsideTheMargins_AndIsCentred()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:01.00]Hi\n[00:03.00]" + new string('x', 200) + "\n[00:05.00]你問我愛你有多深"))!;

        var lines = lyrics.Pages.Select(p => p.Lines[0]).ToList();
        Assert.All(lines, line => Assert.Equal(LyricAlignment.Center, line.Alignment));
        Assert.Single(lines.Select(l => (l.Position!.X, l.Position.Width)).Distinct());

        var box = lines[0].Position!;
        Assert.True(box.X > 0);
        Assert.Equal(LrcLayout.Bounds.Width - box.X, box.X + box.Width, 3);
        Assert.True(box.Width >= LrcLayout.Bounds.Width * 0.9);
    }

    [Fact]
    public void ALongSilence_GetsACountInEndingOnTheNextWord()
    {
        var lyrics = LrcLayout.Lay(Doc("[00:01.00]Intro line\n[00:03.00]\n[00:30.00]After the break"))!;

        var bar = Assert.Single(lyrics.CountIns);
        Assert.Equal(30, bar.EndSeconds, 3);
    }

    [Fact]
    public void Duration_IsTheStatedLength_WhenItCoversTheWords()
    {
        Assert.Equal(200, LrcLayout.Lay(Doc("[length:3:20]\n[00:01.00]Line"))!.DurationSeconds, 3);
    }

    [Fact]
    public void HebrewWords_MarkTheSongRightToLeft()
    {
        Assert.True(LrcLayout.Lay(Doc("[00:01.00]שלום"))!.IsRightToLeft);
        Assert.False(LrcLayout.Lay(Doc("[00:01.00]Hello"))!.IsRightToLeft);
    }
}
