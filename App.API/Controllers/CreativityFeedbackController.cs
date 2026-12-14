using System.Security.Claims;
using App.Application.Interfaces;
using App.Domain.UseCases.Creativity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[EnableCors("FrontendOnly")]
[Authorize]
[Route("api/Creativity/{id:int}/feedback-summary")]
[ApiController]
public sealed class CreativityFeedbackController(ICreativityFeedbackService feedbackService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CreativityFeedbackSummary>> Get(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue("UserId"), out var authorId))
            return Unauthorized();

        var summary = await feedbackService.GetSummaryAsync(id, authorId, cancellationToken);
        return summary is null ? NotFound() : Ok(summary);
    }
}
