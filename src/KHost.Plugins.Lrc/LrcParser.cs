using System.Globalization;
using System.Text.RegularExpressions;
using KHost.Common.Lyrics;

namespace KHost.Plugins.Lrc;

/// <summary>One word as an .lrc file times it.</summary>
/// <param name="StartSeconds">When it is sung, after the file's offset.</param>
/// <param name="EndSeconds">When the next word starts, or the line's end for the last one.</param>
/// <param name="Text">The word, carrying the space before it when it has one.</param>
internal sealed record LrcWord(double StartSeconds, double EndSeconds, string Text);

/// <summary>One sung line: its words in order, first start to last end.</summary>
internal sealed record LrcLine(IReadOnlyList<LrcWord> Words)
{
    public double StartSeconds => Words[0].StartSeconds;

    public double EndSeconds => Words[^1].EndSeconds;
}

/// <summary>What an .lrc file says: its sung lines in time order, and the length it states.</summary>
internal sealed record LrcDocument(IReadOnlyList<LrcLine> Lines, double? LengthSeconds, bool HasWordTiming);

/// <summary>Reads plain LRC (a time per line) and Enhanced LRC (a time per word, <c>&lt;mm:ss.xx&gt;</c>,
/// or <c>[mm:ss.xxx]</c> between the words as ESLyric writes it).</summary>
/// <remarks>
/// LRC has no formal spec; this follows what the common players accept:
/// <list type="bullet">
/// <item>A line may carry several stamps (<c>[00:12.00][01:30.00]chorus</c>): it is sung at each.</item>
/// <item>A square-bracket stamp after the first word (<c>[00:12.00]A[00:12.40]B</c>) times the word
/// after it, the same as <c>&lt;00:12.40&gt;</c>; only stamps leading the line start lines.</item>
/// <item>A stamp with no words ends the line before it (an instrumental break).</item>
/// <item><c>[offset:+500]</c> is milliseconds, positive bringing the words earlier.</item>
/// <item><c>[length:3:45]</c> states the song's length.</item>
/// <item>Walaoke singer marks (<c>M:</c>, <c>F:</c>, <c>D:</c>) at a line's start are dropped, not shown.</item>
/// </list>
/// A line timed only as a whole has its words spread across it by length, so the chase sweeps the
/// line in the time it has instead of lighting it all at once. A CJK line with no spaces is spread
/// character by character, since its words are not spaced apart.
/// </remarks>
internal static partial class LrcParser
{
    /// <summary>How long the last line holds when nothing after it says when it ends.</summary>
    internal const double LastLineSeconds = 5;

    /// <summary>The longest a plain line is swept over, so a line before a long break doesn't
    /// crawl through the whole break.</summary>
    internal const double LongestLineSeconds = 8;

    private const double LastWordSeconds = 1.0;

    [GeneratedRegex(@"\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]")]
    private static partial Regex LineStamp();

    // Enhanced LRC's <mm:ss.xx>, or ESLyric's [mm:ss.xxx] once past the line's leading stamps.
    [GeneratedRegex(@"<(?<m>\d{1,3}):(?<s>\d{1,2}(?:[.:]\d{1,3})?)>|\[(?<m>\d{1,3}):(?<s>\d{1,2}(?:[.:]\d{1,3})?)\]")]
    private static partial Regex WordStamp();

    [GeneratedRegex(@"^\[([a-zA-Z#]+):(.*)\]\s*$")]
    private static partial Regex Tag();

    [GeneratedRegex(@"^\s*[MFD]:\s*")]
    private static partial Regex SingerMark();

    // The scripts written without spaces between words (Chinese, Japanese) and Korean's, which
    // sometimes is.
    [GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}\p{IsCJKUnifiedIdeographsExtensionA}\p{IsCJKCompatibilityIdeographs}\p{IsHiragana}\p{IsKatakana}\p{IsKatakanaPhoneticExtensions}\p{IsHangulSyllables}\p{IsHangulJamo}\p{IsHangulCompatibilityJamo}]")]
    private static partial Regex CjkLetter();

    public static LrcDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var offset = 0.0;
        double? length = null;
        var stamped = new List<(double Start, string Body)>();

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var stamps = LineStamp().Matches(line);

            if (stamps.Count == 0 || stamps[0].Index != 0)
            {
                if (Tag().Match(line.Trim()) is { Success: true } tag)
                    ReadTag(tag.Groups[1].Value, tag.Groups[2].Value.Trim(), ref offset, ref length);
                continue;
            }

            // Stamps lead the line back to back; the words are whatever follows the last one.
            var bodyAt = 0;
            var starts = new List<double>();
            foreach (Match stamp in stamps)
            {
                if (stamp.Index != bodyAt) break;
                if (TrySeconds(stamp.Groups[1].Value, stamp.Groups[2].Value, out var s)) starts.Add(s);
                bodyAt = stamp.Index + stamp.Length;
            }

            var body = line[bodyAt..];
            foreach (var start in starts) stamped.Add((start, body));
        }

        stamped.Sort((a, b) => a.Start.CompareTo(b.Start));

        var lines = new List<LrcLine>();
        var hasWordTiming = false;

        for (var i = 0; i < stamped.Count; i++)
        {
            var (start, body) = stamped[i];
            var next = i + 1 < stamped.Count ? stamped[i + 1].Start : (double?)null;

            var words = TrimLast(WordStamp().IsMatch(body)
                ? TimedWords(start, body, next)
                : SpreadWords(start, body, next, length));

            if (words.Count == 0) continue;
            if (WordStamp().IsMatch(body)) hasWordTiming = true;

            lines.Add(new LrcLine([.. words.Select(w => w with
            {
                StartSeconds = Math.Max(0, w.StartSeconds - offset),
                EndSeconds = Math.Max(0, w.EndSeconds - offset),
            })]));
        }

        return new LrcDocument(lines, length, hasWordTiming);
    }

    private static void ReadTag(string key, string value, ref double offset, ref double? length)
    {
        switch (key.ToLowerInvariant())
        {
            case "offset" when double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var ms):
                offset = ms / 1000.0;
                break;

            case "length" when TryLength(value, out var seconds):
                length = seconds;
                break;
        }
    }

    /// <summary>Enhanced LRC: each word starts at its own stamp and runs to the next word's.</summary>
    /// <remarks>The body has had its leading stamps taken off, so any square-bracket stamp left in
    /// it sits between words (ESLyric).</remarks>
    private static List<LrcWord> TimedWords(double lineStart, string body, double? nextLine)
    {
        var parts = new List<(double Start, string Text)>();
        var stamps = WordStamp().Matches(body);

        // Words before the first word stamp start with the line.
        var lead = body[..stamps[0].Index];
        if (!string.IsNullOrWhiteSpace(lead)) parts.Add((lineStart, lead));

        for (var i = 0; i < stamps.Count; i++)
        {
            var from = stamps[i].Index + stamps[i].Length;
            var to = i + 1 < stamps.Count ? stamps[i + 1].Index : body.Length;
            if (!TrySeconds(stamps[i].Groups["m"].Value, stamps[i].Groups["s"].Value, out var s)) continue;

            // A stamp earlier than the one before it says nothing: ESLyric writes [00:00.000] after a
            // space it stamped on its own, and the word after starts where the space did.
            if (parts.Count > 0) s = Math.Max(s, parts[^1].Start);

            // A trailing stamp with no word after it marks the last word's end.
            parts.Add((s, body[from..to]));
        }

        var words = new List<LrcWord>();
        for (var i = 0; i < parts.Count; i++)
        {
            var textPart = Clean(parts[i].Text, first: words.Count == 0);
            if (textPart.Length == 0) continue;

            // A space stamped on its own (ESLyric) still parts the words either side of it.
            if (string.IsNullOrWhiteSpace(textPart))
            {
                if (words.Count > 0 && !words[^1].Text.EndsWith(' ')) words[^1] = words[^1] with { Text = words[^1].Text + " " };
                continue;
            }

            var end = NextStart(parts, i) ?? Math.Min(parts[i].Start + LastWordSeconds, nextLine ?? double.MaxValue);
            words.Add(new LrcWord(parts[i].Start, Math.Max(end, parts[i].Start), textPart));
        }

        return words;
    }

    private static double? NextStart(List<(double Start, string Text)> parts, int i)
        => i + 1 < parts.Count ? parts[i + 1].Start : null;

    /// <summary>Plain LRC: the line's words share its time in proportion to their length.</summary>
    private static List<LrcWord> SpreadWords(double start, string body, double? nextLine, double? length)
    {
        var text = Clean(body, first: true);
        if (string.IsNullOrWhiteSpace(text)) return [];

        var end = nextLine ?? (length is { } l && l > start ? l : start + LastLineSeconds);
        end = Math.Min(end, start + LongestLineSeconds);
        if (end <= start) end = start + 0.5;

        var line = text.Trim();
        if (!line.Contains(' ') && CjkLetter().IsMatch(line)) return SpreadCharacters(start, end, line);

        return [.. LyricSyllables.SpreadByLength(start, end, text).Select(s => new LrcWord(s.StartSeconds, s.EndSeconds, s.Text))];
    }

    /// <summary>A plain CJK line with no spaces: one piece per character, so the chase moves across
    /// the line instead of lighting it whole.</summary>
    /// <remarks>A run of other letters (a Latin word inside the line) stays one piece, taking a
    /// character's share per letter. Punctuation takes no time of its own: an opening mark goes with
    /// the character after it, any other with the one before.</remarks>
    private static List<LrcWord> SpreadCharacters(double start, double end, string line)
    {
        var pieces = new List<(string Text, int Weight)>();
        var opening = "";
        var inRun = false;

        var elements = StringInfo.GetTextElementEnumerator(line);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();

            if (IsMark(CharUnicodeInfo.GetUnicodeCategory(element, 0)) is { } opens)
            {
                if (opens || pieces.Count == 0) opening += element;
                else pieces[^1] = (pieces[^1].Text + element, pieces[^1].Weight);
                inRun = false;
            }
            else if (CjkLetter().IsMatch(element) || !inRun)
            {
                pieces.Add((opening + element, 1));
                opening = "";
                inRun = !CjkLetter().IsMatch(element);
            }
            else
            {
                pieces[^1] = (pieces[^1].Text + element, pieces[^1].Weight + 1);
            }
        }

        if (opening.Length > 0)
        {
            if (pieces.Count == 0) pieces.Add((opening, 1));
            else pieces[^1] = (pieces[^1].Text + opening, pieces[^1].Weight);
        }

        var total = (double)pieces.Sum(p => p.Weight);
        var words = new List<LrcWord>(pieces.Count);
        var at = start;
        for (var i = 0; i < pieces.Count; i++)
        {
            var until = i == pieces.Count - 1 ? end : at + (end - start) * pieces[i].Weight / total;
            words.Add(new LrcWord(at, until, pieces[i].Text));
            at = until;
        }

        return words;
    }

    /// <summary>True for an opening mark, false for any other punctuation or symbol, null for a
    /// letter, digit or anything else that is sung.</summary>
    private static bool? IsMark(UnicodeCategory category) => category switch
    {
        UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation => true,
        UnicodeCategory.ClosePunctuation or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation
            or UnicodeCategory.DashPunctuation or UnicodeCategory.ConnectorPunctuation
            or UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.OtherSymbol => false,
        _ => null,
    };

    /// <summary>The words as shown: runs of space kept to one, and singer marks off the line's front.</summary>
    private static string Clean(string text, bool first)
    {
        var cleaned = Regex.Replace(text, @"\s+", " ");
        return first ? SingerMark().Replace(cleaned, "").TrimStart() : cleaned;
    }

    /// <summary>The line's last word without the space after it, which would only widen the line.</summary>
    private static List<LrcWord> TrimLast(List<LrcWord> words)
    {
        if (words.Count > 0) words[^1] = words[^1] with { Text = words[^1].Text.TrimEnd() };
        return words;
    }

    private static bool TrySeconds(string minutes, string seconds, out double total)
    {
        total = 0;
        // Some writers use a colon before the hundredths ([01:02:50]); read it as a point.
        var s = seconds.Replace(':', '.');
        if (!int.TryParse(minutes, NumberStyles.None, CultureInfo.InvariantCulture, out var m)
            || !double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var sec))
            return false;

        total = m * 60 + sec;
        return true;
    }

    private static bool TryLength(string value, out double seconds)
    {
        seconds = 0;
        var parts = value.Split(':');
        return parts.Length == 2 && TrySeconds(parts[0].Trim(), parts[1].Trim(), out seconds) && seconds > 0;
    }
}
