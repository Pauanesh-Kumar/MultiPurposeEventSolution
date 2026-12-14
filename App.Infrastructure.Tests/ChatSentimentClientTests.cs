using System.Net;
using System.Text;
using App.Domain.Interfaces.Services;
using App.Infrastructure.ExternalServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace App.Infrastructure.Tests;

public sealed class ChatSentimentClientTests
{
    [Theory]
    [InlineData("{\"label\":\"Positive\"}", SentimentAnalysisStatus.Available)]
    [InlineData("{\"label\":\"Unknown\"}", SentimentAnalysisStatus.Unavailable)]
    public async Task ChatMode_UsesChatEndpointAndDoesNotInventConfidence(string body, SentimentAnalysisStatus expected)
    {
        var handler = new Handler(body);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiSentiment:BaseUrl"] = "http://localhost/", ["AiSentiment:Mode"] = "Chat",
            ["AiSentiment:MaxNewTextsPerRequest"] = "3"
        }).Build();
        var client = new AiSentimentClient(http, cache, config, NullLogger<AiSentimentClient>.Instance);
        var result = await client.AnalyzeAsync(["text"], default);
        Assert.Equal(expected, result.Status);
        Assert.Equal("/api/sentiment/chat", handler.Path);
        if (expected == SentimentAnalysisStatus.Available)
        {
            Assert.Equal("Positive", result.Results[0]?.Label);
            Assert.Null(result.Results[0]?.Confidence);
        }
        else Assert.Null(result.Results[0]);
    }

    [Fact]
    public async Task ChatMode_LimitsNewCallsAndUsesCacheOnNextRequest()
    {
        var handler = new Handler("{\"label\":\"Positive\"}");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiSentiment:BaseUrl"] = "http://localhost/", ["AiSentiment:Mode"] = "Chat",
            ["AiSentiment:MaxNewTextsPerRequest"] = "3"
        }).Build();
        var client = new AiSentimentClient(http, cache, config, NullLogger<AiSentimentClient>.Instance);
        var first = await client.AnalyzeAsync(["one", "two", "three", "four"], default);
        Assert.Equal(3, first.Results.Count(result => result is not null));
        Assert.Equal(3, handler.Calls);
        var second = await client.AnalyzeAsync(["one", "two", "three", "four"], default);
        Assert.Equal(4, second.Results.Count(result => result is not null));
        Assert.Equal(4, handler.Calls);
    }

    private sealed class Handler(string body) : HttpMessageHandler
    {
        public string? Path { get; private set; }
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Path = request.RequestUri?.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
