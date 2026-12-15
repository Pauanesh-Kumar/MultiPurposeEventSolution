using App.Domain.Entities;
using App.Domain.Interfaces;
using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;
using App.Infrastructure.Data.Entities;
using App.Infrastructure.ExternalServices;
using App.Infrastructure.Mappers;
using App.Infrastructure.Repositories;
using App.Infrastructure.Recommendations;


//using App.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace App.Infrastructure
{
    public static class ServiceRegistration
    {
        // Remove or fix the following line:
        // services.AddSingleton<IConfiguration>(Configuration); // Assuming Configuration is your IConfiguration instance

        // If you want to register IConfiguration, you should pass an instance of IConfiguration to this method.
        // For example, change your method signature to accept IConfiguration:

        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            string connectionString)
        {
            services.AddDbContext<ApplicationDBContext>(options =>
            {
                options.UseSqlServer(connectionString);
            });
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserTokenRepository, UserTokenRepository>();
            services.AddScoped<ICreativityRepository, CreativityRepository>();
            services.AddScoped<IPublicCreativityRepository, PublicCreativityRepository>();
            services.AddSingleton<CreativityRecommendationModel>();
            services.AddScoped<ICreativityRecommendations, CreativityRecommendations>();
            services.AddHostedService<CreativityRecommendationTrainer>();
            services.AddScoped<IWritingAiClient, WritingAiClient>();
            services.AddScoped<IPublicCreativityAiSource, PublicCreativityAiSource>();
            services.AddScoped<ICreativityFeedbackRepository, CreativityFeedbackRepository>();
            services.AddScoped<IPasswordService, PasswordService>();
            services.AddScoped<ITokenService, TokenService>();
           

            return services;
        }

        public static IServiceCollection AddAiClients(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddHttpClient("writing-ai", client =>
            {
                var seconds = configuration.GetValue<int?>("AiWriting:TimeoutSeconds") ?? 45;
                if (seconds < 1 || seconds > 600)
                    throw new InvalidOperationException("AiWriting:TimeoutSeconds must be between 1 and 600.");
                client.Timeout = TimeSpan.FromSeconds(seconds);
            }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            services.AddHttpClient<IFeedbackSentimentAnalyzer, AiSentimentClient>(client =>
            {
                var baseUrl = configuration["AiSentiment:BaseUrl"];
                if (Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var uri))
                    client.BaseAddress = uri;
                var seconds = configuration.GetValue<int?>("AiSentiment:TimeoutSeconds") ?? 5;
                if (seconds < 1 || seconds > 300)
                    throw new InvalidOperationException("AiSentiment:TimeoutSeconds must be between 1 and 300.");
                client.Timeout = TimeSpan.FromSeconds(seconds);
            });
            return services;
        }
    }
}
