using App.Domain.Entities;

namespace App.Domain.Interfaces.Repositories;

public interface ICreativityRepository
{
    Task<IReadOnlyList<CreativityDomain>> GetByAuthorAsync(int authorId, CreativityType? type);
    Task<CreativityDomain?> GetByIdAsync(int id);
    Task<CreativityDomain> AddAsync(CreativityDomain creativity);
    Task<bool> UpdateAsync(CreativityDomain creativity);
    Task<bool> DeleteAsync(int id);
}
