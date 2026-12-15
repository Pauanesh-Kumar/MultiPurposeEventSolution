using App.Domain.Entities;
using App.Domain.Interfaces.Services;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Recommendations;

public sealed class CreativityRecommendations(ApplicationDBContext db, CreativityRecommendationModel model) : ICreativityRecommendations
{
    public async Task<CreativityRecommendationsResult> GetAsync(Guid visitorId, int count, CancellationToken cancellationToken)
    {
        var candidates = await db.Creativities.AsNoTracking()
            .Where(x => x.Status == (int)CreativityStatus.Public && x.Type == "Poetry")
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id).Take(1000)
            .Select(x => new CreativityRecommendationItem(x.Id, x.Title, x.Author.Name, x.Category, x.CreatedAt))
            .ToListAsync(cancellationToken);
        var reactions = await db.Set<CreativityLike>().AsNoTracking()
            .Where(x => x.VisitorId == visitorId && x.Creativity.Status == (int)CreativityStatus.Public && x.Creativity.Type == "Poetry")
            .Select(x => new { x.CreativityId, x.Reaction }).ToListAsync(cancellationToken);
        var seen = reactions.Select(x => x.CreativityId).ToHashSet();
        var positive = reactions.Where(x => x.Reaction is "Like" or "Love" or "Wow" or "Proud" or "JayHind")
            .Select(x => x.CreativityId).ToArray();
        var snapshot = model.Snapshot;
        var seeds = snapshot is null ? [] : positive.Where(snapshot.Vectors.ContainsKey).Select(id => snapshot.Vectors[id]).ToArray();
        var ranked = candidates.Where(x => !seen.Contains(x.Id)).Select(item => new
        {
            Item = item,
            Score = snapshot is not null && snapshot.Vectors.TryGetValue(item.Id, out var vector) && seeds.Length > 0
                ? seeds.Max(seed => CreativityRecommendationModel.Similarity(seed, vector)) : 0
        }).OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.CreatedAt).ThenByDescending(x => x.Item.Id).Take(count).ToArray();
        return new(ranked.Any(x => x.Score > 0) ? "similar" : "recent", model.Status, ranked.Select(x => x.Item));
    }
}
