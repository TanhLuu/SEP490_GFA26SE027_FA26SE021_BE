using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Voting;
namespace BizConnect.CommunityEvent.API.Integration;
public sealed class PlatformVotingClient(CommunityPrivateClient client) : IVotingFeatureGate
{
    public async Task<bool> IsEnabledAsync(Guid tenant, CancellationToken ct)
    {
        using var json = await client.ReadAsync(tenant, "platform-tenant-service", $"api/internal/community/tenants/{tenant:D}/capabilities/voting", null, ct);
        try
        {
            var root = json.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("capabilityCode").GetString() != "VOTING"
                || !root.GetProperty("evaluatedAt").TryGetDateTimeOffset(out _)) throw new ExternalDependencyUnavailableException();
            return root.GetProperty("isEnabled").GetBoolean();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw new ExternalDependencyUnavailableException(); }
    }
}
