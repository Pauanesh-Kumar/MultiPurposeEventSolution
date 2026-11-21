using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using App.API.Controllers;
using App.Application.DTOs.Request;
using App.Application.DTOs.Response;
using App.Application.Interfaces;
using App.Application.Services;
using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Domain.UseCases.Creativity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class CreativityControllerTests
{
    [Fact]
    public async Task Create_UsesUserIdFromAuthenticatedPrincipal()
    {
        var request = new CreateCreativityDto
        {
            Type = CreativityType.Poetry,
            Title = "Title",
            Content = "Content",
            Status = CreativityStatus.Public
        };
        var expected = CreateDto(11, 42);
        var service = new Mock<ICreativityService>(MockBehavior.Strict);
        service.Setup(creativity => creativity.CreateAsync(request, 42)).ReturnsAsync(expected);
        var controller = CreateController(service.Object, userId: 42);

        var result = await controller.Create(request);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Same(expected, created.Value);
        service.Verify(creativity => creativity.CreateAsync(request, 42), Times.Once);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Create_ReturnsUnauthorizedWhenUserIdClaimIsMissing()
    {
        var service = new Mock<ICreativityService>(MockBehavior.Strict);
        var controller = CreateController(service.Object, userId: null);

        var result = await controller.Create(new CreateCreativityDto());

        Assert.IsType<UnauthorizedResult>(result.Result);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetByAuthor_ForwardsTypeAndAuthenticatedUser()
    {
        var expected = new[] { CreateDto(11, 42) };
        var service = new Mock<ICreativityService>(MockBehavior.Strict);
        service.Setup(item => item.GetByAuthorAsync(42, 42, CreativityType.Story)).ReturnsAsync(expected);
        var controller = CreateController(service.Object, userId: 42);

        var result = await controller.GetByAuthor(42, CreativityType.Story);

        Assert.Same(expected, Assert.IsType<OkObjectResult>(result.Result).Value);
        service.Verify(item => item.GetByAuthorAsync(42, 42, CreativityType.Story), Times.Once);
    }

    [Fact]
    public async Task GetByAuthor_RejectsInvalidType()
    {
        var service = new Mock<ICreativityService>(MockBehavior.Strict);
        var controller = CreateController(service.Object, userId: null);

        var result = await controller.GetByAuthor(42, (CreativityType)99);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public void CreateRequest_RequiresType()
    {
        var request = new CreateCreativityDto { Title = "Title", Content = "Content" };
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.False(isValid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(CreateCreativityDto.Type)));
    }

    [Fact]
    public async Task UpdateRequest_RequiresStatusAndDoesNotAccessRepositoryWhenOmitted()
    {
        var request = new ModifyCreativityDto { Type = CreativityType.Story, Title = "Title", Content = "Content" };
        var results = new List<ValidationResult>();
        var repository = new Mock<ICreativityRepository>(MockBehavior.Strict);
        var service = new CreativityService(
            new GetCreativitiesByAuthorUseCase(repository.Object),
            new GetCreativityByIdUseCase(repository.Object),
            new CreateCreativityUseCase(repository.Object),
            new UpdateCreativityUseCase(repository.Object),
            new DeleteCreativityUseCase(repository.Object));

        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.False(isValid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(ModifyCreativityDto.Status)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(1, request, 7));
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public void WriteActionsRequireAuthorization()
    {
        foreach (var action in new[]
                 {
                     nameof(CreativityController.Create),
                     nameof(CreativityController.Update),
                     nameof(CreativityController.Delete)
                 })
        {
            var method = typeof(CreativityController).GetMethod(action, BindingFlags.Instance | BindingFlags.Public);
            Assert.NotNull(method);
            Assert.NotNull(method!.GetCustomAttribute<AuthorizeAttribute>());
        }
    }

    private static CreativityController CreateController(ICreativityService service, int? userId)
    {
        var claims = userId is null
            ? Array.Empty<Claim>()
            : [new Claim("UserId", userId.Value.ToString())];
        var controller = new CreativityController(service);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            }
        };
        return controller;
    }

    private static CreativityDto CreateDto(int id, int authorId) => new()
    {
        Id = id,
        AuthorId = authorId,
        Type = CreativityType.Poetry,
        Title = "Title",
        Content = "Content",
        Status = CreativityStatus.Public,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };
}
