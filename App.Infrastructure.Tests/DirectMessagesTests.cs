using System.Security.Claims;
using System.Text.Json;
using App.API.Controllers;
using App.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Tests;

public sealed class DirectMessagesTests
{
    [Fact]
    public async Task Conversations_AreIsolated_AndDeletionIsPerParticipant()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDBContext(options);
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE Users (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT NOT NULL, Password TEXT NOT NULL, PhoneNumber TEXT NOT NULL, EmailConfirmed INTEGER NOT NULL, CreatedDate TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE DirectMessages (Id INTEGER PRIMARY KEY AUTOINCREMENT, SenderId INTEGER NOT NULL, RecipientId INTEGER NOT NULL, Content TEXT NOT NULL, CreatedAt TEXT NOT NULL, DeletedBySender INTEGER NOT NULL, DeletedByRecipient INTEGER NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Users VALUES (1,'Alice','a','p','1',1,'2026-01-01'), (2,'Bob','b','p','2',1,'2026-01-01'), (3,'Eve','c','p','3',1,'2026-01-01')");
        var alice = Controller(db, 1);
        var bob = Controller(db, 2);
        var eve = Controller(db, 3);

        Assert.IsType<OkObjectResult>(await alice.Send(2, new DirectMessageRequest { Content = " hello " }, default));
        Assert.IsType<OkObjectResult>(await bob.Send(1, new DirectMessageRequest { Content = "reply" }, default));
        Assert.Equal(new[] { "hello", "reply" }, Contents(await bob.GetMessages(1, null, default)));
        Assert.Empty(Contents(await eve.GetMessages(1, null, default)));
        Assert.Single(Items(await alice.Conversations(default)));

        Assert.IsType<OkObjectResult>(await alice.DeleteConversation(2, default));
        Assert.Empty(Contents(await alice.GetMessages(2, null, default)));
        Assert.Equal(new[] { "hello", "reply" }, Contents(await bob.GetMessages(1, null, default)));
        Assert.Empty(Items(await alice.Conversations(default)));
        Assert.Single(Items(await bob.Conversations(default)));

        await bob.Send(1, new DirectMessageRequest { Content = "new" }, default);
        Assert.Equal(new[] { "new" }, Contents(await alice.GetMessages(2, null, default)));
        await bob.DeleteConversation(1, default);
        Assert.Empty(Contents(await bob.GetMessages(1, null, default)));
        Assert.Equal(new[] { "new" }, Contents(await alice.GetMessages(2, null, default)));
        Assert.Equal(1, await db.DirectMessages.CountAsync());
    }

    [Fact]
    public async Task History_PaginatesWithoutExposingOtherParticipants()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDBContext(options);
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE DirectMessages (Id INTEGER PRIMARY KEY AUTOINCREMENT, SenderId INTEGER NOT NULL, RecipientId INTEGER NOT NULL, Content TEXT NOT NULL, CreatedAt TEXT NOT NULL, DeletedBySender INTEGER NOT NULL, DeletedByRecipient INTEGER NOT NULL)");
        db.DirectMessages.AddRange(Enumerable.Range(1, 55).Select(i => new DirectMessage
        {
            SenderId = 1, RecipientId = 2, Content = $"message {i}", CreatedAt = DateTimeOffset.UtcNow
        }));
        db.DirectMessages.Add(new DirectMessage { SenderId = 3, RecipientId = 2, Content = "other", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var controller = Controller(db, 2);
        var recent = Items(await controller.GetMessages(1, null, default));
        Assert.Equal(50, recent.Length);
        Assert.Equal("message 6", recent[0].GetProperty("Content").GetString());
        Assert.Equal("message 55", recent[^1].GetProperty("Content").GetString());
        var older = Contents(await controller.GetMessages(1, recent[0].GetProperty("Id").GetInt64(), default));
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"message {i}"), older);
    }

    [Fact]
    public async Task RequiresIdentity_AndLimitsUserSearch()
    {
        Assert.NotEmpty(typeof(DirectMessagesController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite("Data Source=:memory:").Options;
        await using var db = new ApplicationDBContext(options);
        var controller = new DirectMessagesController(db) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        Assert.IsType<UnauthorizedResult>(await controller.SearchUsers("ab", default));
        Assert.IsType<UnauthorizedResult>(await controller.GetMessages(2, null, default));
        Assert.IsType<BadRequestObjectResult>(await Controller(db, 1).SearchUsers("a", default));
        Assert.IsType<BadRequestResult>(await Controller(db, 1).Send(1, new DirectMessageRequest { Content = "x" }, default));
    }

    private static DirectMessagesController Controller(ApplicationDBContext db, int id) => new(db)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("UserId", id.ToString())], "test")) }
        }
    };

    private static JsonElement[] Items(IActionResult result)
    {
        var value = Assert.IsType<OkObjectResult>(result).Value;
        return JsonSerializer.SerializeToElement(value).EnumerateArray().ToArray();
    }
    private static string[] Contents(IActionResult result) => Items(result).Select(item => item.GetProperty("Content").GetString()!).ToArray();
}
