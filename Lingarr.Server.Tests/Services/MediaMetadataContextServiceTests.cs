using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Services;
using Lingarr.Server.Services.Translation.Base;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Lingarr.Server.Tests.Services;

public class MediaMetadataContextServiceTests
{
    private sealed class TestLanguageService : BaseLanguageService
    {
        public override string? ModelName => "test-model";

        public TestLanguageService()
            : base(
                new Mock<ISettingService>().Object,
                NullLogger.Instance,
                new LanguageCodeService())
        {
            _prompt = "Translate from {sourceLanguage} to {targetLanguage}.";
            _proofreadPrompt = "Proofread {sourceLanguage} to {targetLanguage}.";
            SetLanguageReplacements("en", "he", "false");
        }

        public Dictionary<string, string> ExposeReplacements() =>
            GetReplacements("test-model", "Hello", null, null);

        public Dictionary<string, string> ExposeBatchReplacements() =>
            GetBatchReplacements("test-model", "[]");

        public Dictionary<string, string> ExposeProofreadReplacements() =>
            GetProofreadReplacements("test-model", "Hello", "שלום");

        public override Task<string> TranslateAsync(
            string text,
            string sourceLanguage,
            string targetLanguage,
            List<string>? contextLinesBefore,
            List<string>? contextLinesAfter,
            CancellationToken cancellationToken) => Task.FromResult(text);
    }

    [Fact]
    public void FormatContext_IncludesTitleGenresSeriesAndEpisodeOverview()
    {
        var result = MediaMetadataContextService.FormatContext(
            "Chainsmoker Cat - S01E11 - We're in Kyoto, Nya",
            ["Anime", "Comedy"],
            "Yani is a chain-smoking catgirl living with her female roommates.",
            "The girls take a trip to Kyoto.");

        Assert.NotNull(result);
        Assert.Contains("Title: Chainsmoker Cat - S01E11 - We're in Kyoto, Nya", result);
        Assert.Contains("Genres: Anime, Comedy", result);
        Assert.Contains("Series overview: Yani is a chain-smoking catgirl living with her female roommates.", result);
        Assert.Contains("Episode overview: The girls take a trip to Kyoto.", result);
    }

    [Fact]
    public void FormatContext_ForMovie_UsesOverviewLabel()
    {
        var result = MediaMetadataContextService.FormatContext(
            "Spirited Away",
            ["Animation", "Fantasy"],
            "A young girl wanders into a world ruled by gods and spirits.",
            null,
            isMovie: true);

        Assert.NotNull(result);
        Assert.Contains("Title: Spirited Away", result);
        Assert.Contains("Overview: A young girl wanders into a world ruled by gods and spirits.", result);
        Assert.DoesNotContain("Series overview:", result);
    }

    [Fact]
    public void FormatContext_WhenAllEmpty_ReturnsNull()
    {
        var result = MediaMetadataContextService.FormatContext(null, [], "   ", null);
        Assert.Null(result);
    }

    [Fact]
    public void BaseLanguageService_AppendsMediaContext_ToSystemPromptInAllModes()
    {
        var svc = new TestLanguageService
        {
            MediaContext = "Media context:\nTitle: Chainsmoker Cat"
        };

        Assert.Contains("Media context:\nTitle: Chainsmoker Cat", svc.ExposeReplacements()["systemPrompt"]);
        Assert.Contains("Media context:\nTitle: Chainsmoker Cat", svc.ExposeBatchReplacements()["systemPrompt"]);
        Assert.Contains("Media context:\nTitle: Chainsmoker Cat", svc.ExposeProofreadReplacements()["systemPrompt"]);
    }

    [Fact]
    public void BaseLanguageService_LeavesSystemPromptUnchanged_WhenMediaContextIsNull()
    {
        var svc = new TestLanguageService { MediaContext = null };
        Assert.Equal("Translate from English to Hebrew.", svc.ExposeBatchReplacements()["systemPrompt"]);
    }
}
