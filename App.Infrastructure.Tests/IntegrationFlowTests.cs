using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class IntegrationFlowTests
{
    private const string Secret = "test-only-key-at-least-32-bytes-long-12345";

    [Fact]
    public async Task HttpPipeline_QuestionsWritingAndPrivateChatWorkTogether()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Users (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT NOT NULL, Password TEXT NOT NULL, PhoneNumber TEXT NOT NULL, EmailConfirmed INTEGER NOT NULL, CreatedDate TEXT NOT NULL); CREATE TABLE DirectMessages (Id INTEGER PRIMARY KEY AUTOINCREMENT, SenderId INTEGER NOT NULL, RecipientId INTEGER NOT NULL, Content TEXT NOT NULL, CreatedAt TEXT NOT NULL, DeletedBySender INTEGER NOT NULL, DeletedByRecipient INTEGER NOT NULL); INSERT INTO Users VALUES (1,'Alice','a','p','1',1,'2026-01-01'), (2,'Bob','b','p','2',1,'2026-01-01'), (3,'Eve','c','p','3',1,'2026-01-01');";
            await command.ExecuteNonQueryAsync();
        }
        var source = new TestSource();
        using var factory = new TestFactory(connection, source);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var question = await client.PostAsJsonAsync("/api/public-questions", new { question = "rain" });
        Assert.Equal(HttpStatusCode.OK, question.StatusCode);
        using (var body = JsonDocument.Parse(await question.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Rain [7]", body.RootElement.GetProperty("Data").GetProperty("answer").GetString());
            Assert.Equal(7, body.RootElement.GetProperty("Data").GetProperty("sources")[0].GetProperty("id").GetInt32());
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/direct-messages/conversations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/writing-assistant/review", new { text = "draft" })).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(1));
        var writing = await client.PostAsJsonAsync("/api/writing-assistant/review", new { text = "draft" });
        Assert.True(writing.StatusCode == HttpStatusCode.OK, $"Status {writing.StatusCode}, auth {writing.Headers.WwwAuthenticate}, body {await writing.Content.ReadAsStringAsync()}");
        Assert.Contains("Improve the draft", await writing.Content.ReadAsStringAsync());
        var sent = await client.PostAsJsonAsync("/api/direct-messages/conversations/2", new { content = "hello Bob" });
        Assert.True(sent.StatusCode == HttpStatusCode.OK, $"Status {sent.StatusCode}, body {await sent.Content.ReadAsStringAsync()}");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(3));
        var outsider = await client.GetAsync("/api/direct-messages/conversations/1");
        Assert.DoesNotContain("hello Bob", await outsider.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(2));
        Assert.Contains("hello Bob", await (await client.GetAsync("/api/direct-messages/conversations/1")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/direct-messages/conversations/1")).StatusCode);
        Assert.DoesNotContain("hello Bob", await (await client.GetAsync("/api/direct-messages/conversations/1")).Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(1));
        Assert.Contains("hello Bob", await (await client.GetAsync("/api/direct-messages/conversations/2")).Content.ReadAsStringAsync());

        source.Visible = false;
        client.DefaultRequestHeaders.Authorization = null;
        question = await client.PostAsJsonAsync("/api/public-questions", new { question = "rain" });
        using var hidden = JsonDocument.Parse(await question.Content.ReadAsStringAsync());
        Assert.Empty(hidden.RootElement.GetProperty("Data").GetProperty("sources").EnumerateArray());
    }

    private static string Token(int id)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken("test-issuer", "test-audience", [new Claim("UserId", id.ToString())], expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class TestSource : IPublicCreativityAiSource
    {
        private readonly PublicCreativityAiItem item = new(7, "Rain", "Poetry", null, "rain poem");
        public bool Visible { get; set; } = true;
        public Task<IReadOnlyList<PublicCreativityAiItem>> GetRecentAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PublicCreativityAiItem>>(Visible ? [item] : []);
        public Task<IReadOnlyList<PublicCreativityAiItem>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PublicCreativityAiItem>>(Visible && ids.Contains(item.Id) ? [item] : []);
    }

    private sealed class FakeAiHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("service-key", request.Headers.GetValues("X-Api-Key").Single());
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var json = request.RequestUri!.AbsolutePath.EndsWith("/review") ? "{\"suggestion\":\"Improve the draft\"}"
                : body.Contains("\"sources\":[]") ? "{\"answer\":\"General answer\",\"sourceIds\":[]}" : "{\"answer\":\"Rain [7]\",\"sourceIds\":[7]}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class TestFactory(SqliteConnection connection, IPublicCreativityAiSource source) : WebApplicationFactory<App.API.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = Secret, ["Jwt:Issuer"] = "test-issuer", ["Jwt:Audience"] = "test-audience",
                ["ConnectionStrings:DatabaseConnection"] = "unused", ["AiWriting:BaseUrl"] = "https://ai.example", ["AiWriting:ApiKey"] = "service-key"
            }));
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret));
                    options.TokenValidationParameters.ValidIssuer = "test-issuer";
                    options.TokenValidationParameters.ValidAudience = "test-audience";
                });
                services.RemoveAll<DbContextOptions<ApplicationDBContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDBContext>>();
                services.RemoveAll<ApplicationDBContext>();
                services.AddDbContext<ApplicationDBContext>(options => options.UseSqlite(connection));
                services.RemoveAll<IPublicCreativityAiSource>();
                services.AddSingleton(source);
                var clients = new Mock<IHttpClientFactory>();
                clients.Setup(factory => factory.CreateClient("writing-ai")).Returns(new HttpClient(new FakeAiHandler()));
                services.RemoveAll<IHttpClientFactory>();
                services.AddSingleton(clients.Object);
            });
        }
    }
}
