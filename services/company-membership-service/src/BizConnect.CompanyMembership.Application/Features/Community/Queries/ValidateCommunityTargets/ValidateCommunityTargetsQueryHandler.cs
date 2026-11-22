using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;
public sealed class ValidateCommunityTargetsQueryHandler(ICommunityLookupReader reader) : IRequestHandler<ValidateCommunityTargetsQuery, TargetValidationResult>
{
    public Task<TargetValidationResult> Handle(ValidateCommunityTargetsQuery q, CancellationToken ct)
    {
        var tenant = q.TenantId;
        var targets = q.Targets;
        if (tenant == Guid.Empty || targets is null || targets.Count is < 1 or > 100 || targets.Any(x => x is null || x.Id == Guid.Empty || x.Type is not ("MEMBERSHIP_PACKAGE" or "COMPANY")))
            throw new BusinessException(400, "INVALID_COMMUNITY_TARGETS");
        return reader.ValidateAsync(tenant, targets, ct);
    }
}
