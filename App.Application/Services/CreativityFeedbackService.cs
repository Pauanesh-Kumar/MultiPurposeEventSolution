using App.Application.Interfaces;
using App.Domain.UseCases.Creativity;

namespace App.Application.Services;

public sealed class CreativityFeedbackService(GetCreativityFeedbackSummaryUseCase summary) : ICreativityFeedbackService
{
    public Task<CreativityFeedbackSummary?> GetSummaryAsync(int creativityId, int authorId, CancellationToken cancellationToken) =>
        summary.ExecuteAsync(creativityId, authorId, cancellationToken);
}
