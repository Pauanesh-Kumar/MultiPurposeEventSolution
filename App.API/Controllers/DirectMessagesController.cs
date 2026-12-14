using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using App.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace App.API.Controllers;

[ApiController]
[Authorize]
[Route("api/direct-messages")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DirectMessagesController(ApplicationDBContext db) : ControllerBase
{
    private int? UserId => int.TryParse(User.FindFirstValue("UserId"), out var id) && id > 0 ? id : null;

    [HttpGet("users")]
    [EnableRateLimiting("public-interactions")]
    public async Task<IActionResult> SearchUsers([FromQuery] string? query, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Unauthorized();
        query = query?.Trim();
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2 || query.Length > 100) return BadRequest("Search requires 2 to 100 characters.");
        var users = await db.Users.AsNoTracking().Where(user => user.Id != userId && user.Name.Contains(query))
            .OrderBy(user => user.Name).ThenBy(user => user.Id).Take(20)
            .Select(user => new { user.Id, user.Name }).ToListAsync(cancellationToken);
        return Ok(users);
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> Conversations(CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Unauthorized();
        var peers = await db.DirectMessages.AsNoTracking()
            .Where(message => (message.SenderId == userId && !message.DeletedBySender) || (message.RecipientId == userId && !message.DeletedByRecipient))
            .GroupBy(message => message.SenderId == userId ? message.RecipientId : message.SenderId)
            .Select(group => new { Id = group.Key, LastMessageId = group.Max(message => message.Id) })
            .OrderByDescending(group => group.LastMessageId).Take(50).ToListAsync(cancellationToken);
        var ids = peers.Select(peer => peer.Id).ToArray();
        var names = await db.Users.AsNoTracking().Where(user => ids.Contains(user.Id))
            .Select(user => new { user.Id, user.Name }).ToDictionaryAsync(user => user.Id, cancellationToken);
        return Ok(peers.Where(peer => names.ContainsKey(peer.Id)).Select(peer => new { peer.Id, names[peer.Id].Name }));
    }

    [HttpGet("conversations/{peerId:int}")]
    public async Task<IActionResult> GetMessages(int peerId, [FromQuery] long? before, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Unauthorized();
        if (peerId <= 0 || peerId == userId || before is <= 0) return BadRequest();
        var messages = await VisibleMessages(userId, peerId).AsNoTracking()
            .Where(message => !before.HasValue || message.Id < before.Value)
            .OrderByDescending(message => message.Id).Take(50)
            .Select(message => new { message.Id, message.SenderId, message.RecipientId, message.Content, message.CreatedAt })
            .ToListAsync(cancellationToken);
        messages.Reverse();
        return Ok(messages);
    }

    [HttpPost("conversations/{peerId:int}")]
    [EnableRateLimiting("public-interactions")]
    public async Task<IActionResult> Send(int peerId, [FromBody] DirectMessageRequest request, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Unauthorized();
        if (peerId <= 0 || peerId == userId || string.IsNullOrWhiteSpace(request.Content)) return BadRequest();
        if (!await db.Users.AnyAsync(user => user.Id == peerId, cancellationToken)) return NotFound();
        var message = new DirectMessage { SenderId = userId, RecipientId = peerId, Content = request.Content.Trim(), CreatedAt = DateTimeOffset.UtcNow };
        db.DirectMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new { message.Id, message.SenderId, message.RecipientId, message.Content, message.CreatedAt });
    }

    [HttpDelete("conversations/{peerId:int}")]
    public async Task<IActionResult> DeleteConversation(int peerId, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Unauthorized();
        if (peerId <= 0 || peerId == userId) return BadRequest();
        await db.DirectMessages.Where(message => message.SenderId == userId && message.RecipientId == peerId && !message.DeletedBySender)
            .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.DeletedBySender, true), cancellationToken);
        await db.DirectMessages.Where(message => message.RecipientId == userId && message.SenderId == peerId && !message.DeletedByRecipient)
            .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.DeletedByRecipient, true), cancellationToken);
        await db.DirectMessages.Where(message => ((message.SenderId == userId && message.RecipientId == peerId) || (message.RecipientId == userId && message.SenderId == peerId)) && message.DeletedBySender && message.DeletedByRecipient)
            .ExecuteDeleteAsync(cancellationToken);
        return Ok(new { deleted = true });
    }

    private IQueryable<DirectMessage> VisibleMessages(int userId, int peerId) => db.DirectMessages.Where(message =>
        (message.SenderId == userId && message.RecipientId == peerId && !message.DeletedBySender) ||
        (message.RecipientId == userId && message.SenderId == peerId && !message.DeletedByRecipient));
}

public sealed class DirectMessageRequest
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Content { get; init; } = string.Empty;
}
