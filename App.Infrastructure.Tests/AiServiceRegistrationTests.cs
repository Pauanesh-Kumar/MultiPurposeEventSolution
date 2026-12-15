using App.Application;
using App.Application.Services;
using App.Domain.Interfaces.Services;
using App.Infrastructure.ExternalServices;
using App.Infrastructure.Recommendations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace App.Infrastructure.Tests;

public sealed class AiServiceRegistrationTests
{
    [Fact]
    public void RegistersPortsAndOneHostedTrainerWithSharedModel()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(Mock.Of<IHostEnvironment>());
        services.AddApplication();
        services.AddInfrastructure("Server=localhost;Database=Test;Integrated Security=true;TrustServerCertificate=true");
        services.AddAiClients(configuration);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.IsType<WritingAiClient>(first.ServiceProvider.GetRequiredService<IWritingAiClient>());
        Assert.IsType<CreativityRecommendations>(first.ServiceProvider.GetRequiredService<ICreativityRecommendations>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<PublicQuestionService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<CreativityRecommendationModel>(), second.ServiceProvider.GetRequiredService<CreativityRecommendationModel>());
        Assert.Single(provider.GetServices<IHostedService>().OfType<CreativityRecommendationTrainer>());
        Assert.Equal(TimeSpan.FromSeconds(45), provider.GetRequiredService<IHttpClientFactory>().CreateClient("writing-ai").Timeout);
    }
}
