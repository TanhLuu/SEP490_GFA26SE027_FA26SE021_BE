using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.QuotaEnsureAvailable;
public sealed class QuotaEnsureAvailableQueryHandler(ICompanyDataStore store, IPlatformMembershipQuota policy, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipQuotaGuardContext(store, policy, queries, mediator), IRequestHandler<QuotaEnsureAvailableQuery>
{
    public async Task Handle(QuotaEnsureAvailableQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var limit = await policy.LimitAsync(tenant, ct);
        Rules.Require(limit is null || limit >= 0 && limit == decimal.Truncate(limit.Value), 503, "PLATFORM_QUOTA_INVALID");
        if (limit is null)
            return;
        var used = await queries.CountAsync<Membership>(m => m.TenantId == tenant && (m.Status == MembershipStatus.ACTIVE || m.Status == MembershipStatus.PENDING_FEE), ct);
        Rules.Require(used < limit, 409, "MEMBERSHIP_QUOTA_EXCEEDED");
    }
}
