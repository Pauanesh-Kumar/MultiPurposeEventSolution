using System.Security.Claims;
using App.Application.DTOs.Request;
using App.Application.DTOs.Response;
using App.Application.Interfaces;
using App.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[EnableCors("FrontendOnly")]
[Route("api/[controller]")]
[ApiController]
public sealed class CreativityController(ICreativityService creativityService) : ControllerBase
{
    [HttpGet("author/{authorId:int}")]
    public async Task<ActionResult<IReadOnlyList<CreativityDto>>> GetByAuthor(
        int authorId,
        [FromQuery] CreativityType? type = null)
    {
        if (type.HasValue && !Enum.IsDefined(type.Value))
            return BadRequest("Unsupported creativity type.");

        var items = await creativityService.GetByAuthorAsync(authorId, GetCurrentUserId(), type);
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CreativityDto>> GetById(int id)
    {
        var item = await creativityService.GetByIdAsync(id, GetCurrentUserId());
        return item is null ? NotFound() : Ok(item);
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<CreativityDto>> Create([FromBody] CreateCreativityDto request)
    {
        var authorId = GetCurrentUserId();
        if (authorId is null)
            return Unauthorized();

        var item = await creativityService.CreateAsync(request, authorId.Value);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<CreativityDto>> Update(int id, [FromBody] ModifyCreativityDto request)
    {
        var authorId = GetCurrentUserId();
        if (authorId is null)
            return Unauthorized();

        var item = await creativityService.UpdateAsync(id, request, authorId.Value);
        return item is null ? NotFound() : Ok(item);
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var authorId = GetCurrentUserId();
        if (authorId is null)
            return Unauthorized();

        return await creativityService.DeleteAsync(id, authorId.Value) ? NoContent() : NotFound();
    }

    private int? GetCurrentUserId() =>
        int.TryParse(User.FindFirstValue("UserId"), out var userId) ? userId : null;
}
