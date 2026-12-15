using System.Net;
using System.Text;
using App.API.Controllers;
using App.Application.Services;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.ExternalServices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class PublicQuestionsTests
{
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Answer_RechecksEverySuppliedSource(bool removed, bool changed)
    {
        var item = new PublicCreativityAiItem(7, "Rain", "Poetry", null, "rain poem");
        var source = new Mock<IPublicCreativityAiSource>();
        source.Setup(s => s.GetRecentAsync(It.IsAny<CancellationToken>())).ReturnsAsync([item]);
        source.Setup(s => s.GetByIdsAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(removed ? [] : [changed ? item with { Content = "changed" } : item]);
        var handler = new Handler(async request =>
        {
            var body = await request.Content!.ReadAsStringAsync();
            Assert.Contains("rain poem", body);
            Assert.Equal("test-key", request.Headers.GetValues("X-Api-Key").Single());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"answer\":\"A poem [7]\",\"sourceIds\":[7]}", Encoding.UTF8, "application/json") };
        });
        var controller = Create(source.Object, handler);
        var result = await controller.Ask(new PublicQuestionRequest { Question = "rain" }, default);
        if (removed || changed) Assert.Equal(409, Assert.IsType<ObjectResult>(result).StatusCode);
        else Assert.IsType<OkObjectResult>(result);
        source.Verify(s => s.GetByIdsAsync(It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { 7 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NoMatchingPublicSource_SendsEmptyContext()
    {
        var source = new Mock<IPublicCreativityAiSource>();
        source.Setup(s => s.GetRecentAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        source.Setup(s => s.GetByIdsAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var handler = new Handler(async request =>
        {
            var body = await request.Content!.ReadAsStringAsync();
            Assert.Contains("\"sources\":[]", body);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"answer\":\"General answer\",\"sourceIds\":[]}", Encoding.UTF8, "application/json") };
        });
        Assert.IsType<OkObjectResult>(await Create(source.Object, handler).Ask(new PublicQuestionRequest { Question = "moon" }, default));
    }

    [Fact]
    public async Task Answer_RejectsInventedSourceIds()
    {
        var source = new Mock<IPublicCreativityAiSource>();
        source.Setup(s => s.GetRecentAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        source.Setup(s => s.GetByIdsAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"answer\":\"Invented source [7]\",\"sourceIds\":[]}", Encoding.UTF8, "application/json")
        }));
        var result = await Create(source.Object, handler).Ask(new PublicQuestionRequest { Question = "rain" }, default);
        Assert.Equal(502, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    private static PublicQuestionsController Create(IPublicCreativityAiSource source, Handler handler)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("writing-ai")).Returns(new HttpClient(handler));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiWriting:BaseUrl"] = "https://ai.example", ["AiWriting:ApiKey"] = "test-key"
        }).Build();
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns("Production");
        var client = new WritingAiClient(factory.Object, config, environment.Object, NullLogger<WritingAiClient>.Instance);
        return new PublicQuestionsController(new PublicQuestionService(source, client, NullLogger<PublicQuestionService>.Instance));
    }
}
