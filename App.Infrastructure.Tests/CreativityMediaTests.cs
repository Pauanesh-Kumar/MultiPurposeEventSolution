using System.Security.Claims;
using App.API.Controllers;
using App.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Tests;

public sealed class CreativityMediaTests
{
    [Fact]
    public async Task OwnerCanUploadAndPrivateFileIsNotAvailableToOthers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Creativities (Id INTEGER PRIMARY KEY, AuthorId INTEGER NOT NULL, Status INTEGER NOT NULL); CREATE TABLE CreativityMedia (CreativityId INTEGER PRIMARY KEY, FileName TEXT NOT NULL, ContentType TEXT NOT NULL, Content BLOB NOT NULL); INSERT INTO Creativities VALUES (10, 1, 1);";
            await command.ExecuteNonQueryAsync();
        }
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDBContext(options);
        var owner = Controller(db, 1);
        byte[] image = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2];
        using var stream = new MemoryStream(image);
        var file = new FormFile(stream, 0, image.Length, "file", "art.png");
        Assert.IsType<OkObjectResult>(await owner.Upload(10, file, default));
        var result = Assert.IsType<FileContentResult>(await owner.Content(10, default));
        Assert.Equal(image, result.FileContents);
        Assert.Equal("image/png", result.ContentType);
        Assert.True(result.EnableRangeProcessing);
        Assert.IsType<NotFoundResult>(await Controller(db, 2).Content(10, default));
        Assert.IsType<NotFoundResult>(await Controller(db, null).Metadata(10, default));
        Assert.IsType<NotFoundResult>(await Controller(db, 2).Delete(10, default));
        await db.Database.ExecuteSqlRawAsync("UPDATE Creativities SET Status = 0 WHERE Id = 10");
        Assert.IsType<FileContentResult>(await Controller(db, null).Content(10, default));
        Assert.IsType<NoContentResult>(await owner.Delete(10, default));
        Assert.IsType<NotFoundResult>(await owner.Content(10, default));
    }

    [Fact]
    public async Task RejectsMismatchedFileAndUnauthorizedUpload()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Creativities (Id INTEGER PRIMARY KEY, AuthorId INTEGER NOT NULL, Status INTEGER NOT NULL); INSERT INTO Creativities VALUES (10, 1, 0);";
            await command.ExecuteNonQueryAsync();
        }
        await using var db = new ApplicationDBContext(new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(connection).Options);
        using var stream = new MemoryStream([1, 2, 3]);
        var file = new FormFile(stream, 0, 3, "file", "not-image.png");
        Assert.IsType<NotFoundResult>(await Controller(db, 2).Upload(10, file, default));
        Assert.IsType<BadRequestObjectResult>(await Controller(db, 1).Upload(10, file, default));
        Assert.IsType<UnauthorizedResult>(await Controller(db, null).Upload(10, file, default));
    }

    private static CreativityMediaController Controller(ApplicationDBContext db, int? id)
    {
        var context = new DefaultHttpContext();
        if (id.HasValue) context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("UserId", id.Value.ToString())], "test"));
        return new CreativityMediaController(db) { ControllerContext = new ControllerContext { HttpContext = context } };
    }
}
