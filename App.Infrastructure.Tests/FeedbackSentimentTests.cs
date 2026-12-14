using System.Net;
using System.Text;
using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;
using App.Domain.UseCases.Creativity;
using App.Infrastructure.ExternalServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class FeedbackSentimentTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static (AiSentimentClient, StubHandler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond, string? baseUrl = "http://ai.test")
    {
        var handler = new StubHandler(respond);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AiSentiment:BaseUrl"] = baseUrl }).Build();
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://ai.test/") };
        return (new AiSentimentClient(http, new MemoryCache(new MemoryCacheOptions()), config, NullLogger<AiSentimentClient>.Instance), handler);
    }

    [Fact]
    public async Task Analyze_MapsLabelsAndCachesByText()
    {
        var (client, handler) = Create(_ => Json("{\"label\":\"positive\",\"confidence\":0.9}"));

        var first = await client.AnalyzeAsync(["great", "great"], default);
        var second = await client.AnalyzeAsync(["great"], default);

        Assert.Equal(SentimentAnalysisStatus.Available, first.Status);
        Assert.All(first.Results, r => Assert.Equal("Positive", r!.Label));
        Assert.Equal("Positive", second.Results[0]!.Label);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, SentimentAnalysisStatus.ModelNotTrained)]
    [InlineData(HttpStatusCode.TooManyRequests, SentimentAnalysisStatus.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, SentimentAnalysisStatus.Unavailable)]
    public async Task Analyze_MapsFailureStatusAndStopsCalling(HttpStatusCode code, SentimentAnalysisStatus expected)
    {
        var (client, handler) = Create(_ => Json("{}", code));

        var result = await client.AnalyzeAsync(["a", "b", "c"], default);

        Assert.Equal(expected, result.Status);
        Assert.All(result.Results, r => Assert.Null(r));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Analyze_WithoutBaseUrl_IsNotConfigured()
    {
        var (client, handler) = Create(_ => Json("{}"), baseUrl: null);

        var result = await client.AnalyzeAsync(["a"], default);

        Assert.Equal(SentimentAnalysisStatus.NotConfigured, result.Status);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"label\":\"Unknown\",\"confidence\":0.9}")]
    [InlineData("{\"label\":\"Positive\"}")]
    public async Task Analyze_InvalidResponse_IsUnavailableAndNotCached(string response)
    {
        var (client, handler) = Create(_ => Json(response));

        var first = await client.AnalyzeAsync(["a", "b"], default);
        var second = await client.AnalyzeAsync(["a"], default);

        Assert.Equal(SentimentAnalysisStatus.Unavailable, first.Status);
        Assert.All(first.Results, Assert.Null);
        Assert.Equal(SentimentAnalysisStatus.Unavailable, second.Status);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Analyze_InvalidBaseAddress_IsUnavailableWithoutSending()
    {
        var handler = new StubHandler(_ => Json("{}"));
        using var http = new HttpClient(handler);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["AiSentiment:BaseUrl"] = "not-a-url" }).Build();
        var client = new AiSentimentClient(http, new MemoryCache(new MemoryCacheOptions()), config, NullLogger<AiSentimentClient>.Instance);

        var result = await client.AnalyzeAsync(["a"], default);

        Assert.Equal(SentimentAnalysisStatus.Unavailable, result.Status);
        Assert.Null(result.Results[0]);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Analyze_LimitsNewCallsPerRequest()
    {
        var (client, handler) = Create(_ => Json("{\"label\":\"Neutral\",\"confidence\":0.5}"));
        var texts = Enumerable.Range(0, 40).Select(i => $"text {i}").ToArray();

        var result = await client.AnalyzeAsync(texts, default);

        Assert.Equal(AiSentimentClient.MaxNewTextsPerRequest, handler.Calls);
        Assert.Equal(AiSentimentClient.MaxNewTextsPerRequest, result.Results.Count(r => r is not null));
    }

    [Fact]
    public async Task UseCase_BuildsReactionAndAiSummary()
    {
        var repo = new Mock<ICreativityFeedbackRepository>();
        repo.Setup(r => r.GetForAuthorAsync(5, 7, It.IsAny<CancellationToken>())).ReturnsAsync(new CreativityFeedbackData(
            5, "T",
            new Dictionary<string, int> { ["Like"] = 3, ["Love"] = 2, ["Angry"] = 1 },
            [new FeedbackComment(1, null, "a", "good", DateTimeOffset.UtcNow), new FeedbackComment(2, null, "b", "bad", DateTimeOffset.UtcNow), new FeedbackComment(3, 1, "c", "ok", DateTimeOffset.UtcNow)]));
        var analyzer = new Mock<IFeedbackSentimentAnalyzer>();
        analyzer.Setup(a => a.AnalyzeAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SentimentAnalysis(SentimentAnalysisStatus.Available,
                [new SentimentResult("Positive", .9), new SentimentResult("Negative", .8), null]));

        var summary = await new GetCreativityFeedbackSummaryUseCase(repo.Object, analyzer.Object).ExecuteAsync(5, 7);

        Assert.NotNull(summary);
        Assert.Equal(6, summary!.TotalReactions);
        Assert.Equal(5, summary.PositiveReactions);
        Assert.Equal("Positive", summary.ReactionSentiment);
        Assert.Equal(1, summary.PendingComments);
        Assert.Equal(1, summary.AiSentimentCounts["Negative"]);
        Assert.Equal("Positive", summary.AiOverallSentiment);
    }

    [Fact]
    public async Task UseCase_ReturnsNullForForeignCreativity_WithoutCallingAi()
    {
        var repo = new Mock<ICreativityFeedbackRepository>();
        repo.Setup(r => r.GetForAuthorAsync(5, 8, It.IsAny<CancellationToken>())).ReturnsAsync((CreativityFeedbackData?)null);
        var analyzer = new Mock<IFeedbackSentimentAnalyzer>(MockBehavior.Strict);

        Assert.Null(await new GetCreativityFeedbackSummaryUseCase(repo.Object, analyzer.Object).ExecuteAsync(5, 8));
    }
}
