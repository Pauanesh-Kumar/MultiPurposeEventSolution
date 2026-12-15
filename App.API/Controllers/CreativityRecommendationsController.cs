using App.Domain.Interfaces.Services;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[EnableCors("FrontendOnly")]
[Route("api/creativity-recommendations")]
[Route("api/poetry-recommendations")]
[EnableRateLimiting("public-interactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CreativityRecommendationsController(ICreativityRecommendations recommendations) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid visitorId, [FromQuery] int count = 6, CancellationToken ct = default)
    {
        if (visitorId == Guid.Empty || count is < 1 or > 20) return BadRequest();
        var result = await recommendations.GetAsync(visitorId, count, ct);
        return Ok(new { mode = result.Mode, modelStatus = result.ModelStatus, items = result.Items });
    }
}
