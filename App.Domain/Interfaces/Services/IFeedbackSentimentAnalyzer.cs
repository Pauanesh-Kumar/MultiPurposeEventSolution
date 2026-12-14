namespace App.Domain.Interfaces.Services;

public enum SentimentAnalysisStatus
{
    Available,
    NotConfigured,
    ModelNotTrained,
    RateLimited,
    Unavailable
}

public sealed record SentimentResult(string Label, double? Confidence);

/// <summary>Results are aligned with the input texts; null means "not analysed".</summary>
public sealed record SentimentAnalysis(SentimentAnalysisStatus Status, IReadOnlyList<SentimentResult?> Results);

public interface IFeedbackSentimentAnalyzer
{
    Task<SentimentAnalysis> AnalyzeAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
