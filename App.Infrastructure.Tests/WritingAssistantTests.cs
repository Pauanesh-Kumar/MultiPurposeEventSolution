using System.Net;
using System.Text;
using App.API.Controllers;
using App.Infrastructure.ExternalServices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class WritingAssistantTests
{
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send, Action<CancellationToken>? checkCancellation = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            checkCancellation?.Invoke(cancellationToken);
            return send(request);
        }
    }

    private static WritingAssistantController Create(Handler handler, string url = "https://ai.example", string key = "test-key", string environment = "Production")
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("writing-ai")).Returns(new HttpClient(handler));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiWriting:BaseUrl"] = url,
            ["AiWriting:ApiKey"] = key
        }).Build();
        var host = new Mock<IWebHostEnvironment>();
        host.SetupGet(h => h.EnvironmentName).Returns(environment);
        var client = new WritingAiClient(factory.Object, config, host.Object, NullLogger<WritingAiClient>.Instance);
        return new WritingAssistantController(client, NullLogger<WritingAssistantController>.Instance);
    }

    [Fact]
    public async Task Review_ForwardsTextAndKeyAndReturnsOnlySuggestion()
    {
        var handler = new Handler(async request =>
        {
            Assert.Equal("https://ai.example/api/writing/review", request.RequestUri?.ToString());
            Assert.Equal("test-key", request.Headers.GetValues("X-Api-Key").Single());
            Assert.Contains("draft", await request.Content!.ReadAsStringAsync());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"suggestion\":\"Improve this sentence.\"}", Encoding.UTF8, "application/json") };
        });
        var result = await Create(handler).Review(new WritingReviewRequest { Text = "draft" }, default);
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Improve this sentence.", Assert.IsType<WritingReviewResponse>(ok.Value).Suggestion);
    }

    [Theory]
    [InlineData("http://ai.example", "test-key")]
    [InlineData("https://ai.example", "")]
    [InlineData("not-a-url", "test-key")]
    public async Task Review_FailsClosedForInvalidConfiguration(string url, string key)
    {
        var handler = new Handler(_ => throw new InvalidOperationException("Should not call AI"));
        var result = await Create(handler, url, key).Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.Equal(503, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, 429)]
    [InlineData(HttpStatusCode.Unauthorized, 503)]
    [InlineData(HttpStatusCode.InternalServerError, 503)]
    public async Task Review_ReportsUpstreamFailures(HttpStatusCode upstream, int expected)
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(upstream)));
        var result = await Create(handler).Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.Equal(expected, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Review_RejectsInvalidResponse()
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        }));
        var result = await Create(handler).Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.Equal(502, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Review_ReportsMalformedJsonAsUnavailable()
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{", Encoding.UTF8, "application/json")
        }));
        var result = await Create(handler).Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.Equal(503, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Review_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var handler = new Handler(_ => throw new InvalidOperationException("Should not call AI"), token => token.ThrowIfCancellationRequested());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(handler).Review(new WritingReviewRequest { Text = "draft" }, cancellation.Token));
    }

    [Fact]
    public async Task Review_AllowsLoopbackHttpOnlyInDevelopment()
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"suggestion\":\"Suggestion\"}", Encoding.UTF8, "application/json")
        }));
        var result = await Create(handler, "http://localhost:5000", environment: "Development").Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.IsType<OkObjectResult>(result);
        var denied = await Create(handler, "http://localhost:5000").Review(new WritingReviewRequest { Text = "draft" }, default);
        Assert.Equal(503, Assert.IsType<ObjectResult>(denied).StatusCode);
    }
}
