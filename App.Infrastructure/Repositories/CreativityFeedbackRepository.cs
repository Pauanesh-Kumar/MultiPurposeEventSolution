using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Repositories;

public sealed class CreativityFeedbackRepository(ApplicationDBContext db) : ICreativityFeedbackRepository
{
    public async Task<CreativityFeedbackData?> GetForAuthorAsync(int creativityId, int authorId, CancellationToken cancellationToken)
    {
        var creativity = await db.Creativities.AsNoTracking()
            .Where(c => c.Id == creativityId && c.AuthorId == authorId)
            .Select(c => new { c.Id, c.Title })
            .FirstOrDefaultAsync(cancellationToken);
        if (creativity is null) return null;

        var counts = await db.Set<CreativityLike>().AsNoTracking()
            .Where(l => l.CreativityId == creativityId)
            .GroupBy(l => l.Reaction)
            .Select(g => new { Reaction = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var comments = await db.Set<CreativityComment>().AsNoTracking()
            .Where(c => c.CreativityId == creativityId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Take(200)
            .Select(c => new FeedbackComment(c.Id, c.ParentId, c.Name, c.Content, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return new CreativityFeedbackData(creativity.Id, creativity.Title, counts.ToDictionary(c => c.Reaction, c => c.Count), comments);
    }
}
