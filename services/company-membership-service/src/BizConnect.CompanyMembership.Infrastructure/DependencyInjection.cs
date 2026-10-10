using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CompanyMembership.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<CompanyMembershipDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<Application.Business.ICompanyStore, Business.CompanyStore>();
        services.AddScoped<Application.Business.MembershipQuotaGuard>();
        services.AddScoped<Application.Business.IPlatformMembershipQuota>(provider =>
            new Business.PlatformMembershipQuotaClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>(),
                provider.GetService<Microsoft.AspNetCore.Http.IHttpContextAccessor>()?.HttpContext?.Request.Headers["X-Correlation-ID"].ToString()));
        services.AddSingleton<Application.Business.IDocumentStorage, Business.DevelopmentDocumentStorage>();
        services.AddScoped<Application.Features.Community.Queries.ICommunityLookupReader, Business.CommunityLookupReader>();
        services.AddScoped<Application.Business.IAiMembershipSnapshotSource, Business.AiMembershipSnapshotSource>();
        services.AddScoped<Application.Business.AiContextSync>();
        services.AddScoped<Application.Business.IAiMembershipProjectionClient>(provider =>
            new Business.AiMembershipProjectionClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(Delivery.RabbitMqOptions.Read(configuration));
        services.AddSingleton<Delivery.RabbitMqConnection>();
        services.AddSingleton<Delivery.BillingInboxConsumer>();
        services.AddHostedService<Delivery.BillingInboxWorker>();
        services.AddSingleton<Business.JwtIamCompanyOwnerCredentials>();
        services.AddScoped<Application.Business.IIamCompanyOwnerClient>(provider =>
            new Business.IamCompanyOwnerClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 },
            provider.GetRequiredService<Business.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<Application.Business.ICompanyOwnerLookup>(provider =>
            new Business.IamCompanyOwnerLookup(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 },
            provider.GetRequiredService<Business.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<Application.Business.IMembershipInvitationEmail>(provider =>
            new Business.NotificationMembershipInvitationClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>()));
        services.AddScoped<Delivery.MembershipInvitationEmailDispatcher>();
        services.AddScoped<Application.Business.IMembershipInvitationDelivery>(provider => provider.GetRequiredService<Delivery.MembershipInvitationEmailDispatcher>());
        services.AddHostedService<Delivery.MembershipInvitationEmailWorker>();
        services.AddScoped<Delivery.CompanyOwnerOutboxDispatcher>();
        services.AddHostedService<Delivery.CompanyOwnerOutboxWorker>();
        services.AddHealthChecks().AddCheck<Delivery.CompanyReadiness>("company_readiness", tags: ["ready"]);
        services.AddSingleton<Application.Business.IBillingCallCredentials, Business.JwtBillingCallCredentials>();
        services.AddScoped<Application.Business.IBillingMembershipFeeClient>(provider =>
            new Business.BillingMembershipFeeClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 },
            provider.GetRequiredService<Application.Business.IBillingCallCredentials>(), configuration["BillingApi:BaseUrl"], configuration["BillingApi:AllowedAuthority"]));
        services.AddSingleton<Application.Business.ITargetTenantValidation, Identity.UnverifiedTargetTenantValidation>();
        services.AddSingleton<Application.Business.IIamIdentity>(_ =>
            new Identity.IamHttpIdentity(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 262144 }, configuration["IamApi:BaseUrl"], configuration));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.B2B.IB2BSnapshotReader, BizConnect.CompanyMembership.Infrastructure.Business.B2BSnapshotReader>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        return services;
    }
}

