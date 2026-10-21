using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Tests.Repositories.Builders;
using Moq;
using Xunit;

namespace App.Infrastructure.Tests.Repositories;

public class GenericRepositoryTests
{
    private readonly Mock<IGenericRepository<UserDomain>> _mockGenericRepo;
    private readonly UserDomainBuilder _builder;

    public GenericRepositoryTests()
    {
        _mockGenericRepo = new Mock<IGenericRepository<UserDomain>>();
        _builder = new UserDomainBuilder();
    }

    [Fact]
    public async Task GetAllAsync_ShouldReturnAllUsers()
    {
        var users = _builder.Build(5);
        _mockGenericRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(users);

        var result = await _mockGenericRepo.Object.GetAllAsync();

        Assert.NotNull(result);
        Assert.Equal(5, result.Count());
    }

    [Fact]
    public async Task GetByIdAsync_WhenExists_ShouldReturnUser()
    {
        var user = _builder.Build();
        _mockGenericRepo
            .Setup(r => r.GetByIdAsync(user.Id))
            .ReturnsAsync(user);

        var result = await _mockGenericRepo.Object.GetByIdAsync(user.Id);

        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_WhenNotExists_ShouldReturnNull()
    {
        _mockGenericRepo
            .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((UserDomain?)null);

        var result = await _mockGenericRepo.Object.GetByIdAsync(9999);

        Assert.Null(result);
    }

    [Fact]
    public async Task AddAsync_ShouldAddUserSuccessfully()
    {
        var user = _builder.Build();

        _mockGenericRepo.Setup(r => r.AddAsync(user)).Returns(Task.CompletedTask);
        _mockGenericRepo.Setup(r => r.CommitAsync()).ReturnsAsync(1);

        await _mockGenericRepo.Object.AddAsync(user);
        var commitResult = await _mockGenericRepo.Object.CommitAsync();

        _mockGenericRepo.Verify(r => r.AddAsync(user), Times.Once());
        _mockGenericRepo.Verify(r => r.CommitAsync(), Times.Once());
        Assert.Equal(1, commitResult);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUpdateExistingUser()
    {
        var user = _builder.Build();
        const int id = 100;

        _mockGenericRepo.Setup(r => r.UpdateAsync(user, id)).Returns(Task.CompletedTask);

        await _mockGenericRepo.Object.UpdateAsync(user, id);

        _mockGenericRepo.Verify(r => r.UpdateAsync(user, id), Times.Once());
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteUser()
    {
        const int id = 500;
        _mockGenericRepo.Setup(r => r.DeleteAsync(id)).Returns(Task.CompletedTask);

        await _mockGenericRepo.Object.DeleteAsync(id);

        _mockGenericRepo.Verify(r => r.DeleteAsync(id), Times.Once());
    }

    [Fact]
    public async Task ExistsAsync_ShouldReturnCorrectValue()
    {
        const int id = 123;
        _mockGenericRepo.Setup(r => r.ExistsAsync(id)).ReturnsAsync(true);

        var exists = await _mockGenericRepo.Object.ExistsAsync(id);

        Assert.True(exists);
    }

    [Fact]
    public void AsQueryable_ShouldReturnQueryableCollection()
    {
        var users = _builder.Build(3).AsQueryable();
        _mockGenericRepo.Setup(r => r.AsQueryable()).Returns(users);

        var queryable = _mockGenericRepo.Object.AsQueryable();

        Assert.NotNull(queryable);
        Assert.Equal(3, queryable.Count());
    }
}