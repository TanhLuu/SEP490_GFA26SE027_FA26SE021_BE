using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
namespace BizConnect.CompanyMembership.Application.Business;

public interface IPlatformMembershipQuota { Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct);
    Task<long> AiQuestionsAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE"); }
public sealed class MembershipQuotaGuard(ICompanyStore store, IPlatformMembershipQuota policy)
{
    // Called inside the tenant advisory transaction BEFORE persisting an approval/reactivation.
    // PENDING_FEE is a durable reservation: a verified paid invoice consumes that same slot.
    public async Task EnsureAvailableAsync(Guid tenant, CancellationToken ct)
    {
        var limit = await policy.LimitAsync(tenant, ct);
        Rules.Require(limit is null || limit >= 0 && limit == decimal.Truncate(limit.Value), 503, "PLATFORM_QUOTA_INVALID");
        if (limit is null) return;
        var used = await store.CountAsync<Membership>(m => m.TenantId == tenant &&
            (m.Status == MembershipStatus.ACTIVE || m.Status == MembershipStatus.PENDING_FEE), ct);
        Rules.Require(used < limit, 409, "MEMBERSHIP_QUOTA_EXCEEDED");
    }
}

public sealed record MembershipQuotaUsage(Guid TenantId, string Code, long Active, long Reserved, long UsageValue, decimal? LimitValue);
public sealed record GetMembershipQuotaUsageQuery(Guid TenantId) : IRequest<MembershipQuotaUsage>;
public sealed class GetMembershipQuotaUsageHandler(ICompanyStore store, IBusinessActor actor, IPlatformMembershipQuota policy)
    : IRequestHandler<GetMembershipQuotaUsageQuery, MembershipQuotaUsage>
{
    public async Task<MembershipQuotaUsage> Handle(GetMembershipQuotaUsageQuery query, CancellationToken ct)
    {
        await actor.AssociationAsync(query.TenantId, ct);
        return await store.TransactionAsync(async () =>
        {
            var limit = await policy.LimitAsync(query.TenantId, ct);
            var active = await store.CountAsync<Membership>(m => m.TenantId == query.TenantId && m.Status == MembershipStatus.ACTIVE, ct);
            var reserved = await store.CountAsync<Membership>(m => m.TenantId == query.TenantId && m.Status == MembershipStatus.PENDING_FEE, ct);
            return new MembershipQuotaUsage(query.TenantId, "ACTIVE_MEMBERS", active, reserved, active + reserved, limit);
        }, ct);
    }
}
