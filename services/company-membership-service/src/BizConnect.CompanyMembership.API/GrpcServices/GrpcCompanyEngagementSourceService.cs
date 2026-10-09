using BizConnect.Contracts.Company.V1;
using BizConnect.CompanyMembership.Application.Insights;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.CompanyMembership.API.GrpcServices;

[Authorize(AuthenticationSchemes = "InsightsRead")]
public sealed class GrpcCompanyEngagementSourceService(ISender mediator) : CompanyEngagementSourceService.CompanyEngagementSourceServiceBase
{
    public override async Task<EngagementMembershipResponse> GetEngagementMembership(GetEngagementMembershipRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_SCOPE"));
        }

        var user = context.GetHttpContext().User;
        var claimTenant = user.FindFirst("insights.read.tenant")?.Value;
        if (claimTenant != tenantId.ToString("D"))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN_SCOPE"));
        }

        var result = await mediator.Send(new ReadEngagementActivity(tenantId, companyId), context.CancellationToken);
        if (result is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "ENGAGEMENT_NOT_FOUND"));
        }

        return new EngagementMembershipResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CompanyId = result.CompanyId.ToString("D"),
            MembershipId = result.MembershipId.ToString("D"),
            MembershipActive = result.MembershipActive,
            CapturedAt = result.CapturedAt.ToString("O")
        };
    }
}
