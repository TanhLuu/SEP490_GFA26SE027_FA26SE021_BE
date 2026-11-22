using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;
public sealed class GetMembershipQuotaUsageQueryHandler(ICompanyDataStore store, ICompanyQueryStore queries, IBusinessActor actor, IPlatformMembershipQuota policy) : IRequestHandler<GetMembershipQuotaUsageQuery, MembershipQuotaUsage>
{
    public async Task<MembershipQuotaUsage> Handle(GetMembershipQuotaUsageQuery query, CancellationToken ct)
    {
        await actor.AssociationAsync(query.TenantId, ct);
        return await store.TransactionAsync(async () =>
        {
            var limit = await policy.LimitAsync(query.TenantId, ct);
            var active = await queries.CountAsync<Membership>(m => m.TenantId == query.TenantId && m.Status == MembershipStatus.ACTIVE, ct);
            var reserved = await queries.CountAsync<Membership>(m => m.TenantId == query.TenantId && m.Status == MembershipStatus.PENDING_FEE, ct);
            return new MembershipQuotaUsage(query.TenantId, "ACTIVE_MEMBERS", active, reserved, active + reserved, limit);
        }, ct);
    }
}
