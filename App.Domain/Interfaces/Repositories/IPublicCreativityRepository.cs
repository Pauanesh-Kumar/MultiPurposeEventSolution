using App.Domain.Entities;

namespace App.Domain.Interfaces.Repositories;

public sealed record PublicCreativityItem(int Id, int AuthorId, string AuthorName, string Type, string Title, string Content, string? Category, string? MediaUrl, DateTimeOffset CreatedAt, int LikeCount, int CommentCount, bool Liked, string? Reaction = null, IReadOnlyDictionary<string, int>? ReactionCounts = null);
public sealed record PublicComment(int Id, string Name, string Content, DateTimeOffset CreatedAt, int? ParentId = null);

public interface IPublicCreativityRepository
{
    Task<IReadOnlyList<PublicCreativityItem>> GetFeedAsync(int offset, int limit, Guid visitorId, int? id, CancellationToken cancellationToken, CreativityType? type = null);
    Task<IReadOnlyList<PublicComment>?> GetCommentsAsync(int id, int offset, int limit, CancellationToken cancellationToken, int? parentId = null);
    Task<bool> SetLikeAsync(int id, Guid visitorId, bool liked, CancellationToken cancellationToken);
    Task<bool> SetReactionAsync(int id, Guid visitorId, string? reaction, CancellationToken cancellationToken);
    Task<PublicComment?> AddCommentAsync(int id, string name, string content, CancellationToken cancellationToken, int? parentId = null);
}
