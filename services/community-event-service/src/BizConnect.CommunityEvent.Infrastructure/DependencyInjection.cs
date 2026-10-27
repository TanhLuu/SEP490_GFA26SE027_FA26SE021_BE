using BizConnect.Persistence;
using BizConnect.Storage;
using BizConnect.Caching;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CommunityEvent.Infrastructure;

public static class CommunityTenantCutover
{
    private static readonly string[] Messages = ["outbox_messages", "inbox_messages"];

    /// <summary>All Community tables are association data; integration messages belong through their payload tenant.</summary>
    public static TenantCutoverModel Model()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var tables = db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Distinct().Where(t => !Messages.Contains(t)).ToArray();
        return new(tables, [new("outbox_messages", "payload", $"status = '{BizConnect.CommunityEvent.Domain.OutboxStatus.PENDING}'"), new("inbox_messages", "payload")]);
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPrivateFileStorage();
        services.AddScoped(sp => new PrivateFileCutover<CommunityEventDbContext>(sp.GetRequiredService<CommunityEventDbContext>(), sp.GetRequiredService<IPrivateFileStorage>(), new[] { new PrivateFileTable("article_files","file_id","tenant_id","article") }));
        services.AddIntegrationRetention<CommunityEventDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        var storage = new TenantSchemaSettings(TenantSchemaNames.Mode(configuration));
        services.AddSingleton(storage);
        // Registry reads use their own small pool: they run while EF opens a connection and must not recurse into it.
        services.AddSingleton(sp => TenantSchemaRegistry.Create(connectionString, sp.GetService<TimeProvider>() ?? TimeProvider.System,
            "public.community_tenant_schemas", "community-tenant-registry"));
        services.AddSingleton<ITenantSchemaLookup>(sp => sp.GetRequiredService<TenantSchemaRegistry>());
        // Every Community table belongs to an association, so service-wide work keeps public (registry, health checks).
        services.AddSingleton<ITenantSearchPath>(sp => new SchemaTenantSearchPath(storage.Mode, sp.GetRequiredService<TenantSchemaRegistry>(), "public"));
        // Association schemas replay every Community migration.
        services.AddSingleton(sp => new TenantSchemaProvisioner(connectionString, sp.GetRequiredService<TenantSchemaRegistry>(),
            (connection, schema) => new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(connection, schema)),
            "community-tenant-schema"));
        services.AddSingleton(sp => new TenantSchemaCutover(sp.GetRequiredService<TenantSchemaRegistry>(), sp.GetRequiredService<TenantSchemaProvisioner>(),
            CommunityTenantCutover.Model()));
        services.AddSingleton<TenantWorkScopes>();
        services.AddSingleton<TenantFanOut>();
        services.AddTenantSession();
        services.AddDbContext<CommunityEventDbContext>((sp, options) =>
            options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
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

