using System.ComponentModel.DataAnnotations;
using System.Reflection;
using App.API.Controllers;
using App.Application.DTOs.Request;
using App.Application.DTOs.Response;
using App.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace App.Infrastructure.Tests;

public class TokenControllerTests
{
    [Fact]
    public async Task GenerateToken_ForwardsCredentialsAndReturnsTokensWithoutLoggingThem()
    {
        var request = new GenerateTokenRequestDto { Email = "user@example.test", Password = "test-password" };
        var expected = new TokenResponseDto { AccessToken = "access-token", RefreshToken = "refresh-token" };
        var authService = new Mock<IAuthService>(MockBehavior.Strict);
        authService.Setup(service => service.GenerateTokenAsync(request.Email, request.Password)).ReturnsAsync(expected);
        var logger = new Mock<ILogger<TokenController>>(MockBehavior.Strict);
        var controller = new TokenController(authService.Object, logger.Object);

        var result = await controller.GenerateToken(request);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(expected, response.Value);
        authService.Verify(service => service.GenerateTokenAsync(request.Email, request.Password), Times.Once);
        logger.VerifyNoOtherCalls();
    }

    [Fact]
    public void GenerateToken_UsesPostAndBindsCredentialsFromBody()
    {
        var method = typeof(TokenController).GetMethod(nameof(TokenController.GenerateToken))!;
        var route = Assert.Single(method.GetCustomAttributes<HttpPostAttribute>());
        Assert.Equal("generate-token", route.Template);
        Assert.Empty(method.GetCustomAttributes<HttpGetAttribute>());
        Assert.NotNull(method.GetParameters().Single().GetCustomAttribute<FromBodyAttribute>());
    }

    [Theory]
    [InlineData(null, "password")]
    [InlineData("", "password")]
    [InlineData("user@example.test", null)]
    [InlineData("user@example.test", "")]
    public void GenerateTokenRequest_RequiresBothCredentials(string? email, string? password)
    {
        var request = new GenerateTokenRequestDto { Email = email!, Password = password! };
        var errors = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true);

        Assert.False(valid);
        Assert.Single(errors);
        Assert.Contains(email == null || email == "" ? nameof(request.Email) : nameof(request.Password), errors[0].MemberNames);
    }

    [Fact]
    public async Task GenerateToken_WhenAuthenticationFails_PropagatesErrorWithoutLoggingCredentials()
    {
        var request = new GenerateTokenRequestDto { Email = "user@example.test", Password = "test-password" };
        var authService = new Mock<IAuthService>(MockBehavior.Strict);
        var expected = new InvalidOperationException("Invalid credentials");
        authService.Setup(service => service.GenerateTokenAsync(request.Email, request.Password)).ThrowsAsync(expected);
        var logger = new Mock<ILogger<TokenController>>(MockBehavior.Strict);
        var controller = new TokenController(authService.Object, logger.Object);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.GenerateToken(request));

        Assert.Same(expected, exception);
        authService.Verify(service => service.GenerateTokenAsync(request.Email, request.Password), Times.Once);
        logger.VerifyNoOtherCalls();
    }
}
