using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;

namespace App.Domain.UseCases.Creativity;

public sealed record SentimentBucket(string Key, int Count);
public sealed record CommentSentiment(int Id, string Name, string Content, DateTimeOffset CreatedAt, string? Label, double? Confidence);

public sealed record CreativityFeedbackSummary(
    int CreativityId,
    string Title,
    int TotalReactions,
    int TotalComments,
    IReadOnlyDictionary<string, int> ReactionCounts,
    int PositiveReactions,
    int NegativeReactions,
    int EmotionalReactions,
    string ReactionSentiment,
    string AiStatus,
    IReadOnlyDictionary<string, int> AiSentimentCounts,
    string? AiOverallSentiment,
    int PendingComments,
    IReadOnlyList<CommentSentiment> Comments);

public sealed class GetCreativityFeedbackSummaryUseCase(
    ICreativityFeedbackRepository repository,
    IFeedbackSentimentAnalyzer analyzer)
{
    private static readonly string[] Positive = ["Like", "Love", "Wow", "Proud", "JayHind"];
    private static readonly string[] Negative = ["Angry"];
    private static readonly string[] Emotional = ["Sorrow"];
    private static readonly string[] Labels = ["Positive", "Neutral", "Negative"];

    public async Task<CreativityFeedbackSummary?> ExecuteAsync(int creativityId, int authorId, CancellationToken cancellationToken = default)
    {
        var data = await repository.GetForAuthorAsync(creativityId, authorId, cancellationToken);
        if (data is null) return null;

        int Sum(string[] keys) => keys.Sum(k => data.ReactionCounts.TryGetValue(k, out var c) ? c : 0);
        var positive = Sum(Positive);
        var negative = Sum(Negative);
        var emotional = Sum(Emotional);
        var total = data.ReactionCounts.Values.Sum();

        var analysis = await analyzer.AnalyzeAsync(data.Comments.Select(c => c.Content).ToArray(), cancellationToken);
        var comments = data.Comments.Select((c, i) =>
        {
            var result = i < analysis.Results.Count ? analysis.Results[i] : null;
            return new CommentSentiment(c.Id, c.Name, c.Content, c.CreatedAt, result?.Label, result?.Confidence);
        }).ToArray();

        var aiCounts = Labels.ToDictionary(l => l, l => comments.Count(c => c.Label == l));
        var analysed = aiCounts.Values.Sum();
        string? overall = null;
        if (analysed > 0)
            overall = aiCounts.OrderByDescending(p => p.Value).ThenBy(p => Array.IndexOf(Labels, p.Key)).First().Key;

        return new CreativityFeedbackSummary(
            data.CreativityId,
            data.Title,
            total,
            data.Comments.Count,
            data.ReactionCounts,
            positive,
            negative,
            emotional,
            total == 0 ? "None" : positive >= negative + emotional ? "Positive" : negative > emotional ? "Negative" : "Emotional",
            analysis.Status.ToString(),
            aiCounts,
            overall,
            comments.Length - analysed,
            comments);
    }
}
