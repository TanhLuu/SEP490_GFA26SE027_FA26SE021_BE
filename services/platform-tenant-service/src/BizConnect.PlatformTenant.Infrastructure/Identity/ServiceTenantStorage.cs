using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Integration;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

/// <summary>Asks every service that keeps association data in its own schema to make the association's storage ready
/// before activation. Each is enabled by <c>PlatformIntegration:{Name}Storage:Enabled</c> and then needs this
/// platform's public key (<c>PlatformServiceAuthentication</c>). The first service that is not ready stops activation;
/// the integration worker and the admin action retry, and services already ready answer immediately.</summary>
public sealed class ServiceTenantStorage(PlatformMachineClient client, IConfiguration configuration) : ITenantStorageProvisioner
{
    public static readonly (string Name, string Scope)[] Services =
    [
        ("Community", "community.tenant-storage.manage"),
        ("Company", "company.tenant-storage.manage"),
        ("Ai", "ai.tenant-storage.manage"),
        ("Notification", "notification.tenant-storage.manage")
    ];

    private bool Enabled(string name) => configuration.GetValue($"PlatformIntegration:{name}Storage:Enabled", false);

    private static string Path(Guid tenantId) => $"api/internal/tenant-storage/{tenantId:D}";

    public async Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        foreach (var (name, scope) in Services)
        {
            if (!Enabled(name)) continue;
            var result = await client.SendAsync(name, HttpMethod.Post, Path(tenantId), tenantId, scope, null, cancellationToken);
            if (!result.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String
                || status.GetString() is not ("READY" or "SHARED"))
                throw new HttpRequestException($"{name} storage is not ready.", null, HttpStatusCode.ServiceUnavailable);
        }
    }

    public async Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var states = new List<TenantStorageServiceStatus>();
        foreach (var (name, scope) in Services)
        {
            if (!Enabled(name)) { states.Add(new(name, "DISABLED", null, null, null, null)); continue; }
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                var result = await client.SendAsync(name, HttpMethod.Get, Path(tenantId), tenantId, scope, null, timeout.Token);
                states.Add(new(name, Text(result, "status") ?? "UNREACHABLE", Text(result, "schemaVersion", "schema_version"),
                    Text(result, "latestVersion", "latest_version"), Text(result, "failureCode", "failure_code"),
                    Text(result, "updatedAt", "updated_at") is { } at && DateTimeOffset.TryParse(at, out var updated) ? updated : null));
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or InvalidOperationException or JsonException
                && !cancellationToken.IsCancellationRequested)
            {
                // Only a safe category reaches the Super Admin; transport and response details stay out.
                states.Add(new(name, "UNREACHABLE", null, null, error is HttpRequestException { StatusCode: { } code } ? $"HTTP_{(int)code}" : null, null));
            }
        }
        return states;
    }

    /// <summary>The first present property among the service's casing variants, as text (numbers included).</summary>
    private static string? Text(JsonElement json, params string[] names)
    {
        if (json.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in names)
            if (json.TryGetProperty(name, out var value))
                return value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    _ => null
                };
        return null;
    }
}
