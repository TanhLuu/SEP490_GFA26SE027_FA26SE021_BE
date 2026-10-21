using BizConnect.Caching;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CommunityEvent.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<CommunityEventDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp));
        services.AddScoped<IntegrationRepository>();
        services.AddScoped<Application.Content.IContentRepository, ContentRepository>();
        services.AddScoped<Application.Content.IArticleWorkspaceStore, ArticleWorkspaceStore>();
        services.AddScoped<Application.Surveys.ISurveyRepository, SurveyRepository>();
        services.AddScoped<Application.Voting.IVotingRepository, VotingRepository>();
        services.AddScoped<Application.Events.IEventRepository, EventRepository>();
        services.AddScoped<Application.CheckIn.ICheckInRepository, CheckInRepository>();
        services.AddScoped<Application.Integration.IInboxRepository>(sp => sp.GetRequiredService<IntegrationRepository>());
        services.AddScoped<Application.Integration.IOutboxRepository>(sp => sp.GetRequiredService<IntegrationRepository>());
        services.AddScoped<Application.Integration.ICommunityUnitOfWork>(sp => sp.GetRequiredService<CommunityEventDbContext>());
        services.AddScoped<BizConnect.CommunityEvent.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        services.AddScoped<BizConnect.CommunityEvent.Application.Insights.IEngagementSignalReader,Persistence.EngagementSignalReader>();
        services.AddScoped<BizConnect.CommunityEvent.Application.PublicLanding.IPublicLandingReader,Persistence.PublicLandingReader>();
        return services;
    }
}

