using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Infrastructure.External;
/// <summary>Asks every service that keeps association data in its own schema to make the association's storage ready
/// before activation (each trusts this platform's public key, <c>PlatformServiceAuthentication</c>). Association data
/// always lives in the association's own schema, so every service is asked. The first service not ready stops activation;
/// the integration worker and the admin action retry, and services already ready answer immediately.</summary>
public sealed class ServiceTenantStorage(PlatformMachineClient client) : ITenantStorageProvisioner
{
    public static readonly (string Name, string Scope)[] Services = [("Community", "community.tenant-storage.manage"), ("Company", "company.tenant-storage.manage"), ("Ai", "ai.tenant-storage.manage"), ("Notification", "notification.tenant-storage.manage")];
    private static string Path(Guid tenantId) => $"api/internal/tenant-storage/{tenantId:D}";
    public async Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        foreach (var(name, scope)in Services)
        {
            var result = await client.SendAsync(name, HttpMethod.Post, Path(tenantId), tenantId, scope, null, cancellationToken);
            if (!result.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String || status.GetString() != "READY")
                throw new HttpRequestException($"{name} storage is not ready.", null, HttpStatusCode.ServiceUnavailable);
        }
    }

    /// <summary>Read-only, so the services are asked together: one slow service no longer delays the others' answers.
    /// The result keeps the order of <see cref="Services"/>.</summary>
    public async Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await Task.WhenAll(Services.Select(service => StatusOfAsync(service.Name, service.Scope, tenantId, cancellationToken)));

    private async Task<TenantStorageServiceStatus> StatusOfAsync(string name, string scope, Guid tenantId, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var result = await client.SendAsync(name, HttpMethod.Get, Path(tenantId), tenantId, scope, null, timeout.Token);
            return new(name, Text(result, "status") ?? "UNREACHABLE", Text(result, "failureCode", "failure_code"));
        }
        catch (Exception error)when (error is HttpRequestException or OperationCanceledException or InvalidOperationException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            // Only a safe category reaches the Super Admin; transport and response details stay out.
            return new(name, "UNREACHABLE", error is HttpRequestException { StatusCode: { } code } ? $"HTTP_{(int)code}" : null);
        }
    }

    /// <summary>The first present property among the service's casing variants, as text (numbers included).</summary>
    private static string? Text(JsonElement json, params string[] names)
    {
        if (json.ValueKind != JsonValueKind.Object)
            return null;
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
