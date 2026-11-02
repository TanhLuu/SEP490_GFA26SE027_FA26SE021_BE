using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.Contracts.Platform.V1;
using Grpc.Core;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class PlatformVotingClient(CommunityPrivateClient client, IHttpContextAccessor accessor) : IVotingFeatureGate
{
    public async Task<bool> IsEnabledAsync(Guid tenant, CancellationToken ct)
    {
        try
        {
            var(endpoint, token) = client.GetGrpcContext(tenant, "platform-tenant-service");
            using var channel = client.Channel(endpoint);
            var grpcClient = new PlatformCapabilityService.PlatformCapabilityServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {token}"}
            };
            var correlation = CommunityHttp.Correlation(accessor);
            if (!string.IsNullOrEmpty(correlation))
                headers.Add("x-correlation-id", correlation);
            var res = await grpcClient.GetVotingCapabilityAsync(new GetCapabilityRequest { TenantId = tenant.ToString("D") }, headers, deadline: client.Deadline, cancellationToken: ct);
            if (Guid.Parse(res.TenantId) != tenant || res.CapabilityCode != "VOTING" || !DateTimeOffset.TryParse(res.EvaluatedAt, out _))
                throw new ExternalDependencyUnavailableException();
            return res.IsEnabled;
        }
        catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
            using var json = await client.ReadAsync(tenant, "platform-tenant-service", $"api/internal/community/tenants/{tenant:D}/capabilities/voting", null, ct);
            try
            {
                var root = json.RootElement;
                if (root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("capabilityCode").GetString() != "VOTING" || !root.GetProperty("evaluatedAt").TryGetDateTimeOffset(out _))
                    throw new ExternalDependencyUnavailableException();
                return root.GetProperty("isEnabled").GetBoolean();
            }
            catch (Exception e)when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                throw new ExternalDependencyUnavailableException();
            }
        }
        catch (RpcException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
