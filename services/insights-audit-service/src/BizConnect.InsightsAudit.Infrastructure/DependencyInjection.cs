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
        services.AddDbContext<InsightsAuditDbContext>(options=>options.UseNpgsql(connection));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IExportFiles>(_=>new LocalExportFiles(config["Exports:Root"]??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BizConnect","InsightsExports")));
        services.AddScoped<IReportingStore,ReportingStore>();
        services.AddSingleton<IPlatformAuditRefresh,Integration.PlatformAuditRefresh>();
        services.AddHttpClient<IInsightsPackagePolicy,Integration.PlatformPackagePolicy>(c=>c.Timeout=TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false}).RedactLoggedHeaders(["Authorization"]);
        services.AddHttpClient<IEngagementAnalyzer,Integration.AiEngagementAnalyzer>(c=>c.Timeout=TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
        services.AddHttpClient<Integration.OwnerProjectionSync>(c=>c.Timeout=TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});return services;
    }
}
