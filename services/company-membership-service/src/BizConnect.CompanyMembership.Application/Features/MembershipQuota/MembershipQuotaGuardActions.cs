using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota;
public sealed class MembershipQuotaGuardActions(ICompanyDataStore store, IPlatformMembershipQuota policy, ICompanyQueryStore queries)
{
    private readonly ICompanyDataStore store = store;
    private readonly IPlatformMembershipQuota policy = policy;
    private readonly ICompanyQueryStore queries = queries;

    /// <summary>Formerly the internal request QuotaEnsureAvailableQuery.</summary>
    public async Task QuotaEnsureAvailableAsync(Guid tenant, CancellationToken ct){
        var limit = await policy.LimitAsync(tenant, ct);
        Rules.Require(limit is null || limit >= 0 && limit == decimal.Truncate(limit.Value), 503, "PLATFORM_QUOTA_INVALID");
        if (limit is null)
            return;
        var used = await queries.CountAsync<Membership>(m => m.TenantId == tenant && (m.Status == MembershipStatus.ACTIVE || m.Status == MembershipStatus.PENDING_FEE), ct);
        Rules.Require(used < limit, 409, "MEMBERSHIP_QUOTA_EXCEEDED");
    }
}
