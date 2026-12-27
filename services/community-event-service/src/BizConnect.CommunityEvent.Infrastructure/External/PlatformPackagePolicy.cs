using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class PlatformPackagePolicy(CommunityPrivateClient client, TimeProvider clock, ConcurrentTenantStatusReads? concurrent = null) : ICommunityPackagePolicy
{
    private readonly Dictionary<Guid, Task<(string Status, bool Operational)>> states = [];

    public Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct) => concurrent is null
        ? ReadTenantStatusAsync(tenant, ct)
        : concurrent.ReadAsync(tenant, () => ReadTenantStatusAsync(tenant, ct), ct);

    private async Task<string> ReadTenantStatusAsync(Guid tenant, CancellationToken ct) => (await ReadStandingAsync(tenant, false, ct)).Status;

    public Task<TenantStanding> StandingAsync(Guid tenant, CancellationToken ct) => ReadStandingAsync(tenant, true, ct);

    private async Task<TenantStanding> ReadStandingAsync(Guid tenant, bool interruptions, CancellationToken ct)
    {
        using var body = await client.ReadCommunityTenantStatusAsync(tenant, interruptions, ct);
        try
        {
            var root = body.RootElement;
            var at = root.GetProperty("evaluatedAt").GetDateTimeOffset();
            var until = root.GetProperty("validUntil").GetDateTimeOffset();
            var now = clock.GetUtcNow();
            if (root.GetProperty("tenantId").GetGuid() != tenant || at > now.AddSeconds(15)
                || until <= at || until > at.AddSeconds(10) || now >= until)
                throw new ExternalDependencyUnavailableException();
            var status = root.GetProperty("tenantStatus").GetString();
            if (status is not ("ACTIVE" or "SUSPENDED" or "PENDING" or "PROVISIONING" or "CLOSING" or "CLOSED" or "NOT_FOUND"))
                throw new ExternalDependencyUnavailableException();
            // An answer without the asked history is no answer: the caller must not take it for "never interrupted".
            if (!interruptions)
                return new(status, []);
            return new(status, root.GetProperty("interruptions").EnumerateArray().Select(x => new TenantInterruption(x.GetProperty("from").GetDateTimeOffset(),
                x.GetProperty("to") is { ValueKind: not JsonValueKind.Null } to ? to.GetDateTimeOffset() : null)).ToArray(),
                root.GetProperty("lastClosedAt") is { ValueKind: not JsonValueKind.Null } closed ? closed.GetDateTimeOffset() : null);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    public async Task RequireOperationalAsync(Guid tenant, CancellationToken ct)
    {
        var state = await StateAsync(tenant, ct);
        if (state.Status != "ACTIVE")
            throw new ForbiddenException("TENANT_NOT_ACTIVE");
        // The association is open but its platform package is not: the same code as the other services.
        if (!state.Operational)
            throw new ForbiddenException("PLATFORM_OPERATIONAL_ACCESS_DENIED");
    }

    private Task<(string Status, bool Operational)> StateAsync(Guid tenant, CancellationToken ct)
    {
        if (!states.TryGetValue(tenant, out var state))
            states[tenant] = state = ReadStateAsync(tenant, ct);
        return state;
    }

    private async Task<(string Status, bool Operational)> ReadStateAsync(Guid tenant, CancellationToken ct)
    {
        using var body = await client.ReadCommunityOperationalAsync(tenant, ct);
        try
        {
            var root = body.RootElement;
            var at = root.GetProperty("evaluatedAt").GetDateTimeOffset();
            var until = root.GetProperty("validUntil").GetDateTimeOffset();
            if (root.GetProperty("tenantId").GetGuid() != tenant || at > clock.GetUtcNow().AddSeconds(15) || until <= at || until > at.AddSeconds(10) || clock.GetUtcNow() >= until)
                throw new ExternalDependencyUnavailableException();
            var status = root.GetProperty("tenantStatus").GetString();
            if (status is not ("ACTIVE" or "SUSPENDED" or "PENDING" or "PROVISIONING" or "CLOSING" or "CLOSED" or "NOT_FOUND"))
                throw new ExternalDependencyUnavailableException();
            return (status, root.GetProperty("operational").GetBoolean());
        }
        catch (Exception error)when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    public async Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        if (code is not ("EVENT_CREATION" or "SURVEYS"))
            throw new ForbiddenException();
        using var body = await client.ReadAsync(tenant, "platform-tenant-service", $"api/internal/package-capabilities/tenants/{tenant:D}/{code}", null, ct, 16384);
        try
        {
            var r = body.RootElement;
            var at = r.GetProperty("evaluatedAt").GetDateTimeOffset();
            var until = r.GetProperty("validUntil").GetDateTimeOffset();
            var now = clock.GetUtcNow();
            if (r.GetProperty("tenantId").GetGuid() != tenant || r.GetProperty("code").GetString() != code || at > now.AddSeconds(15) || until <= at || until > at.AddSeconds(10) || now >= until)
                throw new ExternalDependencyUnavailableException();
            if (!r.GetProperty("isEnabled").GetBoolean())
                throw new ForbiddenException();
        }
        catch (Exception e)when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
