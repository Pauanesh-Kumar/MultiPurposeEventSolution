using System.Text.Json;
using App.API.Controllers;
using App.Infrastructure.Data.Entities;
using App.Infrastructure.Recommendations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace App.Infrastructure.Tests;

public sealed class CreativityRecommendationsControllerTests
{
    [Fact]
    public void ExposesCurrentAndLegacyRoutes()
    {
        var routes = typeof(CreativityRecommendationsController).GetCustomAttributes(typeof(RouteAttribute), false)
            .Cast<RouteAttribute>().Select(route => route.Template).ToArray();
        Assert.Contains("api/creativity-recommendations", routes);
        Assert.Contains("api/poetry-recommendations", routes);
    }

    [Fact]
    public async Task RecommendsOnlyUnseenPublicPoetryAndUsesBrowserReactions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var visitor = Guid.Parse("f137a275-51fe-42a9-9f4e-e55e64ca7eb0");
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                CREATE TABLE Users (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
                CREATE TABLE Creativities (Id INTEGER PRIMARY KEY, AuthorId INTEGER, Type TEXT, Title TEXT, Category TEXT, Content TEXT, Status INTEGER, CreatedAt INTEGER, UpdatedAt INTEGER);
                CREATE TABLE CreativityLikes (CreativityId INTEGER, VisitorId TEXT, Reaction TEXT);
                INSERT INTO Users VALUES (1, 'Writer');
                INSERT INTO Creativities VALUES
                    (1, 1, 'Poetry', 'rain river', 'nature', 'rain river', 0, 638000000000000001, 638000000000000001),
                    (2, 1, 'Poetry', 'river rain', 'nature', 'river rain', 0, 638000000000000002, 638000000000000002),
                    (3, 1, 'Poetry', 'city train', 'travel', 'city train', 0, 638000000000000003, 638000000000000003),
                    (4, 1, 'Poetry', 'private river', 'nature', 'river rain', 1, 638000000000000004, 638000000000000004),
                    (5, 1, 'Story', 'story rain', 'nature', 'river rain', 0, 638000000000000005, 638000000000000005);
                INSERT INTO CreativityLikes VALUES (1, '{visitor.ToString().ToUpperInvariant()}', 'Love');
                """;
            await command.ExecuteNonQueryAsync();
        }
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(connection).Options;
        await using var db = new TestContext(options);
        var model = new CreativityRecommendationModel();
        model.Train([new(1, "rain river", "nature", null, "rain river"), new(2, "river rain", "nature", null, "river rain"), new(3, "city train", "travel", null, "city train")]);
        var controller = new CreativityRecommendationsController(new CreativityRecommendations(db, model));
        var result = Assert.IsType<OkObjectResult>(await controller.Get(visitor));
        var body = JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal("similar", body.GetProperty("mode").GetString());
        var ids = body.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("Id").GetInt32()).ToArray();
        Assert.Equal(new[] { 2, 3 }, ids);

        var cold = Assert.IsType<OkObjectResult>(await controller.Get(Guid.NewGuid()));
        var coldBody = JsonSerializer.SerializeToElement(cold.Value);
        Assert.Equal("recent", coldBody.GetProperty("mode").GetString());
        Assert.Equal(new[] { 3, 2, 1 }, coldBody.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("Id").GetInt32()).ToArray());
        Assert.IsType<BadRequestResult>(await controller.Get(Guid.Empty));
    }

    private sealed class TestContext(DbContextOptions<ApplicationDBContext> options) : ApplicationDBContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        {
            builder.Properties<DateTimeOffset>().HaveConversion<TimeConverter>();
            base.ConfigureConventions(builder);
        }
    }

    private sealed class TimeConverter() : ValueConverter<DateTimeOffset, long>(x => x.Ticks, x => new DateTimeOffset(x, TimeSpan.Zero));
}
