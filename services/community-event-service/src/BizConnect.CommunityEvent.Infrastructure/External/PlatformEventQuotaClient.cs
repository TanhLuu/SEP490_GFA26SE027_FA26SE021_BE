using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class PlatformEventQuotaClient(CommunityPrivateClient client, TimeProvider clock) : IEventQuotaPolicy
{
    public async Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct)
    {
        using var body = await client.ReadAsync(tenant, "platform-tenant-service", $"api/internal/quotas/tenants/{tenant:D}/EVENTS_PER_MONTH", null, ct, 16384);
        try
        {
            var root = body.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("code").GetString() != "EVENTS_PER_MONTH" || !root.GetProperty("evaluatedAt").TryGetDateTimeOffset(out var at) || !root.GetProperty("validUntil").TryGetDateTimeOffset(out var until) || at > clock.GetUtcNow().AddSeconds(1) || until <= clock.GetUtcNow() || until <= at || until - at > TimeSpan.FromSeconds(10))
                throw new ExternalDependencyUnavailableException();
            if (!root.GetProperty("operational").GetBoolean())
                throw new ForbiddenException();
            var limit = root.GetProperty("limitValue");
            if (limit.ValueKind == JsonValueKind.Null)
                return null;
            if (!limit.TryGetDecimal(out var value) || value < 0 || value != decimal.Truncate(value))
                throw new ExternalDependencyUnavailableException();
            return value;
        }
        catch (Exception error)when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
