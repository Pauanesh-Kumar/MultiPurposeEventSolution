using System.ComponentModel.DataAnnotations;
using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[EnableCors("FrontendOnly")]
[Route("api/public-creativity")]
public sealed class PublicCreativityController(IPublicCreativityRepository repository) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Feed([FromQuery] Guid visitorId, [FromQuery] int offset = 0, [FromQuery] int limit = 20, [FromQuery] int? id = null, CancellationToken cancellationToken = default, [FromQuery] CreativityType? type = null)
    {
        if (visitorId == Guid.Empty || offset < 0 || limit is < 1 or > 50 || id is <= 0 || (type.HasValue && !Enum.IsDefined(type.Value))) return BadRequest();
        return Ok(await repository.GetFeedAsync(offset, limit, visitorId, id, cancellationToken, type));
    }

    [HttpGet("{id:int}/comments")]
    public async Task<IActionResult> Comments(int id, [FromQuery] int offset = 0, [FromQuery] int limit = 20, CancellationToken cancellationToken = default, [FromQuery] int? parentId = null)
    {
        if (id <= 0 || offset < 0 || limit is < 1 or > 50 || parentId is <= 0) return BadRequest();
        var comments = await repository.GetCommentsAsync(id, offset, limit, cancellationToken, parentId);
        return comments is null ? NotFound() : Ok(comments);
    }

    [HttpPut("{id:int}/like")]
    [EnableRateLimiting("public-interactions")]
    public async Task<IActionResult> Like(int id, [FromBody] LikeRequest request, CancellationToken cancellationToken)
    {
        if (id <= 0 || request.VisitorId == Guid.Empty) return BadRequest();
        return await repository.SetLikeAsync(id, request.VisitorId, request.Liked, cancellationToken) ? Ok(new { request.Liked }) : NotFound();
    }

    [HttpPut("{id:int}/reaction")]
    [EnableRateLimiting("public-interactions")]
    public async Task<IActionResult> React(int id, [FromBody] ReactionRequest request, CancellationToken cancellationToken)
    {
        if (id <= 0 || request.VisitorId == Guid.Empty || (request.Reaction is not null && !ReactionRequest.Allowed.Contains(request.Reaction))) return BadRequest();
        return await repository.SetReactionAsync(id, request.VisitorId, request.Reaction, cancellationToken)
            ? Ok(new { request.Reaction }) : NotFound();
    }

    [HttpPost("{id:int}/comments")]
    [EnableRateLimiting("public-interactions")]
    public async Task<IActionResult> Comment(int id, [FromBody] CommentRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim();
        var content = request.Content?.Trim();
        if (id <= 0 || request.ParentId is <= 0 || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(content)) return BadRequest("Name and comment are required.");
        var comment = await repository.AddCommentAsync(id, name, content, cancellationToken, request.ParentId);
        return comment is null ? NotFound() : Ok(comment);
    }
}

public sealed record LikeRequest(Guid VisitorId, bool Liked);
public sealed record ReactionRequest(Guid VisitorId, string? Reaction)
{
    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
        { "Like", "Love", "Angry", "Wow", "Proud", "JayHind", "Sorrow" };
}

public sealed class CommentRequest
{
    public CommentRequest() { }
    public CommentRequest(string name, string content) { Name = name; Content = content; }

    [Required, StringLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required, StringLength(2000)]
    public string Content { get; init; } = string.Empty;

    public int? ParentId { get; init; }
}
