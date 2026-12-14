using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;
using App.Domain.UseCases.User;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class RegistrationAuthorizationTests
{
    [Theory]
    [InlineData("Admin")]
    [InlineData("admin")]
    [InlineData("Unknown")]
    public async Task PublicRegistration_RejectsPrivilegedOrInvalidRole(string role)
    {
        var repository = new Mock<IUserRepository>();
        var useCase = new RegisterUserUseCase(repository.Object, Mock.Of<IPasswordService>());
        var user = new UserDomain { Email = "user@example.test", UserRoles = [role] };

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.RegisterUserAsync(user));
        repository.Verify(r => r.AddUserAsync(It.IsAny<UserDomain>()), Times.Never);
    }

    [Fact]
    public async Task PublicRegistration_RejectsMixedRoles()
    {
        var repository = new Mock<IUserRepository>();
        var useCase = new RegisterUserUseCase(repository.Object, Mock.Of<IPasswordService>());
        var user = new UserDomain { Email = "user@example.test", UserRoles = ["User", "Admin"] };

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.RegisterUserAsync(user));
        repository.Verify(r => r.AddUserAsync(It.IsAny<UserDomain>()), Times.Never);
    }

    [Fact]
    public async Task PublicRegistration_NormalizesAndStoresUserRole()
    {
        var repository = new Mock<IUserRepository>();
        repository.Setup(r => r.AddUserAsync(It.IsAny<UserDomain>())).ReturnsAsync(1);
        var useCase = new RegisterUserUseCase(repository.Object, Mock.Of<IPasswordService>());
        var user = new UserDomain { Email = "user@example.test", UserRoles = ["user"] };

        Assert.True(await useCase.RegisterUserAsync(user));
        repository.Verify(r => r.AddUserAsync(It.Is<UserDomain>(u => u.UserRoles.Count == 1 && u.UserRoles[0] == "User")), Times.Once);
    }
}
