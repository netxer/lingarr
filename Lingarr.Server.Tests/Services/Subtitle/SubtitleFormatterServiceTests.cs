using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Lingarr.Server.Interfaces.Services.Subtitle;
using Lingarr.Server.Models;
using Lingarr.Server.Models.FileSystem;
using Lingarr.Server.Services;
using Lingarr.Server.Services.Subtitle;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lingarr.Server.Tests.Services.Subtitle;

/// <summary>
/// Tests for SubtitleFormatterService — markup removal and SVG vector drawing skip.
/// </summary>
public class SubtitleFormatterServiceTests
{
    // ===== Normal text handling =====

    [Fact]
    public void RemoveMarkup_PlainText_ReturnsUnchanged()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello world");
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_WithAssTags_StripsTags()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello {\\b}world{\\b0}");
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_WithHtmlTags_StripsTags()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello <b>world</b>");
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_WithLineBreaks_ConvertsToSpaces()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello\\Nworld\\nsecond line");
        Assert.Equal("Hello world second line", result);
    }

    [Fact]
    public void RemoveMarkup_WithHardSpace_ConvertsToSpace()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello\\hworld");
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_WithTab_ConvertsToSpace()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello\\tworld");
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_WithMultipleWhitespace_CollapsesToSingleSpace()
    {
        var result = SubtitleFormatterService.RemoveMarkup("Hello   world\\n\\n  test");
        Assert.Equal("Hello world test", result);
    }

    [Fact]
    public void RemoveMarkup_EmptyString_ReturnsEmpty()
    {
        var result = SubtitleFormatterService.RemoveMarkup("");
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_Null_ReturnsEmpty()
    {
        var result = SubtitleFormatterService.RemoveMarkup(null!);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_WhitespaceOnly_ReturnsEmpty()
    {
        var result = SubtitleFormatterService.RemoveMarkup("   ");
        Assert.Equal(string.Empty, result);
    }

    // ===== ASS drawing-mode tag stripping ({\pN}...{\p0}) =====

    /// <summary>
    /// Karaoke/OP subtitles in anime use {\p1} drawing mode to render vector text.
    /// The drawing commands remain after tag stripping if not handled explicitly.
    /// </summary>
    [Fact]
    public void RemoveMarkup_WithDrawingModeTags_StripsTagAndVectorCommands()
    {
        // {\p1} enables drawing mode; {\p0} disables; commands in between are vector data
        var input = "{\\p1}m 0 0 l 100 100{\\p0}";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        // After stripping {\p1}...{\p0} the inner vector path would remain,
        // but our regex strips the entire {\pN}...{\p0} block first
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_DrawingModeTagInMiddle_StripsAndReturnsText()
    {
        var input = "Hello {\\p1}m 0 0{\\p0} world";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal("Hello world", result);
    }

    [Fact]
    public void RemoveMarkup_NestedTags_StripsCorrectly()
    {
        var input = "{\\blur5}{\\p1}m 0 0{\\p0}{\\blur0}Text";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal("Text", result);
    }

    // ===== Bare SVG vector path detection =====

    /// <summary>
    /// Some ASS files store vector art as plain text (no {\pN} wrapping).
    /// The text field contains only SVG-like commands: "m 0 0 l 100 100".
    /// These must be detected and skipped — they are not translatable text.
    /// </summary>
    [Fact]
    public void RemoveMarkup_BareVectorPath_mCommand_ReturnsEmpty()
    {
        var input = "m 0 0";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_BareVectorPath_mWithCoordinates_ReturnsEmpty()
    {
        var input = "m 0 0 l 100 200 l -50 75";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_BareVectorPath_MixedCaseCommand_ReturnsEmpty()
    {
        var result1 = SubtitleFormatterService.RemoveMarkup("M 0 0 L 100 200");
        var result2 = SubtitleFormatterService.RemoveMarkup("c 10 20 30 40 50 60");
        var result3 = SubtitleFormatterService.RemoveMarkup("B 1 2 3 4 5 6");
        Assert.Equal(string.Empty, result1);
        Assert.Equal(string.Empty, result2);
        Assert.Equal(string.Empty, result3);
    }

    [Fact]
    public void RemoveMarkup_BareVectorPath_WithDecimalCoords_ReturnsEmpty()
    {
        var input = "m 0.5 -10.25 l 100.0 200.5";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_BareVectorPath_WithScientificNotation_ReturnsEmpty()
    {
        var input = "m 1e2 2E-3 l 3.5e1 -4.2E+2";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RemoveMarkup_BareVectorPath_ChainedCommands_ReturnsEmpty()
    {
        // Bare vector lines often chain multiple commands without {\pN} tags
        var input = "m 9 23 b 8 22 b 4 18 b 6 25 b 8 12";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    /// <summary>
    /// Text that LOOKS like it starts with a vector command but has readable
    /// characters after the coordinates should NOT be skipped.
    /// </summary>
    [Fact]
    public void RemoveMarkup_TextStartingWithVectorCommand_NotEmpty()
    {
        // "morning" starts with 'm' but has readable text after
        var result = SubtitleFormatterService.RemoveMarkup("m 9:00 morning meeting");
        Assert.Equal("m 9:00 morning meeting", result);
    }

    [Fact]
    public void RemoveMarkup_CleanText_ReturnsText()
    {
        var result = SubtitleFormatterService.RemoveMarkup("This is clean dialogue");
        Assert.Equal("This is clean dialogue", result);
    }

    [Fact]
    public void RemoveMarkup_VectorCommandsWithTextAfter_ReturnsText()
    {
        // A line that contains vector art AND readable text should keep the text
        var input = "{\\p1}m 0 0 l 100 100{\\p0} Meeting";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal("Meeting", result);
    }

    [Fact]
    public void RemoveMarkup_DrawingModeWithMultiplePaths_StripsEntireBlock()
    {
        // Multiple {\pN} blocks in one line — all should be stripped
        var input = "{\\p1}m 0 0 0 100{\\p0} Title {\\p1}m 200 200 200 300{\\p0}";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal("Title", result);
    }

    // ===== Edge cases =====

    [Fact]
    public void RemoveMarkup_CaseInsensitiveDrawingTags_StripsCorrectly()
    {
        var input = "{\\P1}m 0 0{\\P0} text {\\p2}m 10 10{\\p2} more";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal("text more", result);
    }

    [Fact]
    public void RemoveMarkup_UnclosedDrawingTag_StripsVectorPrefix()
    {
        // Unclosed {\p1}: drawing-block stripper needs a paired \p and skips
        // this case. Once braces are removed the residue starts with a vector
        // prefix ("m 0 0 …"), which VectorPrefixPattern catches as drawing
        // data with trailing residue and drops.
        var input = "{\\p1}m 0 0 text without close";
        var result = SubtitleFormatterService.RemoveMarkup(input);
        Assert.Equal(string.Empty, result);
    }

    // ===== RTL BiDi marker wrapping =====

    [Theory]
    [InlineData("מה קרה?", "\u202Bמה קרה?\u202C")]
    [InlineData("הגענו לקיוטו!", "\u202Bהגענו לקיוטו!\u202C")]
    [InlineData("שלום, עולם.", "\u202Bשלום, עולם.\u202C")]
    [InlineData("كيف حالك؟", "\u202Bكيف حالك؟\u202C")]
    public void WrapRtlLine_PlainRtlText_WrapsWithRleAndPdf(string input, string expected)
    {
        Assert.Equal(expected, SubtitleFormatterService.WrapRtlLine(input));
    }

    [Theory]
    [InlineData("<i>מה קרה?</i>", "<i>\u202Bמה קרה?\u202C</i>")]
    [InlineData("<b><i>שלום!</i></b>", "<b><i>\u202Bשלום!\u202C</i></b>")]
    [InlineData("<font color=\"#fff\">מה?</font>", "<font color=\"#fff\">\u202Bמה?\u202C</font>")]
    [InlineData("{\\an8}מה קרה?", "{\\an8}\u202Bמה קרה?\u202C")]
    [InlineData("{\\i1}מה קרה?{\\i0}", "{\\i1}\u202Bמה קרה?\u202C{\\i0}")]
    public void WrapRtlLine_WithFormattingTags_PreservesOuterTags(string input, string expected)
    {
        Assert.Equal(expected, SubtitleFormatterService.WrapRtlLine(input));
    }

    [Theory]
    [InlineData("\u202Bמה קרה?\u202C")]
    [InlineData("<i>\u202Bמה קרה?\u202C</i>")]
    [InlineData("{\\an8}\u202Bמה קרה?\u202C")]
    public void WrapRtlLine_AlreadyWrapped_IsIdempotent(string input)
    {
        Assert.Equal(input, SubtitleFormatterService.WrapRtlLine(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<i></i>")]
    [InlineData("{\\an8}")]
    public void WrapRtlLine_EmptyOrTagOnly_ReturnsUnchanged(string input)
    {
        Assert.Equal(input, SubtitleFormatterService.WrapRtlLine(input));
    }

    [Fact]
    public void WrapRtlLine_MultiLineString_WrapsEachLineSeparately()
    {
        var input = "מה קרה?\nשום דבר!";
        var expected = "\u202Bמה קרה?\u202C\n\u202Bשום דבר!\u202C";
        Assert.Equal(expected, SubtitleFormatterService.WrapRtlLine(input));
    }

    [Theory]
    [InlineData("\u202Bמה קרה?\u202C", "מה קרה?")]
    [InlineData("<i>\u202Bמה קרה?\u202C</i>", "<i>מה קרה?</i>")]
    [InlineData("מה קרה?", "מה קרה?")]
    [InlineData("", "")]
    public void StripRtlMarkers_RemovesRleAndPdfMarkers(string input, string expected)
    {
        Assert.Equal(expected, SubtitleFormatterService.StripRtlMarkers(input));
    }

    [Fact]
    public async Task ApplyRtlMarkers_WrittenToSrt_ContainsMarkersAndPassesValidation()
    {
        var items = new List<SubtitleItem>
        {
            new()
            {
                Position = 1,
                StartTime = 1000,
                EndTime = 3000,
                TranslatedLines = ["מה קרה?", "<i>גברתי?</i>"]
            },
            new()
            {
                Position = 2,
                StartTime = 4000,
                EndTime = 6000,
                TranslatedLines = ["הגענו לקיוטו!"]
            }
        };

        SubtitleFormatterService.ApplyRtlMarkers(items);

        var tempFile = Path.Combine(Path.GetTempPath(), $"lingarr_rtl_test_{Guid.NewGuid()}.he.srt");
        try
        {
            var subtitleService = new SubtitleService(
                NullLogger<SubtitleService>.Instance,
                new LanguageCodeService());
            await subtitleService.WriteSubtitles(tempFile, items, stripSubtitleFormatting: false);

            var written = await File.ReadAllTextAsync(tempFile, Encoding.UTF8, TestContext.Current.CancellationToken);
            Assert.Contains("\u202Bמה קרה?\u202C", written);
            Assert.Contains("<i>\u202Bגברתי?\u202C</i>", written);
            Assert.Contains("\u202Bהגענו לקיוטו!\u202C", written);

            var isValid = subtitleService.ValidateSubtitle(tempFile, new SubtitleValidationOptions
            {
                MaxFileSizeBytes = 1024 * 1024,
                MaxSubtitleLength = 500,
                MinSubtitleLength = 1,
                MinDurationMs = 500,
                MaxDurationSecs = 10,
                StripSubtitleFormatting = false
            });
            Assert.True(isValid);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}