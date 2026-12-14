using System.ComponentModel.DataAnnotations;
using App.API.Controllers;
using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class PublicCreativityControllerTests
{
    [Fact]
    public async Task Feed_RejectsInvalidPaginationAndEmptyVisitor()
    {
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<BadRequestResult>(await controller.Feed(Guid.Empty));
        Assert.IsType<BadRequestResult>(await controller.Feed(Guid.NewGuid(), limit: 51));
        Assert.IsType<BadRequestResult>(await controller.Feed(Guid.NewGuid(), offset: -1));
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Feed_ForwardsPublicQueryAndVisitor()
    {
        var visitor = Guid.NewGuid();
        var items = new[] { new PublicCreativityItem(3, 5, "Writer", "Poetry", "Title", "Text", null, null, DateTimeOffset.UtcNow, 2, 1, true) };
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        repository.Setup(r => r.GetFeedAsync(20, 10, visitor, 3, It.IsAny<CancellationToken>(), null)).ReturnsAsync(items);
        var result = await new PublicCreativityController(repository.Object).Feed(visitor, 20, 10, 3);
        Assert.Same(items, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task Feed_ValidatesAndForwardsTypeFilter()
    {
        var visitor = Guid.NewGuid();
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        var items = Array.Empty<PublicCreativityItem>();
        repository.Setup(r => r.GetFeedAsync(0, 20, visitor, null, It.IsAny<CancellationToken>(), CreativityType.Story)).ReturnsAsync(items);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<BadRequestResult>(await controller.Feed(visitor, type: (CreativityType)99));
        Assert.Same(items, Assert.IsType<OkObjectResult>(await controller.Feed(visitor, type: CreativityType.Story)).Value);
        repository.Verify(r => r.GetFeedAsync(0, 20, visitor, null, It.IsAny<CancellationToken>(), CreativityType.Story), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Like_RejectsEmptyVisitorAndHidesUnavailableItems()
    {
        var visitor = Guid.NewGuid();
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        repository.Setup(r => r.SetLikeAsync(9, visitor, true, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<BadRequestResult>(await controller.Like(9, new LikeRequest(Guid.Empty, true), default));
        Assert.IsType<NotFoundResult>(await controller.Like(9, new LikeRequest(visitor, true), default));
        repository.Verify(r => r.SetLikeAsync(9, visitor, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Reaction_ValidatesAndForwardsChoiceOrRemoval()
    {
        var visitor = Guid.NewGuid();
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        repository.Setup(r => r.SetReactionAsync(9, visitor, "Love", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repository.Setup(r => r.SetReactionAsync(9, visitor, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<BadRequestResult>(await controller.React(9, new ReactionRequest(visitor, "Invalid"), default));
        Assert.IsType<OkObjectResult>(await controller.React(9, new ReactionRequest(visitor, "Love"), default));
        Assert.IsType<OkObjectResult>(await controller.React(9, new ReactionRequest(visitor, null), default));
        repository.Verify(r => r.SetReactionAsync(9, visitor, "Love", It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(r => r.SetReactionAsync(9, visitor, null, It.IsAny<CancellationToken>()), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Comment_TrimsInputAndRejectsWhitespace()
    {
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        var saved = new PublicComment(4, "Reader", "Wonderful", DateTimeOffset.UtcNow);
        repository.Setup(r => r.AddCommentAsync(1, "Reader", "Wonderful", It.IsAny<CancellationToken>(), null)).ReturnsAsync(saved);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<BadRequestObjectResult>(await controller.Comment(1, new CommentRequest(" ", "text"), default));
        var result = await controller.Comment(1, new CommentRequest(" Reader ", " Wonderful "), default);
        Assert.Same(saved, Assert.IsType<OkObjectResult>(result).Value);
        repository.Verify(r => r.AddCommentAsync(1, "Reader", "Wonderful", It.IsAny<CancellationToken>(), null), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Reply_ForwardsParentAndRejectsMissingThread()
    {
        var repository = new Mock<IPublicCreativityRepository>(MockBehavior.Strict);
        repository.Setup(r => r.AddCommentAsync(1, "Reader", "Reply", It.IsAny<CancellationToken>(), 9)).ReturnsAsync((PublicComment?)null);
        repository.Setup(r => r.GetCommentsAsync(1, 0, 20, It.IsAny<CancellationToken>(), 9)).ReturnsAsync((IReadOnlyList<PublicComment>?)null);
        var controller = new PublicCreativityController(repository.Object);
        Assert.IsType<NotFoundResult>(await controller.Comment(1, new CommentRequest("Reader", "Reply") { ParentId = 9 }, default));
        Assert.IsType<NotFoundResult>(await controller.Comments(1, parentId: 9));
        Assert.IsType<BadRequestResult>(await controller.Comments(1, parentId: 0));
        repository.Verify(r => r.AddCommentAsync(1, "Reader", "Reply", It.IsAny<CancellationToken>(), 9), Times.Once);
        repository.Verify(r => r.GetCommentsAsync(1, 0, 20, It.IsAny<CancellationToken>(), 9), Times.Once);
    }

    [Fact]
    public void CommentRequest_EnforcesLengthLimits()
    {
        var request = new CommentRequest(new string('a', 101), new string('b', 2001));
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CommentRequest.Name)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CommentRequest.Content)));
    }
}
