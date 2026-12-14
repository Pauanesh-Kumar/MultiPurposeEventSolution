using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using App.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.API.Controllers;

[ApiController]
[Route("api/public-questions")]
[EnableRateLimiting("public-interactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicQuestionsController(
    IPublicCreativityAiSource source,
    IHttpClientFactory clients,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<PublicQuestionsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] PublicQuestionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question)) return BadRequest("Question is required.");
        var baseUrl = configuration["AiWriting:BaseUrl"]?.Trim();
        var apiKey = configuration["AiWriting:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey) ||
            !Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri) ||
            (baseUri.Scheme != Uri.UriSchemeHttps && !(environment.IsDevelopment() && baseUri.Scheme == Uri.UriSchemeHttp && baseUri.IsLoopback)))
        {
            logger.LogWarning("Question AI is not configured with a service key and an HTTPS URL");
            return StatusCode(503, "AI question answering is not configured.");
        }

        var candidates = await source.GetRecentAsync(cancellationToken);
        var selected = candidates.Where(item => !string.IsNullOrWhiteSpace(item.Content)).ToArray();

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "api/questions/answer"));
        message.Headers.Add("X-Api-Key", apiKey);
        message.Content = JsonContent.Create(new
        {
            question = request.Question,
            sources = selected.Select(item => new { item.Id, item.Title, Text = item.Content[..Math.Min(item.Content.Length, 3000)] })
        });
        try
        {
            using var response = await clients.CreateClient("writing-ai").SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return StatusCode(429, "AI service is busy. Please try again later.");
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Question AI returned HTTP {StatusCode}", (int)response.StatusCode);
                return StatusCode(503, "AI question answering is unavailable.");
            }
            var answer = await response.Content.ReadFromJsonAsync<PublicQuestionAnswer>(cancellationToken);
            var candidateIds = selected.Select(item => item.Id).ToHashSet();
            if (string.IsNullOrWhiteSpace(answer?.Answer) || answer.Answer.Length > 30000 || answer.SourceIds is null ||
                answer.SourceIds.Length > 5 || answer.SourceIds.Distinct().Count() != answer.SourceIds.Length ||
                answer.SourceIds.Any(id => !candidateIds.Contains(id)))
            {
                logger.LogWarning("Question AI returned an invalid answer or sources");
                return StatusCode(502, "AI returned an invalid answer.");
            }

            var current = await source.GetByIdsAsync(selected.Select(item => item.Id).ToArray(), cancellationToken);
            var byId = current.ToDictionary(item => item.Id);
            if (selected.Any(item => !byId.TryGetValue(item.Id, out var now) || item != now))
                return StatusCode(409, "A source changed while answering. Please retry.");
            var retrievedIds = answer.SourceIds.ToHashSet();
            if (Regex.Matches(answer.Answer, @"\[(\d+)\]").Any(citation =>
                !int.TryParse(citation.Groups[1].Value, out var id) || !retrievedIds.Contains(id)))
            {
                logger.LogWarning("Question AI returned an unknown source reference");
                return StatusCode(502, "AI returned an invalid source reference. Please retry.");
            }

            return Ok(new { answer.Answer, sources = answer.SourceIds.Select(id => byId[id]).Select(item => new { item.Id, item.Title, item.Type, item.Category }) });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(ex, "Question AI request failed");
            return StatusCode(503, "AI question answering is unavailable.");
        }
    }
}

public sealed class PublicQuestionRequest
{
    [Required, StringLength(1000, MinimumLength = 1)]
    public string Question { get; init; } = string.Empty;
}

public sealed record PublicQuestionAnswer(string Answer, int[] SourceIds);
