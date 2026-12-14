using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using App.Domain.Interfaces.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace App.Infrastructure.ExternalServices;

/// <summary>Calls the MultiPurposeEvent.Ai local sentiment endpoint (server-to-server only).</summary>
public sealed class AiSentimentClient(
    HttpClient http,
    IMemoryCache cache,
    IConfiguration configuration,
    ILogger<AiSentimentClient> logger) : IFeedbackSentimentAnalyzer
{
    public const int MaxNewTextsPerRequest = 15;
    private const int MaxTextLength = 2000;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);
    private static readonly string[] KnownLabels = ["Positive", "Neutral", "Negative"];

    public async Task<SentimentAnalysis> AnalyzeAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        var results = new SentimentResult?[texts.Count];
        if (texts.Count == 0) return new(SentimentAnalysisStatus.Available, results);
        if (string.IsNullOrWhiteSpace(configuration["AiSentiment:BaseUrl"]))
            return new(SentimentAnalysisStatus.NotConfigured, results);
        if (http.BaseAddress is null || (http.BaseAddress.Scheme != Uri.UriSchemeHttp && http.BaseAddress.Scheme != Uri.UriSchemeHttps))
        {
            logger.LogWarning("AI sentiment API base URL must be an absolute HTTP or HTTPS URL");
            return new(SentimentAnalysisStatus.Unavailable, results);
        }

        var mode = configuration["AiSentiment:Mode"] ?? "MlNet";
        var chatMode = string.Equals(mode, "Chat", StringComparison.OrdinalIgnoreCase);
        if (!chatMode && !string.Equals(mode, "MlNet", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("AI sentiment mode is invalid");
            return new(SentimentAnalysisStatus.NotConfigured, results);
        }
        var status = SentimentAnalysisStatus.Available;
        var configured = int.TryParse(configuration["AiSentiment:MaxNewTextsPerRequest"], out var batch) ? batch : 0;
                var remaining = Math.Clamp(configured > 0 ? configured : chatMode ? 5 : MaxNewTextsPerRequest, 1, 50);
        for (var i = 0; i < texts.Count; i++)
        {
            var text = Truncate(texts[i]);
            var key = "ai-sentiment:" + (chatMode ? "chat:" : "ml:") + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            if (cache.TryGetValue(key, out SentimentResult? cached))
            {
                results[i] = cached;
                continue;
            }
            if (status != SentimentAnalysisStatus.Available || remaining == 0 || string.IsNullOrWhiteSpace(text))
                continue;

            remaining--;
            var (result, failure) = await CallAsync(text, chatMode, cancellationToken);
            if (failure is not null) { status = failure.Value; continue; }
            if (result is not null)
            {
                results[i] = result;
                cache.Set(key, result, CacheDuration);
            }
        }
        return new(status, results);
    }

    private async Task<(SentimentResult?, SentimentAnalysisStatus?)> CallAsync(string text, bool chatMode, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, chatMode ? "api/sentiment/chat" : "api/ml/sentiment") { Content = JsonContent.Create(new { text }) };
            var apiKey = configuration["AiSentiment:ApiKey"];
            if (!string.IsNullOrWhiteSpace(apiKey)) request.Headers.Add("X-Api-Key", apiKey);

            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Conflict) return (null, SentimentAnalysisStatus.ModelNotTrained);
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return (null, SentimentAnalysisStatus.RateLimited);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI sentiment API returned {StatusCode}", (int)response.StatusCode);
                return (null, SentimentAnalysisStatus.Unavailable);
            }

            var body = await response.Content.ReadFromJsonAsync<SentimentBody>(cancellationToken);
            var label = KnownLabels.FirstOrDefault(l => string.Equals(l, body?.Label, StringComparison.OrdinalIgnoreCase));
            var confidence = body?.Confidence;
            if (label is null || (!chatMode && confidence is null) || (confidence is double value && (!double.IsFinite(value) || value is < 0 or > 1)))
            {
                logger.LogWarning("AI sentiment API returned an invalid response");
                return (null, SentimentAnalysisStatus.Unavailable);
            }
            return (new SentimentResult(label, confidence), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(ex, "AI sentiment API is unreachable");
            return (null, SentimentAnalysisStatus.Unavailable);
        }
    }

    private static string Truncate(string text) => text.Length <= MaxTextLength ? text : text[..MaxTextLength];

    private sealed record SentimentBody(string? Label, double? Confidence);
}
