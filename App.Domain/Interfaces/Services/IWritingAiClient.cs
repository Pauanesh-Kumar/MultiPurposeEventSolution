namespace App.Domain.Interfaces.Services;

public enum AiCallStatus { Success, NotConfigured, RateLimited, Unavailable, InvalidResponse }

public sealed record AiCallResult<T>(AiCallStatus Status, T? Value = default);
public sealed record AiQuestionSource(int Id, string Title, string Text);
public sealed record AiQuestionAnswer(string? Answer, int[]? SourceIds);
public sealed record AiWritingReview(string? Suggestion);

public interface IWritingAiClient
{
    bool IsConfigured();
    Task<AiCallResult<AiQuestionAnswer>> AnswerAsync(string question, IReadOnlyList<AiQuestionSource> sources, CancellationToken cancellationToken);
    Task<AiCallResult<AiWritingReview>> ReviewAsync(string text, CancellationToken cancellationToken);
}
