namespace App.Domain.Interfaces.Repositories;

public sealed record FeedbackComment(int Id, int? ParentId, string Name, string Content, DateTimeOffset CreatedAt);

public sealed record CreativityFeedbackData(
    int CreativityId,
    string Title,
    IReadOnlyDictionary<string, int> ReactionCounts,
    IReadOnlyList<FeedbackComment> Comments);

public interface ICreativityFeedbackRepository
{
    /// <summary>Returns null when the creativity does not exist or does not belong to the author.</summary>
    Task<CreativityFeedbackData?> GetForAuthorAsync(int creativityId, int authorId, CancellationToken cancellationToken);
}
