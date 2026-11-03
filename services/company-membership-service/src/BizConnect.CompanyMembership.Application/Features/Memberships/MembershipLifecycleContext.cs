using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public abstract class MembershipLifecycleContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly MediatR.ISender quota = quota;
    protected readonly MediatR.ISender deferred = deferred;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
    protected async Task<Membership> FindAsync(Guid tenant, Guid id, CancellationToken ct) => await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    protected async Task<Membership> LockedAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct)
    {
        var member = await memberships.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        Rules.Version(member.Version, input.Version);
        return member;
    }

    protected async Task NoPendingPaymentAsync(Guid id, CancellationToken ct, IReadOnlyCollection<Guid>? paid = null) => Rules.Require((await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct)).All(x => paid?.Contains(x.SubscriptionId) == true), 409, "MEMBERSHIP_PAYMENT_IN_PROGRESS");
    protected async Task<Membership> ApplyAsync(Membership member, MembershipStatus target, string action, string? reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var from = member.Status;
        member.Status = target;
        member.UpdatedAt = now;
        store.Touch(member);
        store.Add(MembershipBillingRules.History(member, action, from, actor.AccountId, now, reason));
        store.Add(MembershipBillingRules.Fact(member, MembershipNotifications.StatusChanged, new { member.MembershipId, member.TenantId, member.CompanyId, action, reason, status = target.ToString() }, now));
        await store.SaveAsync(ct);
        return member;
    }
}
