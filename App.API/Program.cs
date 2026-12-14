using App.API.Middlewares;
using App.Application;
using App.Application.Interfaces;
using App.Application.Mappings;
using App.Domain.Interfaces.Services;
using App.Infrastructure;
using App.Infrastructure.ExternalServices;
using App.Infrastructure.Mappers;
using App.Infrastructure.Mappings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Exceptions;
using System.Configuration;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;


namespace App.API
{
    public class Program
    {
        public static void Main(string[] args)
        {

            var builder = WebApplication.CreateBuilder(args);
            var jwtSecret = builder.Configuration["Jwt:Secret"];
            if (string.IsNullOrWhiteSpace(jwtSecret))
            {
                throw new InvalidOperationException(
                    "JWT signing secret is not configured. Set Jwt:Secret (for example, through the Jwt__Secret environment variable).");
            }

            Log.Logger = new LoggerConfiguration()
                   .ReadFrom.Configuration(builder.Configuration)
                    .Enrich.FromLogContext()
                   .Enrich.WithMachineName()
                      .Enrich.WithEnvironmentName()
                   .Enrich.WithExceptionDetails()
                 .CreateLogger();

            builder.Host.UseSerilog();

            // Add services to the container.

            builder.Services.AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            builder.Services.AddMemoryCache();
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy("public-interactions", context =>
                    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            });

            // Only the one Angular UI origin may call the API from a browser (fail closed when unset).
            // Override per environment with Cors__FrontendOrigin.
            var frontendOrigin = builder.Configuration["Cors:FrontendOrigin"]?.Trim().TrimEnd('/');
            if (frontendOrigin == "*") frontendOrigin = null;

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("FrontendOnly", policy =>
                {
                    if (!string.IsNullOrEmpty(frontendOrigin))
                    {
                        // Exactly the verbs and headers the Angular services use; no credentials/cookies.
                        policy.WithOrigins(frontendOrigin)
                              .WithMethods("GET", "POST", "PUT", "DELETE")
                              .WithHeaders("Authorization", "Content-Type");
                    }
                });
            });

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.RequireHttpsMetadata = false;
                    options.TokenValidationParameters = new TokenValidationParameters()
                    {
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                        ValidIssuer = builder.Configuration["Jwt:Issuer"],
                        ValidAudience = builder.Configuration["Jwt:Audience"],
                        ClockSkew = TimeSpan.Zero
                    };

                });

            // Register dependencies
            builder.Services.AddSingleton<IConfiguration>(builder.Configuration);
            builder.Services.AddTransient<RefreshTokenExpiryResolverInfra>(); // Explicitly register resolver
            //builder.Services.AddTransient<ITimeProvider, TimeProvider>(); // Register TimeProvider
           
            // Register AutoMapper profiles for both Application and Infrastructure layers
            builder.Services.AddAutoMapper(cfg =>
            {
                cfg.AddMaps(typeof(ApplicationAssemblyMarker).Assembly); // Scan App.Application assembly
                cfg.AddMaps(typeof(InfraAssemblyMarker).Assembly); // Scan App.Infrastructure assembly
            });

            builder.Services.AddApplication();

            builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("DatabaseConnection")!);
            builder.Services.AddHostedService<PoetryRecommendationTrainer>();
                        builder.Services.AddAiSentiment(builder.Configuration);
            builder.Services.AddHttpClient("writing-ai", client =>
            {
                var seconds = builder.Configuration.GetValue<int?>("AiWriting:TimeoutSeconds") ?? 45;
                if (seconds < 1 || seconds > 600)
                    throw new InvalidOperationException("AiWriting:TimeoutSeconds must be between 1 and 600.");
                client.Timeout = TimeSpan.FromSeconds(seconds);
            }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            //var serviceProvider = builder.Services.BuildServiceProvider();
            //using (var scope = serviceProvider.CreateScope())
            //{
            //    var authService = scope.ServiceProvider.GetService<IAuthService>();
            //    var userService = scope.ServiceProvider.GetService<IUserService>();
            //}

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            //if (app.Environment.IsDevelopment())
            //{
                app.UseSwagger();
                app.UseSwaggerUI();
            //}

            app.UseSerilogRequestLogging();
            app.UseHttpsRedirection();
            app.UseRouting();
            // Reject browser requests from any other site; same-origin requests (e.g. Swagger UI) and non-browser clients send no foreign Origin.
            app.Use(async (context, next) =>
            {
                var origin = context.Request.Headers.Origin.ToString();
                if (!string.IsNullOrEmpty(origin)
                    && !string.Equals(origin.TrimEnd('/'), frontendOrigin, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(origin, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                await next();
            });
            app.UseCors("FrontendOnly");
            app.UseRateLimiter();
            app.UseAuthentication();

            app.UseAuthorization();
            //app.UseCors();


            app.UseMiddleware<CommonResponseMiddleware>();
            app.UseMiddleware<ExceptionHandlingMiddleware>();

            //app.MapControllers();
            app.MapControllers();
            app.Run();
        }
    }
}
