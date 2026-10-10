using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class PlatformPackagePolicy(CommunityPrivateClient client, TimeProvider clock) : ICommunityPackagePolicy
{
    public async Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        if (code is not ("EVENT_CREATION" or "SURVEYS" or "AI_ACCESS")) throw new ForbiddenException();
        using var body = await client.ReadAsync(tenant, "platform-tenant-service",
            $"api/internal/package-capabilities/tenants/{tenant:D}/{code}", null, ct, 16384);
        try
        {
            var r = body.RootElement;
            var at = r.GetProperty("evaluatedAt").GetDateTimeOffset();
            var until = r.GetProperty("validUntil").GetDateTimeOffset();
            var now = clock.GetUtcNow();
            if (r.GetProperty("tenantId").GetGuid() != tenant || r.GetProperty("code").GetString() != code
                || at > now.AddSeconds(15) || until <= at || until > at.AddSeconds(10) || now >= until)
                throw new ExternalDependencyUnavailableException();
            if (!r.GetProperty("isEnabled").GetBoolean()) throw new ForbiddenException();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        { throw new ExternalDependencyUnavailableException(); }
    }
}
