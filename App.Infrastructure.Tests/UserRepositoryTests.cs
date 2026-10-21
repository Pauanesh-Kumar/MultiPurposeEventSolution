using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Infrastructure.Tests.Repositories.Builders;
using Moq;
using Xunit;

namespace App.Infrastructure.Tests.Repositories;

public class UserRepositoryTests
{
    private readonly Mock<IUserRepository> _mockUserRepo;
    private readonly UserDomainBuilder _builder;

    public UserRepositoryTests()
    {
        _mockUserRepo = new Mock<IUserRepository>();
        _builder = new UserDomainBuilder();
    }

    [Fact]
    public async Task GetUserByEmailAsync_WhenUserExists_ShouldReturnUser()
    {
        // Arrange
        var expectedUser = _builder.Build();
        _mockUserRepo.Setup(r => r.GetUserByEmailAsync(expectedUser.Email))
            .ReturnsAsync(expectedUser);

        // Act
        var result = await _mockUserRepo.Object.GetUserByEmailAsync(expectedUser.Email);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedUser.Email, result.Email);
        Assert.Equal(expectedUser.Id, result.Id);
        Assert.Equal(expectedUser.Name, result.Name);
    }

    [Fact]
    public async Task GetUserByEmailAsync_WhenUserDoesNotExist_ShouldReturnNull()
    {
        // Arrange
        const string email = "nonexistent@example.com";
        _mockUserRepo
            .Setup(r => r.GetUserByEmailAsync(email))
            .ReturnsAsync((UserDomain?)null);

        // Act
        var result = await _mockUserRepo.Object.GetUserByEmailAsync(email);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task AddUserAsync_ShouldReturnSavedUserId()
    {
        // Arrange
        var user = _builder.Build();
        const int expectedId = 999;

        _mockUserRepo
            .Setup(r => r.AddUserAsync(user))
            .ReturnsAsync(expectedId);

        // Act
        var result = await _mockUserRepo.Object.AddUserAsync(user);

        // Assert
        Assert.Equal(expectedId, result);
        _mockUserRepo.Verify(r => r.AddUserAsync(user), Times.Once());
    }
}