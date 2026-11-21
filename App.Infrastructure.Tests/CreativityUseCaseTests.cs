using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Domain.UseCases.Creativity;

namespace App.Infrastructure.Tests;

public sealed class CreativityUseCaseTests
{
    [Fact]
    public async Task GetByAuthor_HidesNonPublicCreativityFromOtherUsers()
    {
        var repository = CreateRepository(
            CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Public),
            CreateItem(2, 7, CreativityType.Story, CreativityStatus.Private),
            CreateItem(3, 7, CreativityType.VisualArt, CreativityStatus.Draft));

        var items = await new GetCreativitiesByAuthorUseCase(repository).ExecuteAsync(7, requesterId: 9);

        Assert.Equal([1], items.Select(item => item.Id));
    }

    [Fact]
    public async Task GetByAuthor_FiltersByCreativityType()
    {
        var repository = CreateRepository(
            CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Public),
            CreateItem(2, 7, CreativityType.Story, CreativityStatus.Public));

        var items = await new GetCreativitiesByAuthorUseCase(repository)
            .ExecuteAsync(7, requesterId: 7, type: CreativityType.Story);

        Assert.Equal([2], items.Select(item => item.Id));
        Assert.All(items, item => Assert.Equal(CreativityType.Story, item.Type));
    }

    [Fact]
    public async Task GetByAuthor_ReturnsAllStatusesToAuthorAcrossTypes()
    {
        var repository = CreateRepository(
            CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Public),
            CreateItem(2, 7, CreativityType.Story, CreativityStatus.Private),
            CreateItem(3, 7, CreativityType.VisualArt, CreativityStatus.Draft));

        var items = await new GetCreativitiesByAuthorUseCase(repository).ExecuteAsync(7, requesterId: 7);

        Assert.Equal([1, 2, 3], items.Select(item => item.Id));
    }

    [Fact]
    public async Task GetById_HidesPrivateCreativityFromOtherUsers()
    {
        var repository = CreateRepository(CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Private));

        var item = await new GetCreativityByIdUseCase(repository).ExecuteAsync(1, requesterId: 9);

        Assert.Null(item);
    }

    [Fact]
    public async Task Create_UsesCallerAsAuthorAndSetsServerTimestampsAndType()
    {
        var repository = CreateRepository();
        var item = CreateItem(99, 7, CreativityType.Story, CreativityStatus.Draft);
        item.CreatedAt = default;
        item.UpdatedAt = default;

        var created = await new CreateCreativityUseCase(repository).ExecuteAsync(item);

        Assert.Equal(0, created.Id);
        Assert.Equal(7, created.AuthorId);
        Assert.Equal(CreativityType.Story, created.Type);
        Assert.NotEqual(default, created.CreatedAt);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);
    }

    [Fact]
    public async Task Update_RejectsNonOwnerAndPreservesAuthorAndCreationTime()
    {
        var existing = CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Public);
        var repository = CreateRepository(existing);
        var changes = CreateItem(100, 9, CreativityType.Song, CreativityStatus.Private);

        var rejected = await new UpdateCreativityUseCase(repository).ExecuteAsync(1, 9, changes);
        var updated = await new UpdateCreativityUseCase(repository).ExecuteAsync(1, 7, changes);

        Assert.Null(rejected);
        Assert.NotNull(updated);
        Assert.Equal(7, updated.AuthorId);
        Assert.Equal(existing.CreatedAt, updated.CreatedAt);
        Assert.Equal(CreativityType.Song, updated.Type);
        Assert.Equal("Title", updated.Title);
        Assert.Equal(CreativityStatus.Private, updated.Status);
    }

    [Fact]
    public async Task Delete_OnlyDeletesForOwner()
    {
        var repository = CreateRepository(CreateItem(1, 7, CreativityType.Poetry, CreativityStatus.Public));
        var useCase = new DeleteCreativityUseCase(repository);

        Assert.False(await useCase.ExecuteAsync(1, 9));
        Assert.True(await useCase.ExecuteAsync(1, 7));
        Assert.Null(await repository.GetByIdAsync(1));
    }

    [Fact]
    public async Task Create_RejectsUnsupportedType()
    {
        var repository = CreateRepository();
        var item = CreateItem(0, 7, (CreativityType)99, CreativityStatus.Public);

        await Assert.ThrowsAsync<ArgumentException>(() => new CreateCreativityUseCase(repository).ExecuteAsync(item));
    }

    private static CreativityDomain CreateItem(int id, int authorId, CreativityType type, CreativityStatus status) => new()
    {
        Id = id,
        AuthorId = authorId,
        Type = type,
        Title = "Title",
        Content = "Creative work content",
        Status = status,
        CreatedAt = DateTimeOffset.Parse("2026-01-02T03:04:05Z"),
        UpdatedAt = DateTimeOffset.Parse("2026-01-02T03:04:05Z")
    };

    private static MemoryCreativityRepository CreateRepository(params CreativityDomain[] entries) => new(entries);

    private sealed class MemoryCreativityRepository(IEnumerable<CreativityDomain> entries) : ICreativityRepository
    {
        private readonly List<CreativityDomain> _entries = entries.ToList();

        public Task<IReadOnlyList<CreativityDomain>> GetByAuthorAsync(int authorId, CreativityType? type) =>
            Task.FromResult<IReadOnlyList<CreativityDomain>>(_entries
                .Where(item => item.AuthorId == authorId && (!type.HasValue || item.Type == type.Value))
                .ToArray());

        public Task<CreativityDomain?> GetByIdAsync(int id) =>
            Task.FromResult(_entries.FirstOrDefault(item => item.Id == id));

        public Task<CreativityDomain> AddAsync(CreativityDomain item)
        {
            _entries.Add(item);
            return Task.FromResult(item);
        }

        public Task<bool> UpdateAsync(CreativityDomain item) => Task.FromResult(_entries.Contains(item));

        public Task<bool> DeleteAsync(int id)
        {
            var item = _entries.FirstOrDefault(entry => entry.Id == id);
            return Task.FromResult(item is not null && _entries.Remove(item));
        }
    }
}
