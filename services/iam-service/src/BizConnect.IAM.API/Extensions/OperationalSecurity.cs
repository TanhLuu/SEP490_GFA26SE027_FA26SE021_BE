using BizConnect.Http;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Security;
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
        services.AddTrustedProxies(configuration);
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
            return HealthCheckResult.Healthy();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception) { return HealthCheckResult.Unhealthy("IAM dependencies unavailable."); }
    }
    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
