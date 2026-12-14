using System.Data;
using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Repositories;

public sealed class PublicCreativityRepository(ApplicationDBContext db) : IPublicCreativityRepository
{
    public async Task<IReadOnlyList<PublicCreativityItem>> GetFeedAsync(int offset, int limit, Guid visitorId, int? id, CancellationToken cancellationToken, CreativityType? type = null)
    {
        var query = db.Creativities.AsNoTracking().Where(c => c.Status == (int)CreativityStatus.Public);
        if (id.HasValue) query = query.Where(c => c.Id == id.Value);
        if (type.HasValue)
        {
            var typeName = type.Value.ToString();
            query = query.Where(c => c.Type == typeName);
        }
        var items = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip(offset).Take(limit)
            .Select(c => new PublicCreativityItem(c.Id, c.AuthorId, c.Author.Name, c.Type, c.Title, c.Content,
                c.Category, c.MediaUrl, c.CreatedAt,
                db.Set<CreativityLike>().Count(l => l.CreativityId == c.Id),
                db.Set<CreativityComment>().Count(x => x.CreativityId == c.Id),
                db.Set<CreativityLike>().Any(l => l.CreativityId == c.Id && l.VisitorId == visitorId),
                db.Set<CreativityLike>().Where(l => l.CreativityId == c.Id && l.VisitorId == visitorId).Select(l => l.Reaction).FirstOrDefault(), null))
            .ToListAsync(cancellationToken);
        var ids = items.Select(item => item.Id).ToArray();
        var counts = await db.Set<CreativityLike>().AsNoTracking().Where(l => ids.Contains(l.CreativityId))
            .GroupBy(l => new { l.CreativityId, l.Reaction })
            .Select(g => new { g.Key.CreativityId, g.Key.Reaction, Count = g.Count() }).ToListAsync(cancellationToken);
        return items.Select(item => item with { ReactionCounts = counts.Where(c => c.CreativityId == item.Id).ToDictionary(c => c.Reaction, c => c.Count) }).ToArray();
    }

    public async Task<IReadOnlyList<PublicComment>?> GetCommentsAsync(int id, int offset, int limit, CancellationToken cancellationToken, int? parentId = null)
    {
        if (!await db.Creativities.AsNoTracking().AnyAsync(c => c.Id == id && c.Status == 0, cancellationToken)) return null;
        if (parentId.HasValue && !await db.Set<CreativityComment>().AsNoTracking().AnyAsync(c => c.Id == parentId && c.CreativityId == id && c.ParentId == null, cancellationToken)) return null;
        return await db.Set<CreativityComment>().AsNoTracking()
            .Where(c => c.CreativityId == id && c.Creativity.Status == 0 && c.ParentId == parentId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip(offset).Take(limit).Select(c => new PublicComment(c.Id, c.Name, c.Content, c.CreatedAt, c.ParentId))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> SetLikeAsync(int id, Guid visitorId, bool liked, CancellationToken cancellationToken) =>
        SetReactionAsync(id, visitorId, liked ? "Like" : null, cancellationToken);

    public async Task<bool> SetReactionAsync(int id, Guid visitorId, string? reaction, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.Creativities.AnyAsync(c => c.Id == id && c.Status == (int)CreativityStatus.Public, cancellationToken)) return false;
        var likes = db.Set<CreativityLike>();
        var existing = await likes.SingleOrDefaultAsync(l => l.CreativityId == id && l.VisitorId == visitorId, cancellationToken);
        if (reaction is not null && existing is null) likes.Add(new CreativityLike { CreativityId = id, VisitorId = visitorId, Reaction = reaction, CreatedAt = DateTimeOffset.UtcNow });
        else if (reaction is not null && existing is not null) existing.Reaction = reaction;
        else if (existing is not null) likes.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<PublicComment?> AddCommentAsync(int id, string name, string content, CancellationToken cancellationToken, int? parentId = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.Creativities.AnyAsync(c => c.Id == id && c.Status == 0, cancellationToken)) return null;
        if (parentId.HasValue && !await db.Set<CreativityComment>().AnyAsync(c => c.Id == parentId && c.CreativityId == id && c.ParentId == null, cancellationToken)) return null;
        var comment = new CreativityComment { CreativityId = id, ParentId = parentId, Name = name, Content = content, CreatedAt = DateTimeOffset.UtcNow };
        db.Set<CreativityComment>().Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PublicComment(comment.Id, comment.Name, comment.Content, comment.CreatedAt, comment.ParentId);
    }
}
