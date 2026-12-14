namespace App.Domain.Interfaces.Repositories;

public sealed record PublicCreativityAiItem(int Id, string Title, string Type, string? Category, string Content);

public interface IPublicCreativityAiSource
{
    Task<IReadOnlyList<PublicCreativityAiItem>> GetRecentAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PublicCreativityAiItem>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken);
}
