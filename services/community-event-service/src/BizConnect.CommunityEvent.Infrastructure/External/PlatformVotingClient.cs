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
            var(endpoint, token) = client.GetVotingCapabilityContext(tenant);
            using var channel = client.Channel(endpoint);
            var grpcClient = new PlatformCapabilityService.PlatformCapabilityServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {token}"}
            };
            // The lifecycle sweep asks outside any request: there is nothing to correlate with.
            if (accessor.HttpContext is not null)
                headers.Add("x-correlation-id", CommunityHttp.Correlation(accessor));
            var res = await grpcClient.GetVotingCapabilityAsync(new GetCapabilityRequest { TenantId = tenant.ToString("D") }, headers, deadline: client.Deadline, cancellationToken: ct);
            if (Guid.Parse(res.TenantId) != tenant || res.CapabilityCode != "VOTING" || !DateTimeOffset.TryParse(res.EvaluatedAt, out _))
                throw new ExternalDependencyUnavailableException();
            return res.IsEnabled;
        }
        catch (RpcException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
