using App.Application.DTOs.Request;
using App.Application.DTOs.Response;
using App.Application.Interfaces;
using App.Domain.Entities;
using App.Domain.UseCases.Creativity;

namespace App.Application.Services;

public sealed class CreativityService(
    GetCreativitiesByAuthorUseCase getByAuthor,
    GetCreativityByIdUseCase getById,
    CreateCreativityUseCase create,
    UpdateCreativityUseCase update,
    DeleteCreativityUseCase delete) : ICreativityService
{
    public async Task<IReadOnlyList<CreativityDto>> GetByAuthorAsync(
        int authorId,
        int? requesterId,
        CreativityType? type) =>
        (await getByAuthor.ExecuteAsync(authorId, requesterId, type)).Select(ToDto).ToArray();

    public async Task<CreativityDto?> GetByIdAsync(int id, int? requesterId)
    {
        var item = await getById.ExecuteAsync(id, requesterId);
        return item is null ? null : ToDto(item);
    }

    public async Task<CreativityDto> CreateAsync(CreateCreativityDto request, int authorId)
    {
        var item = await create.ExecuteAsync(new CreativityDomain
        {
            AuthorId = authorId,
            Type = request.Type ?? throw new ArgumentException("Creativity type is required."),
            Title = request.Title!,
            Content = request.Content!,
            Category = request.Category,
            Tags = request.Tags,
            Dedication = request.Dedication,
            Mood = request.Mood,
            MediaUrl = request.MediaUrl,
            Status = request.Status
        });
        return ToDto(item);
    }

    public async Task<CreativityDto?> UpdateAsync(int id, ModifyCreativityDto request, int authorId)
    {
        var item = await update.ExecuteAsync(id, authorId, new CreativityDomain
        {
            AuthorId = authorId,
            Type = request.Type ?? throw new ArgumentException("Creativity type is required."),
            Title = request.Title!,
            Content = request.Content!,
            Category = request.Category,
            Tags = request.Tags,
            Dedication = request.Dedication,
            Mood = request.Mood,
            MediaUrl = request.MediaUrl,
            Status = request.Status ?? throw new ArgumentException("Creativity status is required.")
        });
        return item is null ? null : ToDto(item);
    }

    public Task<bool> DeleteAsync(int id, int authorId) => delete.ExecuteAsync(id, authorId);

    private static CreativityDto ToDto(CreativityDomain item) => new()
    {
        Id = item.Id,
        AuthorId = item.AuthorId,
        Type = item.Type,
        Title = item.Title,
        Content = item.Content,
        Category = item.Category,
        Tags = item.Tags,
        Dedication = item.Dedication,
        Mood = item.Mood,
        MediaUrl = item.MediaUrl,
        Status = item.Status,
        CreatedAt = item.CreatedAt,
        UpdatedAt = item.UpdatedAt
    };
}
