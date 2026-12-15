using System.ComponentModel.DataAnnotations;
using App.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[Route("api/public-questions")]
[EnableRateLimiting("public-interactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicQuestionsController(PublicQuestionService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] PublicQuestionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question)) return BadRequest("Question is required.");
        var result = await service.AskAsync(request.Question, cancellationToken);
        return result.Status switch
        {
            PublicQuestionStatus.Success => Ok(result.Response),
            PublicQuestionStatus.NotConfigured => StatusCode(503, "AI question answering is not configured."),
            PublicQuestionStatus.RateLimited => StatusCode(429, "AI service is busy. Please try again later."),
            PublicQuestionStatus.InvalidAnswer => StatusCode(502, "AI returned an invalid answer."),
            PublicQuestionStatus.InvalidCitation => StatusCode(502, "AI returned an invalid source reference. Please retry."),
            PublicQuestionStatus.SourceChanged => StatusCode(409, "A source changed while answering. Please retry."),
            _ => StatusCode(503, "AI question answering is unavailable.")
        };
    }
}

public sealed class PublicQuestionRequest
{
    [Required, StringLength(1000, MinimumLength = 1)]
    public string Question { get; init; } = string.Empty;
}
