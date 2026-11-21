using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;

namespace App.Domain.UseCases.Creativity;

public sealed class GetCreativitiesByAuthorUseCase(ICreativityRepository repository)
{
    public async Task<IReadOnlyList<CreativityDomain>> ExecuteAsync(
        int authorId,
        int? requesterId,
        CreativityType? type = null)
    {
        var entries = await repository.GetByAuthorAsync(authorId, type);
        return entries
            .Where(item => item.Status == CreativityStatus.Public || requesterId == authorId)
            .ToArray();
    }
}

public sealed class GetCreativityByIdUseCase(ICreativityRepository repository)
{
    public async Task<CreativityDomain?> ExecuteAsync(int id, int? requesterId)
    {
        var item = await repository.GetByIdAsync(id);
        return item is not null &&
               (item.Status == CreativityStatus.Public || item.AuthorId == requesterId)
            ? item
            : null;
    }
}

public sealed class CreateCreativityUseCase(ICreativityRepository repository)
{
    public Task<CreativityDomain> ExecuteAsync(CreativityDomain creativity)
    {
        Validate(creativity);
        creativity.Id = 0;
        creativity.CreatedAt = DateTimeOffset.UtcNow;
        creativity.UpdatedAt = creativity.CreatedAt;
        return repository.AddAsync(creativity);
    }

    internal static void Validate(CreativityDomain creativity)
    {
        if (string.IsNullOrWhiteSpace(creativity.Title) || creativity.Title.Length > 200)
            throw new ArgumentException("Title is required and must be 200 characters or fewer.");
        if (string.IsNullOrWhiteSpace(creativity.Content) || creativity.Content.Length > 20000)
            throw new ArgumentException("Content is required and must be 20,000 characters or fewer.");
        if (creativity.Category?.Length > 100 || creativity.Tags?.Length > 1000 ||
            creativity.Dedication?.Length > 500 || creativity.Mood?.Length > 100 ||
            creativity.MediaUrl?.Length > 2048)
            throw new ArgumentException("One or more optional creativity fields exceed their maximum length.");
        if (!Enum.IsDefined(creativity.Type))
            throw new ArgumentException("Type must be a supported creativity type.");
        if (!Enum.IsDefined(creativity.Status))
            throw new ArgumentException("Status must be Public, Private, or Draft.");
    }
}

public sealed class UpdateCreativityUseCase(ICreativityRepository repository)
{
    public async Task<CreativityDomain?> ExecuteAsync(int id, int authorId, CreativityDomain changes)
    {
        var existing = await repository.GetByIdAsync(id);
        if (existing is null || existing.AuthorId != authorId)
            return null;

        CreateCreativityUseCase.Validate(changes);
        existing.Type = changes.Type;
        existing.Title = changes.Title;
        existing.Content = changes.Content;
        existing.Category = changes.Category;
        existing.Tags = changes.Tags;
        existing.Dedication = changes.Dedication;
        existing.Mood = changes.Mood;
        existing.MediaUrl = changes.MediaUrl;
        existing.Status = changes.Status;
        existing.UpdatedAt = DateTimeOffset.UtcNow;

        return await repository.UpdateAsync(existing) ? existing : null;
    }
}

public sealed class DeleteCreativityUseCase(ICreativityRepository repository)
{
    public async Task<bool> ExecuteAsync(int id, int authorId)
    {
        var item = await repository.GetByIdAsync(id);
        return item is not null && item.AuthorId == authorId && await repository.DeleteAsync(id);
    }
}
