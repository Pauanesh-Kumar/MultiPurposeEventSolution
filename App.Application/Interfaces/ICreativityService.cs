using App.Application.DTOs.Request;
using App.Application.DTOs.Response;
using App.Domain.Entities;

namespace App.Application.Interfaces;

public interface ICreativityService
{
    Task<IReadOnlyList<CreativityDto>> GetByAuthorAsync(
        int authorId,
        int? requesterId,
        CreativityType? type);
    Task<CreativityDto?> GetByIdAsync(int id, int? requesterId);
    Task<CreativityDto> CreateAsync(CreateCreativityDto request, int authorId);
    Task<CreativityDto?> UpdateAsync(int id, ModifyCreativityDto request, int authorId);
    Task<bool> DeleteAsync(int id, int authorId);
}
