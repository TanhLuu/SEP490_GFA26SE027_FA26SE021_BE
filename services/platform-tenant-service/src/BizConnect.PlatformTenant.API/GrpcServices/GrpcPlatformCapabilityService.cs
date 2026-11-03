using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.Contracts.Platform.V1;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.B2B;
using BizConnect.PlatformTenant.Application.Features.Community.Queries;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.PlatformTenant.API.GrpcServices;
[Authorize]
public sealed class GrpcPlatformCapabilityService(IMediator mediator) : PlatformCapabilityService.PlatformCapabilityServiceBase
{
    [Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
    public override async Task<CapabilityResponse> GetVotingCapability(GetCapabilityRequest request, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty || user.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var result = await mediator.Send(new GetVotingCapabilityQuery(tenantId), context.CancellationToken);
        return new CapabilityResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CapabilityCode = result.CapabilityCode,
            IsEnabled = result.IsEnabled,
            EvaluatedAt = result.EvaluatedAt.ToString("O")
        };
    }

    [Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
    public override async Task<CapabilityResponse> GetMemberReferralCapability(GetCapabilityRequest request, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty || user.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var result = await mediator.Send(new GetReferralCapabilityQuery(tenantId), context.CancellationToken);
        return new CapabilityResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CapabilityCode = result.CapabilityCode,
            IsEnabled = result.IsEnabled,
            EvaluatedAt = result.EvaluatedAt.ToString("O")
        };
    }
}
