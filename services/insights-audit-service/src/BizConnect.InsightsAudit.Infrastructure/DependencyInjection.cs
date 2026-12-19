using Microsoft.Extensions.Hosting;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding;
using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.Infrastructure.Messaging;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace BizConnect.InsightsAudit.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,IConfiguration config)
    {
        services.AddOwnedDatabase<InsightsAuditDbContext>(options => new InsightsAuditDbContext(options));
        services.AddHostedService<InsightsAuditSeedServiceStartup>();
        services.AddIntegrationRetention<InsightsAuditDbContext>(config, keepInbox: true);
        var connection=config.GetConnectionString("DefaultConnection")??throw new InvalidOperationException("Owned database connection must be configured.");
        if(new Npgsql.NpgsqlConnectionStringBuilder(connection).Database!="insights_audit_db")throw new InvalidOperationException("Insights must use its owned insights_audit_db.");
        services.AddTenantSession();
        services.AddDbContext<InsightsAuditDbContext>((sp, options) => options.UseNpgsql(connection).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddSingleton(TimeProvider.System);
        // Association refreshes the whole service may run at once; others keep their last result until a slot is free.
        services.AddSingleton(_ => new EngagementRefreshGate(Math.Clamp(config.GetValue("EngagementFlags:Refresh:MaxConcurrent", 2), 1, 16)));
        services.AddScoped<EngagementMemberRefresh>();
        services.AddSingleton<IExportFiles>(_=>new LocalExportFiles(config["Exports:Root"]??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BizConnect","InsightsExports")));
        services.AddScoped<IAuditStore, AuditStore>();
        services.AddScoped<IAuditActorNames, BizConnect.InsightsAudit.Infrastructure.External.AuditActorNameClient>();
        services.AddScoped<ReportStore>();
        services.AddScoped<InsightsAuditSeedService>();
        services.AddScoped<IReportStore>(sp => sp.GetRequiredService<ReportStore>());
        services.AddScoped<IExportStore, ExportStore>();
        services.AddScoped<IExportJobStore, ExportJobStore>();
        services.AddSingleton<IExportRenderer, ExportRendering>();
        services.AddSingleton<IExportDiagnostics, ExportDiagnostics>();
        services.AddSingleton(_ => new ExportOptions(
            ExportLimit(config, "Exports:MaxOutstandingPerAccount", 10, 1, 1000),
            ExportLimit(config, "Exports:MaxAuditRows", 200000, 1, 1000000),
            ExportLimit(config, "Exports:LifetimeMinutes", 10080, 1, 10080)));
        services.AddScoped<IEngagementRiskStore, EngagementRiskStore>();
        services.AddSingleton<IAuditRefresh,AuditRefresh>();
        services.AddHttpClient<IInsightsPackagePolicy,PlatformPackagePolicy>(c=>c.Timeout=TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false}).RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<IEngagementTenantMembers,CompanyEngagementMembers>();
        services.AddSingleton(sp => new EngagementRosterCache(sp.GetRequiredService<TimeProvider>(),
            TimeSpan.FromSeconds(Math.Clamp(config.GetValue("EngagementFlags:RosterCacheSeconds", 30), 0, 300))));
        // Members read at once during an evaluation (owner services see at most this many concurrent reads per run).
        services.AddSingleton(new EngagementEvaluationOptions(Math.Clamp(config.GetValue("EngagementFlags:Evaluation:MaxParallelReads", 4), 1, 16)));
        services.AddScoped<IEngagementRenewalOutcomes,CompanyEngagementRenewalOutcomes>();
        services.AddScoped<IEngagementNarrativeJobs,EngagementNarrativeJobs>();
        services.AddSingleton<EngagementNarrativeWakeup>();
        services.AddScoped<IEngagementAssessmentFacts, EngagementAssessmentFacts>();
        services.AddScoped<IMemberOpportunities, OwnerMemberOpportunities>();
        services.AddScoped<IEngagementFlagStore, EngagementFlagStore>();
        services.AddScoped<IEngagementScheduleStore, EngagementScheduleStore>();
        services.AddScoped<IEngagementTenantSettingsStore, EngagementTenantSettingsStore>();
        services.AddScoped<IEngagementTrainingSource>(sp => (EngagementFlagStore)sp.GetRequiredService<IEngagementFlagStore>());
        services.AddHttpClient<IEngagementClassifier, AiEngagementClassifier>(c => c.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient<IEngagementAlerts, EngagementAlertNotifier>(c => c.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient<IEngagementNarrative, AiEngagementNarrative>(c =>
        {
            var seconds = config.GetValue<double>("AiNarrative:TimeoutSeconds", 180);
            if (!double.IsFinite(seconds) || seconds is <= 0 or > 300)
                throw new InvalidOperationException("AiNarrative:TimeoutSeconds must be greater than 0 and at most 300.");
            c.Timeout = TimeSpan.FromSeconds(seconds); c.MaxResponseContentBufferSize = 1048576;
        })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient<OwnerProjectionSync>(c=>c.Timeout=TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
        services.AddHostedService<ExportWorker>();
        services.AddHostedService<OwnerSyncWorker>();
        services.AddHostedService<EngagementNarrativeWorker>();
        services.AddHostedService<EngagementFlagWorker>();
        services.AddHealthChecks().AddCheck<DatabaseReadiness>("owned_database",tags:["ready"]);
        return services;
    }
    private static int ExportLimit(IConfiguration config, string key, int fallback, int min, int max)
    {
        if (config[key] is not { } raw) return fallback;
        BizConnect.InsightsAudit.Domain.Rules.ReportingRules.Require(int.TryParse(raw, out var value) && value >= min && value <= max,
            "EXPORT_CONFIGURATION_INVALID", BizConnect.InsightsAudit.Domain.Rules.InsightsFailureKind.Unavailable);
        return value;
    }

}
