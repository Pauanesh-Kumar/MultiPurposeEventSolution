using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using App.Domain.Interfaces.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Infrastructure.ExternalServices;

public sealed class WritingAiClient(IHttpClientFactory clients, IConfiguration configuration, IHostEnvironment environment, ILogger<WritingAiClient> logger) : IWritingAiClient
{
    public Task<AiCallResult<AiQuestionAnswer>> AnswerAsync(string question, IReadOnlyList<AiQuestionSource> sources, CancellationToken cancellationToken)
        => SendAsync<AiQuestionAnswer>("api/questions/answer", new { question, sources }, cancellationToken);

    public Task<AiCallResult<AiWritingReview>> ReviewAsync(string text, CancellationToken cancellationToken)
        => SendAsync<AiWritingReview>("api/writing/review", new { text }, cancellationToken);

    public bool IsConfigured() => TryGetConfiguration(out _, out _);

    private bool TryGetConfiguration([NotNullWhen(true)] out Uri? baseUri, [NotNullWhen(true)] out string? apiKey)
    {
        var baseUrl = configuration["AiWriting:BaseUrl"]?.Trim();
        apiKey = configuration["AiWriting:ApiKey"];
        if (!string.IsNullOrWhiteSpace(apiKey) &&
            Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out baseUri) &&
            (baseUri.Scheme == Uri.UriSchemeHttps || (environment.IsDevelopment() && baseUri.Scheme == Uri.UriSchemeHttp && baseUri.IsLoopback)))
            return true;
        baseUri = null;
        logger.LogWarning("Writing AI is not configured with a service key and an HTTPS URL (HTTP loopback is allowed in Development)");
        return false;
    }

    private async Task<AiCallResult<T>> SendAsync<T>(string path, object payload, CancellationToken cancellationToken)
    {
        if (!TryGetConfiguration(out var baseUri, out var apiKey)) return new(AiCallStatus.NotConfigured);

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, path));
        message.Headers.Add("X-Api-Key", apiKey);
        message.Content = JsonContent.Create(payload);
        try
        {
            using var response = await clients.CreateClient("writing-ai").SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return new(AiCallStatus.RateLimited);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI service returned HTTP {StatusCode}", (int)response.StatusCode);
                return new(AiCallStatus.Unavailable);
            }
            var value = await response.Content.ReadFromJsonAsync<T>(cancellationToken);
            return new(AiCallStatus.Success, value);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(ex, "AI service request failed");
            return new(AiCallStatus.Unavailable);
        }
    }
}
