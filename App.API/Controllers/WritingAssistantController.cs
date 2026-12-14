using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[Authorize]
[Route("api/writing-assistant")]
[EnableRateLimiting("public-interactions")]
public sealed class WritingAssistantController(
    IHttpClientFactory clients,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<WritingAssistantController> logger) : ControllerBase
{
    [HttpPost("review")]
    public async Task<IActionResult> Review([FromBody] WritingReviewRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text)) return BadRequest("Text is required.");

        var baseUrl = configuration["AiWriting:BaseUrl"]?.Trim();
        var apiKey = configuration["AiWriting:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey) ||
            !Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri) ||
            (baseUri.Scheme != Uri.UriSchemeHttps &&
             !(environment.IsDevelopment() && baseUri.Scheme == Uri.UriSchemeHttp && baseUri.IsLoopback)))
        {
            logger.LogWarning("Writing AI is not configured with a service key and an HTTPS URL (HTTP loopback is allowed in Development)");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Writing assistant is not configured.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "api/writing/review"));
        message.Headers.Add("X-Api-Key", apiKey);
        message.Content = JsonContent.Create(new { text = request.Text });
        try
        {
            using var response = await clients.CreateClient("writing-ai").SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return StatusCode(StatusCodes.Status429TooManyRequests, "Writing assistant is busy. Please try again later.");
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Writing AI returned HTTP {StatusCode}", (int)response.StatusCode);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Writing assistant is unavailable.");
            }
            var result = await response.Content.ReadFromJsonAsync<WritingReviewResponse>(cancellationToken);
            if (string.IsNullOrWhiteSpace(result?.Suggestion) || result.Suggestion.Length > 30000)
            {
                logger.LogWarning("Writing AI returned an invalid response");
                return StatusCode(StatusCodes.Status502BadGateway, "Writing assistant returned an invalid response.");
            }
            return Ok(result);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(ex, "Writing AI request failed");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Writing assistant is unavailable.");
        }
    }
}

public sealed class WritingReviewRequest
{
    [Required, StringLength(20000, MinimumLength = 1)]
    public string Text { get; init; } = string.Empty;
}

public sealed record WritingReviewResponse(string Suggestion);
