using System.Text.RegularExpressions;
using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace App.Application.Services;

public enum PublicQuestionStatus { Success, NotConfigured, RateLimited, Unavailable, InvalidAnswer, InvalidCitation, SourceChanged }
public sealed record PublicQuestionSource(int Id, string Title, string Type, string? Category);
public sealed record PublicQuestionResponse(string Answer, IReadOnlyList<PublicQuestionSource> Sources);
public sealed record PublicQuestionResult(PublicQuestionStatus Status, PublicQuestionResponse? Response = null);

public sealed class PublicQuestionService(IPublicCreativityAiSource source, IWritingAiClient ai, ILogger<PublicQuestionService> logger)
{
    public async Task<PublicQuestionResult> AskAsync(string question, CancellationToken cancellationToken)
    {
        if (!ai.IsConfigured()) return new(PublicQuestionStatus.NotConfigured);
        var candidates = await source.GetRecentAsync(cancellationToken);
        var selected = candidates.Where(item => !string.IsNullOrWhiteSpace(item.Content)).ToArray();
        var sources = selected.Select(item => new AiQuestionSource(item.Id, item.Title, item.Content[..Math.Min(item.Content.Length, 3000)])).ToArray();
        var result = await ai.AnswerAsync(question, sources, cancellationToken);
        if (result.Status != AiCallStatus.Success)
            return new(result.Status switch
            {
                AiCallStatus.NotConfigured => PublicQuestionStatus.NotConfigured,
                AiCallStatus.RateLimited => PublicQuestionStatus.RateLimited,
                AiCallStatus.InvalidResponse => PublicQuestionStatus.InvalidAnswer,
                _ => PublicQuestionStatus.Unavailable
            });

        var answer = result.Value;
        var candidateIds = selected.Select(item => item.Id).ToHashSet();
        if (string.IsNullOrWhiteSpace(answer?.Answer) || answer.Answer.Length > 30000 || answer.SourceIds is null ||
            answer.SourceIds.Length > 5 || answer.SourceIds.Distinct().Count() != answer.SourceIds.Length ||
            answer.SourceIds.Any(id => !candidateIds.Contains(id)))
        {
            logger.LogWarning("Question AI returned an invalid answer or sources");
            return new(PublicQuestionStatus.InvalidAnswer);
        }

        var current = await source.GetByIdsAsync(selected.Select(item => item.Id).ToArray(), cancellationToken);
        var byId = current.ToDictionary(item => item.Id);
        if (selected.Any(item => !byId.TryGetValue(item.Id, out var now) || item != now))
            return new(PublicQuestionStatus.SourceChanged);
        var retrievedIds = answer.SourceIds.ToHashSet();
        if (Regex.Matches(answer.Answer, @"\[(\d+)\]").Any(citation =>
            !int.TryParse(citation.Groups[1].Value, out var id) || !retrievedIds.Contains(id)))
        {
            logger.LogWarning("Question AI returned an unknown source reference");
            return new(PublicQuestionStatus.InvalidCitation);
        }

        return new(PublicQuestionStatus.Success, new PublicQuestionResponse(answer.Answer,
            answer.SourceIds.Select(id => byId[id]).Select(item => new PublicQuestionSource(item.Id, item.Title, item.Type, item.Category)).ToArray()));
    }
}
