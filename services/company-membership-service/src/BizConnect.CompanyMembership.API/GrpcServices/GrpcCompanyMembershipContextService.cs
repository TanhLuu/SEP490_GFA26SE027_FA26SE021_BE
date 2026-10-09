using BizConnect.Contracts.Company.V1;
using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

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
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId) ||
            !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var result = await mediator.Send(new GetCommunityMembershipQuery(tenantId, companyId), context.CancellationToken);
        var response = new MembershipContextResponse
        {
            TenantId = result.TenantId.ToString("D"),
            CompanyId = result.CompanyId.ToString("D"),
            CompanyUsable = result.CompanyUsable,
            MembershipId = result.MembershipId?.ToString("D") ?? string.Empty,
            ActiveMembership = result.ActiveMembership
        };
        foreach (var tierId in result.MembershipTierIds)
        {
            response.MembershipTierIds.Add(tierId.ToString("D"));
        }
        foreach (var unitId in result.OrganizationUnitIds)
        {
            response.OrganizationUnitIds.Add(unitId.ToString("D"));
        }
        return response;
    }

    public override async Task<ValidateMembershipTargetsResponse> ValidateMembershipTargets(ValidateMembershipTargetsRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        var targets = request.Targets
            .Select(t => new TypedTarget(t.Type, Guid.TryParse(t.Id, out var g) ? g : Guid.Empty))
            .ToList();

        var result = await mediator.Send(new ValidateCommunityTargetsQuery(tenantId, targets), context.CancellationToken);
        var response = new ValidateMembershipTargetsResponse
        {
            TenantId = result.TenantId.ToString("D")
        };
        foreach (var item in result.Targets)
        {
            response.Targets.Add(new TargetValidationItem
            {
                Type = item.Type,
                Id = item.Id.ToString("D"),
                IsValid = item.IsValid
            });
        }
        return response;
    }

    public override async Task<VotingEligibilityResponse> CheckVotingEligibility(CheckVotingEligibilityRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || !ValidateTenant(context, tenantId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        if (request.MembershipTierIds.Any(id => !Guid.TryParse(id, out var value) || value == Guid.Empty) || request.MembershipTierIds.Select(Guid.Parse).Distinct().Count() != request.MembershipTierIds.Count)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_TARGET_IDS"));

        var tierIds = request.MembershipTierIds
            .Select(id => Guid.TryParse(id, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();

        if (request.OrganizationUnitIds.Any(id => !Guid.TryParse(id, out var value) || value == Guid.Empty) || request.OrganizationUnitIds.Select(Guid.Parse).Distinct().Count() != request.OrganizationUnitIds.Count)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_TARGET_IDS"));

        var unitIds = request.OrganizationUnitIds
            .Select(id => Guid.TryParse(id, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();

        var input = new EligibilityInput(tierIds, unitIds);
        var result = await mediator.Send(new GetCommunityEligibilityQuery(tenantId, input), context.CancellationToken);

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
