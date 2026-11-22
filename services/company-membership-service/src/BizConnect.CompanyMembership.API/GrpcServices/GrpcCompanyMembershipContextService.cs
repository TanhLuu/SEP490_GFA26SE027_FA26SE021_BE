using BizConnect.Contracts.Company.V1;
using BizConnect.CompanyMembership.API.Security;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;
namespace BizConnect.CompanyMembership.API.GrpcServices;
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
public sealed class GrpcCompanyMembershipContextService(IMediator mediator) : CompanyMembershipContextService.CompanyMembershipContextServiceBase
{
    private static bool ValidateTenant(ServerCallContext context, Guid tenantId)
    {
        var user = context.GetHttpContext().User;
        return tenantId != Guid.Empty && user.FindFirst("tenant_id")?.Value == tenantId.ToString("D");
    }

    public override async Task<MembershipContextResponse> GetMembershipContext(GetMembershipContextRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId) || !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        BizConnect.CompanyMembership.Application.Features.Community.MembershipContext result;
        using (BizConnect.Tenancy.TenantData.ForTenant(tenantId))
            result = await mediator.Send(new GetCommunityMembershipQuery(tenantId, companyId), context.CancellationToken);
        var response = new MembershipContextResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CompanyId = result.CompanyId.ToString("D"),
            CompanyUsable = result.CompanyUsable,
            MembershipId = result.MembershipId?.ToString("D") ?? string.Empty,
            ActiveMembership = result.ActiveMembership
        };
        foreach (var packageId in result.MembershipPackageIds)
        {
            response.MembershipPackageIds.Add(packageId.ToString("D"));
        }

        return response;
    }

    public override async Task<ValidateMembershipTargetsResponse> ValidateMembershipTargets(ValidateMembershipTargetsRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var targets = request.Targets.Select(t => new TypedTarget(t.Type, Guid.TryParse(t.Id, out var g) ? g : Guid.Empty)).ToList();
        BizConnect.CompanyMembership.Application.Features.Community.TargetValidationResult result;
        using (BizConnect.Tenancy.TenantData.ForTenant(tenantId))
            result = await mediator.Send(new ValidateCommunityTargetsQuery(tenantId, targets), context.CancellationToken);
        var response = new ValidateMembershipTargetsResponse
        {
            TenantId = result.TenantId.ToString("D")
        };
        foreach (var item in result.Targets)
        {
            response.Targets.Add(new TargetValidationItem { Type = item.Type, Id = item.Id.ToString("D"), IsValid = item.IsValid });
        }

        return response;
    }

    public override async Task<VotingEligibilityResponse> CheckVotingEligibility(CheckVotingEligibilityRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var input = new EligibilityInput();
        BizConnect.CompanyMembership.Application.Features.Community.EligibilityResult result;
        using (BizConnect.Tenancy.TenantData.ForTenant(tenantId))
            result = await mediator.Send(new GetCommunityEligibilityQuery(tenantId, input), context.CancellationToken);
        var response = new VotingEligibilityResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CriteriaValid = result.CriteriaValid
        };
        foreach (var id in result.MembershipIds)
        {
            response.MembershipIds.Add(id.ToString("D"));
        }

        return response;
    }
}
