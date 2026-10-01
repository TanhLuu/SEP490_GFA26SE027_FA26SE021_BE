using System.Net;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Explicit origin/proxy trust; empty defaults trust no cross-origin browser or forwarded header.</summary>
public static class OperationalSecurity
{
    public static void AddOperationalSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (origins.Any(x => !Uri.TryCreate(x, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
            || uri.GetLeftPart(UriPartial.Authority) != x || x.Contains('*')))
            throw new InvalidOperationException("CORS origins must be explicit HTTP(S) origins.");
        services.AddCors(options => options.AddPolicy("iam", policy =>
        {
            if (origins.Length != 0) policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader().WithExposedHeaders("X-Correlation-ID");
        }));
        var proxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
        if (proxies.Any(x => !IPAddress.TryParse(x, out _)))
            throw new InvalidOperationException("Known proxies must be IP addresses.");
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardLimit = 1;
            options.KnownNetworks.Clear(); options.KnownProxies.Clear();
            foreach (var proxy in proxies) options.KnownProxies.Add(IPAddress.Parse(proxy));
            // Never enable forwarding with empty trust lists: the framework would then trust every sender.
            options.ForwardedHeaders = proxies.Length == 0 ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });
        services.AddHealthChecks().AddCheck<IamReadinessCheck>("iam-readiness", tags: ["ready"]);
    }
}

/// <summary>Read-only dependency checks; liveness bypasses these. Diagnostics deliberately omit provider details.</summary>
public sealed class IamReadinessCheck(IServiceScopeFactory scopes) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<IAMDbContext>();
            if (!await db.Database.CanConnectAsync(cancellationToken)
                || (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                || db.Database.HasPendingModelChanges()) return HealthCheckResult.Unhealthy("IAM persistence unavailable.");
            if (!db.Database.GetMigrations().ToHashSet(StringComparer.Ordinal)
                .SetEquals(await db.Database.GetAppliedMigrationsAsync(cancellationToken)))
                return HealthCheckResult.Unhealthy("IAM schema incompatible.");
            // A query against each model table detects missing tables/columns even if migration history was tampered with.
            await db.Database.OpenConnectionAsync(cancellationToken);
            foreach (var entity in db.Model.GetEntityTypes())
            {
                var table = entity.GetTableName()!;
                var columns = entity.GetProperties().Select(p => Quote(p.GetColumnName()));
                await using var command = db.Database.GetDbConnection().CreateCommand();
                // Identifiers come exclusively from EF model metadata, are quoted, and never include request input.
                command.CommandText = $"SELECT {string.Join(',', columns)} FROM {Quote(table)} LIMIT 0";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            _ = services.GetRequiredService<IRsaSigningKeys>().PrivateKey;
            if (!services.GetRequiredService<MfaEncryptionOptions>().IsValid()) return HealthCheckResult.Unhealthy("IAM encryption unavailable.");
            if (services.GetRequiredService<MessagingOptions>().Enabled && !services.GetRequiredService<IIntegrationEventPublisher>().IsConfigured)
                return HealthCheckResult.Unhealthy("IAM messaging unavailable.");
            return HealthCheckResult.Healthy();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception) { return HealthCheckResult.Unhealthy("IAM dependencies unavailable."); }
    }
    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
