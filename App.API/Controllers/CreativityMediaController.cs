using System.Security.Claims;
using App.API.Middlewares;
using App.Domain.Entities;
using App.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace App.API.Controllers;

[ApiController]
[EnableCors("FrontendOnly")]
[Route("api/Creativity/{id:int}/media")]
public sealed class CreativityMediaController(ApplicationDBContext db) : ControllerBase
{
    public const int MaxFileSize = 25 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> Metadata(int id, CancellationToken ct)
    {
        var userId = CurrentUserId();
        var result = await db.Creativities.AsNoTracking()
            .Where(x => x.Id == id && (x.Status == (int)CreativityStatus.Public || x.AuthorId == userId))
            .Select(x => new { Media = db.Set<CreativityMedia>().Where(m => m.CreativityId == x.Id)
                .Select(m => new { m.FileName, m.ContentType }).SingleOrDefault() })
            .SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("content")]
    [SkipResponseEnvelope]
    public async Task<IActionResult> Content(int id, CancellationToken ct)
    {
        var userId = CurrentUserId();
        var media = await (from m in db.Set<CreativityMedia>().AsNoTracking()
                           join c in db.Creativities.AsNoTracking() on m.CreativityId equals c.Id
                           where c.Id == id && (c.Status == (int)CreativityStatus.Public || c.AuthorId == userId)
                           select m).SingleOrDefaultAsync(ct);
        if (media is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        Response.Headers.CacheControl = "private, no-store";
        if (media.ContentType is "application/pdf" or "application/vnd.openxmlformats-officedocument.wordprocessingml.document")
            return File(media.Content, media.ContentType, media.FileName, enableRangeProcessing: true);
        return File(media.Content, media.ContentType, enableRangeProcessing: true);
    }

    [Authorize]
    [HttpPut]
    [RequestSizeLimit(MaxFileSize + 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, IFormFile file, CancellationToken ct)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (!await db.Creativities.AnyAsync(x => x.Id == id && x.AuthorId == userId, ct)) return NotFound();
        if (file is null || file.Length <= 0 || file.Length > MaxFileSize)
            return BadRequest("Choose a non-empty file of at most 25 MB.");
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200) return BadRequest("Invalid file name.");
        await using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        if (bytes.Length != file.Length || !TryContentType(name, bytes, out var type))
            return BadRequest("Unsupported file or file contents do not match its type.");
        var media = await db.Set<CreativityMedia>().SingleOrDefaultAsync(x => x.CreativityId == id, ct);
        if (media is null)
        {
            media = new CreativityMedia { CreativityId = id };
            db.Set<CreativityMedia>().Add(media);
        }
        media.FileName = name;
        media.ContentType = type;
        media.Content = bytes;
        await db.SaveChangesAsync(ct);
        return Ok(new { media.FileName, media.ContentType });
    }

    [Authorize]
    [HttpDelete]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (!await db.Creativities.AnyAsync(x => x.Id == id && x.AuthorId == userId, ct)) return NotFound();
        var media = await db.Set<CreativityMedia>().SingleOrDefaultAsync(x => x.CreativityId == id, ct);
        if (media is not null) { db.Remove(media); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    private int? CurrentUserId() => int.TryParse(User.FindFirstValue("UserId"), out var id) ? id : null;

    private static bool TryContentType(string name, byte[] bytes, out string type)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        var data = bytes.AsSpan();
        type = ext switch
        {
            ".jpg" or ".jpeg" when data.StartsWith(new byte[] { 0xff, 0xd8, 0xff }) => "image/jpeg",
            ".png" when data.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }) => "image/png",
            ".webp" when data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8) => "image/webp",
            ".mp4" when data.Length >= 12 && data.Slice(4, 4).SequenceEqual("ftyp"u8) => "video/mp4",
            ".webm" when data.StartsWith(new byte[] { 0x1a, 0x45, 0xdf, 0xa3 }) => "video/webm",
            ".pdf" when data.StartsWith("%PDF-"u8) => "application/pdf",
            ".docx" when data.StartsWith(new byte[] { 0x50, 0x4b, 0x03, 0x04 }) => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => string.Empty
        };
        return type.Length > 0;
    }
}
