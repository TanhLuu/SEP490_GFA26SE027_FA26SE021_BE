using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
public sealed class GetCommunityEligibilityQueryHandler(ICommunityLookupReader reader) : IRequestHandler<GetCommunityEligibilityQuery, EligibilityResult>
{
    public Task<EligibilityResult> Handle(GetCommunityEligibilityQuery q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q.Input);
        return reader.EligibilityAsync(q.TenantId, ids =>
        {
            if (ids.Length > 10000)
                throw new BusinessException(503, "COMMUNITY_LOOKUP_TOO_LARGE");
            return new EligibilityResult(q.TenantId, true, ids);
        }, ct);
    }
}
