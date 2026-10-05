using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<PlatformTenantDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPlatformCatalogRepository, PlatformCatalogRepository>();
        services.AddScoped<IAssociationRegistrationRepository, AssociationRegistrationRepository>();
        services.AddScoped<IIamAccountService, DeferredIamAccountService>();
        var iamOptions = new IamGrpcOptions
        {
            Address = configuration[$"{IamGrpcOptions.SectionName}:Address"] ?? string.Empty,
            TimeoutSeconds = ReadInt(
                configuration,
                $"{IamGrpcOptions.SectionName}:TimeoutSeconds",
                10)
        };
        var outboxOptions = new OutboxProcessorOptions
        {
            LeaseSeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:LeaseSeconds", 30),
            Enabled = ReadBool(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:Enabled",
                false),
            BatchSize = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:BatchSize",
                20),
            PollingDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:PollingDelaySeconds",
                10),
            MaxRetryCount = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:MaxRetryCount",
                8),
            BaseRetryDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:BaseRetryDelaySeconds",
                5),
            MaxRetryDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:MaxRetryDelaySeconds",
                900)
        };
        if (iamOptions.TimeoutSeconds is < 1 or > 120
            || outboxOptions.LeaseSeconds <= iamOptions.TimeoutSeconds + OutboxProcessorOptions.LeaseSafetyMarginSeconds
            || outboxOptions.LeaseSeconds > 3600
            || outboxOptions.BatchSize is < 1 or > 200
            || outboxOptions.PollingDelaySeconds is < 1 or > 3600
            || outboxOptions.MaxRetryCount is < 1 or > 100
            || outboxOptions.BaseRetryDelaySeconds is < 1 or > 3600
            || outboxOptions.MaxRetryDelaySeconds < outboxOptions.BaseRetryDelaySeconds
            || (outboxOptions.Enabled
                && !Uri.TryCreate(iamOptions.Address, UriKind.Absolute, out _)))
        {
            throw new InvalidOperationException(
                "IamGrpc and OutboxProcessor configuration is invalid.");
        }

        services.AddSingleton<IOptions<IamGrpcOptions>>(Options.Create(iamOptions));
        services.AddSingleton<IOptions<OutboxProcessorOptions>>(Options.Create(outboxOptions));
        services.AddSingleton<IIamTenantAccessService, IamTenantAccessGrpcClient>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddSingleton<ITenantIdentityGenerator, TenantIdentityGenerator>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IPlatformListQueries, PlatformListQueries>();
        services.AddScoped<ITenantActivationRepository, TenantActivationRepository>();
        services.AddScoped<ITenantWorkspaceRepository, TenantWorkspaceRepository>();
        services.AddScoped<IOutboxMessageRepository, OutboxMessageRepository>();
        services.AddScoped<ITenantOperationsRepository, TenantOperationsRepository>();
        services.AddScoped<ISupportRepository, SupportRepository>();
        services.AddScoped<IOutboxDispatcher, IamOutboxDispatcher>();
        services.AddHostedService<IamOutboxBackgroundService>();
        services.AddHostedService<SubscriptionTermWorker>();
        var defaultTimezone = configuration["TenantDefaults:Timezone"];
        var defaultLocale = configuration["TenantDefaults:Locale"];
        if (string.IsNullOrWhiteSpace(defaultTimezone)
            || defaultTimezone.Length > 50
            || string.IsNullOrWhiteSpace(defaultLocale)
            || defaultLocale.Length > 20)
        {
            throw new InvalidOperationException(
                "TenantDefaults:Timezone and TenantDefaults:Locale must be configured within their length limits.");
        }

        services.AddSingleton(new TenantDefaults(defaultTimezone, defaultLocale));
        return services;
    }

    private static int ReadInt(IConfiguration configuration, string key, int defaultValue) =>
        int.TryParse(configuration[key], out var value) ? value : defaultValue;

    private static bool ReadBool(IConfiguration configuration, string key, bool defaultValue) =>
        bool.TryParse(configuration[key], out var value) ? value : defaultValue;
}

