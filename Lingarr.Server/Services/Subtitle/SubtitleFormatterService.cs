using System.Text.RegularExpressions;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models.FileSystem;

namespace Lingarr.Server.Services.Subtitle;

public class SubtitleFormatterService : ISubtitleFormatterService
{
    internal const char RightToLeftEmbedding = '\u202B';
    internal const char PopDirectionalFormatting = '\u202C';

    // Leading/trailing HTML (<...>) or ASS/SSA ({...}) tags preserved outside RTL BiDi markers.
    private static readonly Regex LeadingTagsPattern = new(
        @"^(?:<[^>]+>|\{[^}]+\})+",
        RegexOptions.Compiled);

    private static readonly Regex TrailingTagsPattern = new(
        @"(?:<[^>]+>|\{[^}]+\})+$",
        RegexOptions.Compiled);
    // Lines that begin with a vector drawing prefix — command letter followed
    // by at least two coord/command tokens. Catches both whole-string vector
    // paths ("m 0 0 l 100 100") and lines where drawing data leaks alongside
    // a short trailing token ("m 0 0 ka", "m 0 0 text without close"). Based
    // on @rowanfuchs's multi-command correction with a (?=\s|$) lookahead
    // that allows trailing content while still demanding a well-formed prefix.
    private static readonly Regex VectorPrefixPattern = new(
        @"^[mlcbsnMLCBSN](?:\s+(?:[mlcbsnMLCBSN]|[+-]?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)){2,}(?=\s|$)",
        RegexOptions.Compiled);

    // ASS drawing-mode blocks {\pN}...{\pM} — stripped before generic tag removal.
    private static readonly Regex DrawingTagPattern = new(
        @"\\[pP][0-9].*?\\[pP][0-9]",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    /// <inheritdoc />
    public static string RemoveMarkup(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) {
            return string.Empty;
        }

        // Strip ASS drawing-mode blocks {\pN}...{\p0} before generic tag removal
        string stripped = DrawingTagPattern.Replace(input, string.Empty);

        // Remove SSA/ASS style tags: {\...}
        stripped = Regex.Replace(stripped, @"\{.*?\}", string.Empty);

        // Remove HTML-style tags: <...>
        stripped = Regex.Replace(stripped, @"<.*?>", string.Empty);

        // Replace SSA line breaks and hard spaces with spaces
        stripped = stripped.Replace("\\N", " ").Replace("\\n", " ").Replace("\\h", " ");

        // Replace tab characters (escaped or literal)
        stripped = stripped.Replace("\\t", " ").Replace("\t", " ");

        // Collapse multiple whitespace into a single space
        stripped = Regex.Replace(stripped, @"\s{2,}", " ");

        var result = stripped.Trim();

        // Drop lines that begin with a vector drawing prefix.
        if (VectorPrefixPattern.IsMatch(result)) {
            return string.Empty;
        }

        return result;
    }

    /// <summary>
    /// Wraps non-empty text in Unicode RLE (U+202B) / PDF (U+202C) markers so neutral trailing
    /// punctuation renders on the RTL side in LTR-default players (such as WebVTT/Jellyfin).
    /// Leading and trailing HTML/ASS formatting tags remain outside the markers, and lines
    /// already wrapped are left unchanged.
    /// </summary>
    public static string WrapRtlLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return line;
        }

        if (line.Contains('\n'))
        {
            var segments = line.Split('\n');
            for (var i = 0; i < segments.Length; i++)
            {
                var hasCarriageReturn = segments[i].EndsWith('\r');
                var segment = hasCarriageReturn ? segments[i][..^1] : segments[i];
                var wrapped = WrapSingleRtlLine(segment);
                segments[i] = hasCarriageReturn ? wrapped + '\r' : wrapped;
            }
            return string.Join('\n', segments);
        }

        return WrapSingleRtlLine(line);
    }

    /// <summary>
    /// Removes Unicode RLE (U+202B) and PDF (U+202C) direction markers from a line.
    /// </summary>
    public static string StripRtlMarkers(string line) =>
        string.IsNullOrEmpty(line)
            ? line
            : line.Replace("\u202B", string.Empty).Replace("\u202C", string.Empty);

    /// <summary>
    /// Applies <see cref="WrapRtlLine"/> to every translated line in the subtitle list.
    /// </summary>
    public static void ApplyRtlMarkers(List<SubtitleItem> subtitles)
    {
        foreach (var subtitle in subtitles)
        {
            for (var i = 0; i < subtitle.TranslatedLines.Count; i++)
            {
                subtitle.TranslatedLines[i] = WrapRtlLine(subtitle.TranslatedLines[i]);
            }
        }
    }

    private static string WrapSingleRtlLine(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment))
        {
            return segment;
        }

        var leadingMatch = LeadingTagsPattern.Match(segment);
        var leadingTags = leadingMatch.Success ? leadingMatch.Value : string.Empty;
        var afterLeading = segment[leadingTags.Length..];

        var trailingMatch = TrailingTagsPattern.Match(afterLeading);
        var trailingTags = trailingMatch.Success ? trailingMatch.Value : string.Empty;
        var inner = afterLeading[..^trailingTags.Length];

        if (string.IsNullOrWhiteSpace(inner))
        {
            return segment;
        }

        var trimmedInner = inner.Trim();
        if (trimmedInner.Length >= 2
            && trimmedInner[0] == RightToLeftEmbedding
            && trimmedInner[^1] == PopDirectionalFormatting)
        {
            return segment;
        }

        return $"{leadingTags}{RightToLeftEmbedding}{inner}{PopDirectionalFormatting}{trailingTags}";
    }
}
