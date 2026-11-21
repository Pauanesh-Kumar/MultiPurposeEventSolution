using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Repositories;

public sealed class CreativityRepository(ApplicationDBContext dbContext) : ICreativityRepository
{
    public async Task<IReadOnlyList<CreativityDomain>> GetByAuthorAsync(int authorId, CreativityType? type)
    {
        var query = dbContext.Creativities.AsNoTracking()
            .Where(item => item.AuthorId == authorId);
        if (type.HasValue)
        {
            var typeName = type.Value.ToString();
            query = query.Where(item => item.Type == typeName);
        }

        var entries = await query
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync();
        return entries.Select(ToDomain).ToArray();
    }

    public async Task<CreativityDomain?> GetByIdAsync(int id)
    {
        var item = await dbContext.Creativities.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id);
        return item is null ? null : ToDomain(item);
    }

    public async Task<CreativityDomain> AddAsync(CreativityDomain creativity)
    {
        var entity = new Creativity();
        CopyToEntity(creativity, entity);
        await dbContext.Creativities.AddAsync(entity);
        await dbContext.SaveChangesAsync();
        return ToDomain(entity);
    }

    public async Task<bool> UpdateAsync(CreativityDomain creativity)
    {
        var entity = await dbContext.Creativities.FirstOrDefaultAsync(item => item.Id == creativity.Id);
        if (entity is null)
            return false;

        CopyToEntity(creativity, entity);
        await dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var entity = await dbContext.Creativities.FirstOrDefaultAsync(item => item.Id == id);
        if (entity is null)
            return false;

        dbContext.Creativities.Remove(entity);
        await dbContext.SaveChangesAsync();
        return true;
    }

    private static CreativityDomain ToDomain(Creativity item) => new()
    {
        Id = item.Id,
        AuthorId = item.AuthorId,
        Type = Enum.Parse<CreativityType>(item.Type),
        Title = item.Title,
        Content = item.Content,
        Category = item.Category,
        Tags = item.Tags,
        Dedication = item.Dedication,
        Mood = item.Mood,
        MediaUrl = item.MediaUrl,
        Status = (CreativityStatus)item.Status,
        CreatedAt = item.CreatedAt,
        UpdatedAt = item.UpdatedAt
    };

    private static void CopyToEntity(CreativityDomain source, Creativity target)
    {
        target.AuthorId = source.AuthorId;
        target.Type = source.Type.ToString();
        target.Title = source.Title;
        target.Content = source.Content;
        target.Category = source.Category;
        target.Tags = source.Tags;
        target.Dedication = source.Dedication;
        target.Mood = source.Mood;
        target.MediaUrl = source.MediaUrl;
        target.Status = (int)source.Status;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
    }
}
