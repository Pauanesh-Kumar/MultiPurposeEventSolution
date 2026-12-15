using System.ComponentModel.DataAnnotations;
using App.Domain.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[Authorize]
[Route("api/writing-assistant")]
[EnableRateLimiting("public-interactions")]
public sealed class WritingAssistantController(IWritingAiClient ai, ILogger<WritingAssistantController> logger) : ControllerBase
{
    [HttpPost("review")]
    public async Task<IActionResult> Review([FromBody] WritingReviewRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text)) return BadRequest("Text is required.");
        var result = await ai.ReviewAsync(request.Text, cancellationToken);
        if (result.Status == AiCallStatus.NotConfigured) return StatusCode(503, "Writing assistant is not configured.");
        if (result.Status == AiCallStatus.RateLimited) return StatusCode(429, "Writing assistant is busy. Please try again later.");
        if (result.Status != AiCallStatus.Success) return StatusCode(503, "Writing assistant is unavailable.");
        if (string.IsNullOrWhiteSpace(result.Value?.Suggestion) || result.Value.Suggestion.Length > 30000)
        {
            logger.LogWarning("Writing AI returned an invalid response");
            return StatusCode(502, "Writing assistant returned an invalid response.");
        }
        return Ok(new WritingReviewResponse(result.Value.Suggestion));
    }
}

public sealed class WritingReviewRequest
{
    [Required, StringLength(20000, MinimumLength = 1)]
    public string Text { get; init; } = string.Empty;
}

public sealed record WritingReviewResponse(string Suggestion);
