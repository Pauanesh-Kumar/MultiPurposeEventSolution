using App.Domain.Entities;
using App.Infrastructure.Data.Entities;
using App.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using Moq.EntityFrameworkCore;

namespace App.Infrastructure.Tests;

public sealed class PublicCreativityAiSourceTests
{
    private static PublicCreativityAiSource Create(IList<Creativity> items)
    {
        var options = new DbContextOptionsBuilder<ApplicationDBContext>().Options;
        var context = new Mock<ApplicationDBContext>(options);
        context.Setup(db => db.Creativities).ReturnsDbSet(items);
        return new PublicCreativityAiSource(context.Object);
    }

    private static Creativity Item(int id, CreativityStatus status) => new()
    {
        Id = id,
        Title = $"Title {id}",
        Content = $"Content {id}",
        Type = "Poetry",
        Status = (int)status,
        CreatedAt = DateTimeOffset.UnixEpoch.AddDays(id)
    };

    [Fact]
    public async Task Recent_ReturnsOnlyPublicItemsAndLimitsResults()
    {
        var items = Enumerable.Range(1, 60).Select(id => Item(id, CreativityStatus.Public)).ToList();
        items.Add(Item(100, CreativityStatus.Private));
        items.Add(Item(101, CreativityStatus.Draft));

        var result = await Create(items).GetRecentAsync(CancellationToken.None);

        Assert.Equal(PublicCreativityAiSource.MaxRecentItems, result.Count);
        Assert.Equal(60, result[0].Id);
        Assert.Equal(11, result[^1].Id);
        Assert.DoesNotContain(result, item => item.Id is 100 or 101);
    }

    [Fact]
    public async Task Lookup_ExcludesItemsThatArePrivateOrDeleted()
    {
        var items = new List<Creativity> { Item(1, CreativityStatus.Public), Item(2, CreativityStatus.Private) };
        var source = Create(items);
        var result = await source.GetByIdsAsync([1, 2, 3], CancellationToken.None);
        Assert.Equal(new[] { 1 }, result.Select(item => item.Id));

        items[0].Status = (int)CreativityStatus.Private;
        Assert.Empty(await source.GetByIdsAsync([1, 2, 3], CancellationToken.None));
    }

    [Fact]
    public async Task Lookup_RejectsInvalidOrExcessiveIds()
    {
        var source = Create([]);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => source.GetByIdsAsync([0], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => source.GetByIdsAsync(Enumerable.Range(1, 51).ToArray(), CancellationToken.None));
        Assert.Empty(await source.GetByIdsAsync([], CancellationToken.None));
    }
}
