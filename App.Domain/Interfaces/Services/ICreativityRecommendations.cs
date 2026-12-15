namespace App.Domain.Interfaces.Services;

public sealed record CreativityRecommendationItem(int Id, string Title, string AuthorName, string? Category, DateTimeOffset CreatedAt);
public sealed record CreativityRecommendationsResult(string Mode, string ModelStatus, IEnumerable<CreativityRecommendationItem> Items);

public interface ICreativityRecommendations
{
    Task<CreativityRecommendationsResult> GetAsync(Guid visitorId, int count, CancellationToken cancellationToken);
}
