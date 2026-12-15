using App.Domain.Entities;
using App.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Infrastructure.Recommendations;

public sealed class CreativityRecommendationTrainer(
    IServiceScopeFactory scopes,
    CreativityRecommendationModel model,
    ILogger<CreativityRecommendationTrainer> logger) : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);
    private const int MaxDocuments = 1000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(RefreshInterval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
                var documents = await db.Creativities.AsNoTracking()
                    .Where(x => x.Status == (int)CreativityStatus.Public && x.Type == "Poetry")
                    .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id).Take(MaxDocuments)
                    .Select(x => new CreativityDocument(x.Id, x.Title, x.Category, x.Tags, x.Content))
                    .ToListAsync(stoppingToken);
                await Task.Run(() => model.Train(documents), stoppingToken);
                model.MarkReady();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                model.MarkUnavailable();
                logger.LogError(ex, "Creativity recommendation model refresh failed; retaining the previous model");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
