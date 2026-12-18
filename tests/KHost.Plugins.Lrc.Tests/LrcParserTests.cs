namespace KHost.Plugins.Lrc.Tests;

public class LrcParserTests
{
    [Fact]
    public void PlainLine_SpreadsItsWordsAcrossItsTime_ByLength()
    {
        var doc = LrcParser.Parse("[00:10.00]Hi there\n[00:13.00]Next line");

        var words = doc.Lines[0].Words;
        Assert.Equal(["Hi", " there"], words.Select(w => w.Text));
        Assert.Equal(10, words[0].StartSeconds, 3);
        Assert.Equal(13, words[^1].EndSeconds, 3);
        // "Hi" is 2 letters of 7: it gets 2/7 of the three seconds.
        Assert.Equal(10 + 3 * 2.0 / 7, words[0].EndSeconds, 3);
        Assert.False(doc.HasWordTiming);
    }

    [Fact]
    public void EnhancedLine_TimesEachWordFromItsOwnStamp()
    {
        var doc = LrcParser.Parse("[00:01.00]<00:01.00>Hello <00:01.50>world<00:02.20>\n[00:05.00]<00:05.00>Again");

        var words = doc.Lines[0].Words;
        Assert.Equal(["Hello ", "world"], words.Select(w => w.Text));
        Assert.Equal((1.0, 1.5), (words[0].StartSeconds, words[0].EndSeconds));
        // The trailing stamp ends the last word.
        Assert.Equal((1.5, 2.2), (words[1].StartSeconds, words[1].EndSeconds));
        Assert.True(doc.HasWordTiming);
    }

    [Fact]
    public void EnhancedLastWord_WithNoClosingStamp_HoldsBriefly_NotUntilTheNextLine()
    {
        var doc = LrcParser.Parse("[00:01.00]<00:01.00>Only\n[00:30.00]<00:30.00>Later");

        Assert.Equal(2.0, doc.Lines[0].Words[0].EndSeconds, 3);
    }

    [Fact]
    public void SquareStampsInsideALine_AreWordStamps_WhileLeadingOnesStillStartLines()
    {
        var doc = LrcParser.Parse("[00:10.00]A[00:10.50]B[00:11.00]\n[00:20.00][00:30.00]Chorus");

        Assert.Equal([10.0, 20.0, 30.0], doc.Lines.Select(l => l.StartSeconds));
        Assert.Equal([("A", 10.0, 10.5), ("B", 10.5, 11.0)], doc.Lines[0].Words.Select(w => (w.Text, w.StartSeconds, w.EndSeconds)));
        Assert.Equal(["Chorus", "Chorus"], doc.Lines.Skip(1).Select(l => l.Words.Single().Text));
        Assert.True(doc.HasWordTiming);
    }

    [Fact]
    public void RepeatedStamps_SingTheLineAtEachTime_InTimeOrder()
    {
        var doc = LrcParser.Parse("[00:20.00][00:05.00]Chorus\n[00:10.00]Verse");

        Assert.Equal([5.0, 10.0, 20.0], doc.Lines.Select(l => l.StartSeconds));
        Assert.Equal(["Chorus", "Verse", "Chorus"], doc.Lines.Select(l => l.Words[0].Text));
    }

    [Fact]
    public void EmptyStamp_EndsTheLineBeforeIt()
    {
        var doc = LrcParser.Parse("[00:01.00]Words\n[00:03.00]\n[00:20.00]More");

        Assert.Equal(2, doc.Lines.Count);
        Assert.Equal(3.0, doc.Lines[0].EndSeconds, 3);
    }

    [Fact]
    public void PlainLineBeforeALongBreak_IsSweptNoLongerThanTheLimit()
    {
        var doc = LrcParser.Parse("[00:01.00]Before the solo\n[01:00.00]After");

        Assert.Equal(1 + LrcParser.LongestLineSeconds, doc.Lines[0].EndSeconds, 3);
    }

    [Fact]
    public void Offset_PositiveBringsTheWordsEarlier()
    {
        var doc = LrcParser.Parse("[offset:+500]\n[00:10.00]Line");

        Assert.Equal(9.5, doc.Lines[0].StartSeconds, 3);
    }

    [Fact]
    public void Tags_LengthIsRead_AndTagsAreNeverSung()
    {
        var doc = LrcParser.Parse("[ar:Someone]\n[ti:Song]\n[length: 3:45]\n[00:01.00]Words");

        Assert.Equal(225, doc.LengthSeconds);
        Assert.Single(doc.Lines);
    }

    [Fact]
    public void SingerMarks_AreDroppedFromTheWords()
    {
        var doc = LrcParser.Parse("[00:01.00]F: She sings\n[00:04.00]M:He sings");

        Assert.Equal("She", doc.Lines[0].Words[0].Text);
        Assert.Equal("He", doc.Lines[1].Words[0].Text);
    }

    [Fact]
    public void ColonBeforeHundredths_IsReadAsAPoint()
    {
        var doc = LrcParser.Parse("[01:02:50]Line");

        Assert.Equal(62.5, doc.Lines[0].StartSeconds, 3);
    }

    [Fact]
    public void Garbage_GivesNoLines_NotAThrow()
    {
        var doc = LrcParser.Parse("this is not\nan lrc file [at all]");

        Assert.Empty(doc.Lines);
    }
}
