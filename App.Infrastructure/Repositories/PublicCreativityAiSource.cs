using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Repositories;

public sealed class PublicCreativityAiSource(ApplicationDBContext db) : IPublicCreativityAiSource
{
    public const int MaxRecentItems = 50;
    public const int MaxLookupItems = 50;

    public async Task<IReadOnlyList<PublicCreativityAiItem>> GetRecentAsync(CancellationToken cancellationToken)
        => await PublicItems()
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Take(MaxRecentItems)
            .Select(item => new PublicCreativityAiItem(item.Id, item.Title, item.Type, item.Category, item.Content))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PublicCreativityAiItem>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count > MaxLookupItems || ids.Any(id => id <= 0))
            throw new ArgumentOutOfRangeException(nameof(ids), "A maximum of 50 positive IDs is supported.");
        if (ids.Count == 0) return [];

        return await PublicItems().Where(item => ids.Contains(item.Id))
            .OrderBy(item => item.Id)
            .Select(item => new PublicCreativityAiItem(item.Id, item.Title, item.Type, item.Category, item.Content))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Creativity> PublicItems() => db.Creativities.AsNoTracking()
        .Where(item => item.Status == (int)CreativityStatus.Public);
}
