using App.Domain.UseCases.Creativity;

namespace App.Application.Interfaces;

public interface ICreativityFeedbackService
{
    Task<CreativityFeedbackSummary?> GetSummaryAsync(int creativityId, int authorId, CancellationToken cancellationToken);
}
