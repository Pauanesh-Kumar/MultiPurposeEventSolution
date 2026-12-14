using App.Domain.Entities;
using App.Infrastructure.Data.Entities;
using App.Infrastructure.Recommendations;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace App.API.Controllers;

[ApiController]
[EnableCors("FrontendOnly")]
[Route("api/poetry-recommendations")]
[EnableRateLimiting("public-interactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PoetryRecommendationsController(ApplicationDBContext db, PoetryRecommendationModel model) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid visitorId, [FromQuery] int count = 6, CancellationToken ct = default)
    {
        if (visitorId == Guid.Empty || count is < 1 or > 20) return BadRequest();
        var candidates = await db.Creativities.AsNoTracking()
            .Where(x => x.Status == (int)CreativityStatus.Public && x.Type == "Poetry")
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id).Take(1000)
            .Select(x => new PoetryRecommendationItem(x.Id, x.Title, x.Author.Name, x.Category, x.CreatedAt))
            .ToListAsync(ct);
        var reactions = await db.Set<CreativityLike>().AsNoTracking()
            .Where(x => x.VisitorId == visitorId && x.Creativity.Status == (int)CreativityStatus.Public && x.Creativity.Type == "Poetry")
            .Select(x => new { x.CreativityId, x.Reaction }).ToListAsync(ct);
        var seen = reactions.Select(x => x.CreativityId).ToHashSet();
        var positive = reactions.Where(x => x.Reaction is "Like" or "Love" or "Wow" or "Proud" or "JayHind")
            .Select(x => x.CreativityId).ToArray();
        var snapshot = model.Snapshot;
        var seeds = snapshot is null ? [] : positive.Where(snapshot.Vectors.ContainsKey).Select(id => snapshot.Vectors[id]).ToArray();
        var ranked = candidates.Where(x => !seen.Contains(x.Id)).Select(item => new
        {
            Item = item,
            Score = snapshot is not null && snapshot.Vectors.TryGetValue(item.Id, out var vector) && seeds.Length > 0
                ? seeds.Max(seed => PoetryRecommendationModel.Similarity(seed, vector)) : 0
        }).OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.CreatedAt).ThenByDescending(x => x.Item.Id).Take(count).ToArray();
        return Ok(new { mode = ranked.Any(x => x.Score > 0) ? "similar" : "recent", modelStatus = model.Status, items = ranked.Select(x => x.Item) });
    }
}

public sealed record PoetryRecommendationItem(int Id, string Title, string AuthorName, string? Category, DateTimeOffset CreatedAt);
