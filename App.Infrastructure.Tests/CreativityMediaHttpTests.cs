using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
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

namespace App.Infrastructure.Tests;

public sealed class CreativityMediaHttpTests
{
    private const string Secret = "test-only-key-at-least-32-bytes-long-12345";

    [Fact]
    public async Task UploadVisibilityAndByteRangeWorkThroughHttpPipeline()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Creativities (Id INTEGER PRIMARY KEY, AuthorId INTEGER NOT NULL, Status INTEGER NOT NULL); CREATE TABLE CreativityMedia (CreativityId INTEGER PRIMARY KEY, FileName TEXT NOT NULL, ContentType TEXT NOT NULL, Content BLOB NOT NULL); INSERT INTO Creativities VALUES (10, 1, 1);";
            await command.ExecuteNonQueryAsync();
        }
        using var factory = new Factory(connection);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        byte[] image = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2];
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(image), "file", "art.png");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(1));
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync("/api/Creativity/10/media", form)).StatusCode);
        var metadata = await client.GetStringAsync("/api/Creativity/10/media");
        Assert.Contains("art.png", metadata);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(2));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/Creativity/10/media/content")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/Creativity/10/media")).StatusCode);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE Creativities SET Status = 0 WHERE Id = 10";
            await command.ExecuteNonQueryAsync();
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Creativity/10/media/content");
        request.Headers.Range = new RangeHeaderValue(0, 3);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(image.Take(4), await response.Content.ReadAsByteArrayAsync());
    }

    private static string Token(int id)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256);
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("test-issuer", "test-audience", [new Claim("UserId", id.ToString())], expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: credentials));
    }

    private sealed class Factory(SqliteConnection connection) : WebApplicationFactory<App.API.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = Secret, ["Jwt:Issuer"] = "test-issuer", ["Jwt:Audience"] = "test-audience",
                ["ConnectionStrings:DatabaseConnection"] = "unused"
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
            });
        }
    }
}
