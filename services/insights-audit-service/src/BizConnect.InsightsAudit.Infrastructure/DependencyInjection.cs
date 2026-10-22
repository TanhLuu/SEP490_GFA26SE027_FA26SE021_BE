using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace BizConnect.InsightsAudit.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,IConfiguration config)
    {
        var connection=config.GetConnectionString("DefaultConnection")??throw new InvalidOperationException("Owned database connection must be configured.");
        if(new Npgsql.NpgsqlConnectionStringBuilder(connection).Database!="insights_audit_db")throw new InvalidOperationException("Insights must use its owned insights_audit_db.");
        services.AddTenantSession();
        services.AddDbContext<InsightsAuditDbContext>((sp, options) => options.UseNpgsql(connection).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IExportFiles>(_=>new LocalExportFiles(config["Exports:Root"]??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BizConnect","InsightsExports")));
        services.AddScoped<IReportingStore,ReportingStore>();
        services.AddSingleton<IAuditRefresh,Integration.AuditRefresh>();
        services.AddHttpClient<IInsightsPackagePolicy,Integration.PlatformPackagePolicy>(c=>c.Timeout=TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false}).RedactLoggedHeaders(["Authorization"]);
        // Activity scoring uses only supported owner-measured signals; renewal is reported separately.
        services.AddHttpClient<IEngagementAnalyzer,Integration.PolicyEngagementAnalyzer>(c=>c.Timeout=TimeSpan.FromSeconds(20)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
        services.AddScoped<EngagementPolicyStore>();
        services.AddScoped<IEngagementPolicyStore>(sp=>sp.GetRequiredService<EngagementPolicyStore>());
        services.AddScoped<IEngagementSignalSources>(sp=>sp.GetRequiredService<EngagementPolicyStore>());
        services.AddHttpClient<IHighRiskNotifier,Integration.HighRiskNotifier>(c=>c.Timeout=TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}).RedactLoggedHeaders(["X-Insights-Delivery-Credential"]);
        services.AddScoped<IEngagementMemberSource,Integration.CompanyEngagementMembers>();
        services.AddScoped<EngagementRiskRunner>();
        services.AddScoped<IEngagementNarrativeJobs,EngagementNarrativeJobs>();
        services.AddScoped<EngagementNarrativeJobRunner>();
        services.AddSingleton<EngagementNarrativeWakeup>();
        services.AddScoped<IEngagementRiskSnapshot, EngagementRiskSnapshot>();
        services.AddScoped<EngagementAutomation>();
        services.AddHttpClient<IEngagementNarrative, Integration.AiEngagementNarrative>(c =>
        {
            var seconds = config.GetValue<double>("AiNarrative:TimeoutSeconds", 180);
            if (!double.IsFinite(seconds) || seconds is <= 0 or > 300)
                throw new InvalidOperationException("AiNarrative:TimeoutSeconds must be greater than 0 and at most 300.");
            c.Timeout = TimeSpan.FromSeconds(seconds); c.MaxResponseContentBufferSize = 1048576;
        })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient<Integration.OwnerProjectionSync>(c=>c.Timeout=TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});return services;
    }
}
