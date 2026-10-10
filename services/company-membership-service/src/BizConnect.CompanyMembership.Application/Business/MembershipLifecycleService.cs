using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipLifecycleService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MembershipQuotaGuard quota)
{
    public async Task<MembershipPage<Membership>> ListAsync(Guid tenant, MembershipStatus? status, Guid? tag, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        if (tag is not null) Rules.Require(await store.FindAsync<MembershipTag>(x => x.TenantId == tenant && x.MembershipTagId == tag, ct) is not null, 404, "TAG_NOT_FOUND");
        var ids = tag is null ? null : (await store.ListAsync<MembershipTagAssignment>(x => x.MembershipTagId == tag, ct)).Select(x => x.MembershipId).ToArray();
        return await store.PageAsync<Membership>(x => x.TenantId == tenant && (status == null || x.Status == status) && (ids == null || ids.Contains(x.MembershipId)), x => x.MembershipId, page, size, ct);
    }
    public async Task<Membership> OwnerGetAsync(Guid company, Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    public async Task<MembershipPage<Membership>> OwnerListAsync(Guid company, int page, int size, CancellationToken ct)
    { await actor.OwnerAsync(company, ct); return await store.PageAsync<Membership>(x => x.CompanyId == company, x => x.MembershipId, page, size, ct); }
    public async Task<IReadOnlyList<MembershipHistory>> HistoryAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); await FindAsync(tenant, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
    private async Task<Membership> FindAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    public async Task<Membership> TransitionAsync(Guid tenant, Guid id, MembershipStatus target, MembershipActionInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); MembershipManagementRules.Reason(input.Reason);
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            Rules.Require(MembershipManagementRules.Transition(member.Status, target), 409, "INVALID_MEMBERSHIP_TRANSITION");
            var now = clock.GetUtcNow();
            if (target == MembershipStatus.EXPIRED) Rules.Require(member.EndsAt is { } end && end <= now, 409, "MEMBERSHIP_TERM_NOT_ENDED");
            var from = member.Status; member.Status = target; member.UpdatedAt = now; store.Touch(member);
            store.Add(MembershipBillingRules.History(member, target.ToString(), from, actor.AccountId, now, input.Reason));
            await store.SaveAsync(ct); return member;
        }, ct);
    }
    public async Task<MembershipChangeRequest> CreateChangeAsync(Guid company, Guid id, ChangeRequestInput input, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct); MembershipManagementRules.Reason(input.Reason);
        var existing = await OwnerGetAsync(company, id, ct);
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, existing.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            Rules.Require(input.RequestType is { } type && Enum.IsDefined(type), 400, "INVALID_CHANGE_REQUEST_TYPE");
            await ValidateChangeAsync(member, input.RequestType!.Value, input.RequestedTierId, ct);
            Rules.Require((await store.ListAsync<MembershipChangeRequest>(x => x.MembershipId == id && x.Status == MembershipChangeRequestStatus.PENDING, ct)).Count == 0,
                409, "PENDING_CHANGE_REQUEST_EXISTS");
            var request = new MembershipChangeRequest { ChangeRequestId = Guid.NewGuid(), MembershipId = id, RequestType = input.RequestType.Value,
                RequestedTierId = input.RequestedTierId, RequestedByAccountId = actor.AccountId, Reason = input.Reason,
                Status = MembershipChangeRequestStatus.PENDING, CreatedAt = clock.GetUtcNow() };
            store.Add(request); store.Touch(member); await store.SaveAsync(ct); return request;
        }, ct);
    }
    private async Task ValidateChangeAsync(Membership member, MembershipChangeRequestType type, Guid? tierId, CancellationToken ct)
    {
        if (type is MembershipChangeRequestType.UPGRADE_TIER or MembershipChangeRequestType.DOWNGRADE_TIER)
        {
            MembershipManagementRules.Active(member.Status);
            Rules.Require(tierId is { } target && target != Guid.Empty && target != member.TierId, 400, "DIFFERENT_TIER_REQUIRED");
            var tier = await store.FindAsync<MembershipTier>(x => x.TierId == tierId && x.TenantId == member.TenantId, ct) ?? throw new BusinessException(404, "TIER_NOT_FOUND");
            Rules.Require(tier.Status == ActiveStatus.ACTIVE, 409, "TIER_NOT_ACTIVE");
        }
        else
        {
            Rules.Require(tierId is null, 400, "TIER_NOT_ALLOWED");
            Rules.Require(type == MembershipChangeRequestType.REACTIVATE ? MembershipManagementRules.Reactivate(member.Status) :
                member.Status is MembershipStatus.ACTIVE or MembershipStatus.SUSPENDED or MembershipStatus.EXPIRED,
                409, "CHANGE_REQUEST_NOT_ALLOWED");
        }
    }
    public async Task<MembershipPage<MembershipChangeRequest>> ChangesAsync(Guid tenant, Guid id, int page, int size, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); await FindAsync(tenant, id, ct); return await ChangesCore(id, page, size, ct); }
    public async Task<MembershipPage<MembershipChangeRequest>> OwnerChangesAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    { await OwnerGetAsync(company, id, ct); return await ChangesCore(id, page, size, ct); }
    private Task<MembershipPage<MembershipChangeRequest>> ChangesCore(Guid id, int page, int size, CancellationToken ct) =>
        store.PageAsync<MembershipChangeRequest>(x => x.MembershipId == id, x => x.ChangeRequestId, page, size, ct);
    public async Task<MembershipChangeRequest> ChangeAsync(Guid scope, Guid id, Guid requestId, bool owner, CancellationToken ct)
    {
        if (owner) await OwnerGetAsync(scope, id, ct); else { await actor.AssociationAsync(scope, ct); await FindAsync(scope, id, ct); }
        return await store.FindAsync<MembershipChangeRequest>(x => x.MembershipId == id && x.ChangeRequestId == requestId, ct) ?? throw new BusinessException(404, "CHANGE_REQUEST_NOT_FOUND");
    }
    public async Task<MembershipChangeRequest> ReviewAsync(Guid tenant, Guid id, Guid requestId, bool approve, MembershipActionInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); MembershipManagementRules.Reason(input.Reason);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            var request = await RequestAsync(id, requestId, ct);
            if (approve)
            {
                await ValidateChangeAsync(member, request.RequestType, request.RequestedTierId, ct);
                if (request.RequestType == MembershipChangeRequestType.REACTIVATE)
                    await quota.EnsureAvailableAsync(tenant, ct);
                var from = member.Status; var oldTier = member.TierId; var now = clock.GetUtcNow();
                if (request.RequestType is MembershipChangeRequestType.UPGRADE_TIER or MembershipChangeRequestType.DOWNGRADE_TIER)
                {
                    Rules.Require(member.BillingInvoiceId is null, 409, "FINANCIAL_RECALCULATION_CONTRACT_DEFERRED");
                    // No proration/renewal contract: only a free-to-free administrative tier change is safe.
                    var oldFee = await billing.ApplicableRuleCountAsync(tenant, oldTier, now, ct);
                    var newFee = await billing.ApplicableRuleCountAsync(tenant, request.RequestedTierId!.Value, now, ct);
                    Rules.Require(oldFee == 0 && newFee == 0, 409, "FINANCIAL_RECALCULATION_CONTRACT_DEFERRED");
                    member.TierId = request.RequestedTierId.Value;
                }
                else if (request.RequestType == MembershipChangeRequestType.LEAVE_ASSOCIATION) member.Status = MembershipStatus.CANCELLED;
                else member.Status = MembershipStatus.ACTIVE; // Explicit approved reactivation; original term/activation history remains.
                member.UpdatedAt = now;
                var history = MembershipBillingRules.History(member, request.RequestType is MembershipChangeRequestType.UPGRADE_TIER or MembershipChangeRequestType.DOWNGRADE_TIER ?
                    "TIER_CHANGED" : request.RequestType == MembershipChangeRequestType.REACTIVATE ? "REACTIVATED" : "CANCELLED", from, actor.AccountId, now, input.Reason);
                history.FromTierId = oldTier; store.Add(history);
            }
            request.Status = approve ? MembershipChangeRequestStatus.APPROVED : MembershipChangeRequestStatus.REJECTED;
            request.ReviewedByAccountId = actor.AccountId; request.ReviewedAt = clock.GetUtcNow();
            store.Touch(member); await store.SaveAsync(ct); return request;
        }, ct);
    }
    private async Task<MembershipChangeRequest> RequestAsync(Guid id, Guid requestId, CancellationToken ct)
    {
        var request = await store.FindAsync<MembershipChangeRequest>(x => x.MembershipId == id && x.ChangeRequestId == requestId, ct) ?? throw new BusinessException(404, "CHANGE_REQUEST_NOT_FOUND");
        Rules.Require(request.Status == MembershipChangeRequestStatus.PENDING, 409, "CHANGE_REQUEST_ALREADY_REVIEWED"); return request;
    }
    public async Task<MembershipChangeRequest> CancelChangeAsync(Guid company, Guid id, Guid requestId, VersionCommand input, CancellationToken ct)
    {
        var existing = await OwnerGetAsync(company, id, ct);
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, existing.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version); var request = await RequestAsync(id, requestId, ct);
            request.Status = MembershipChangeRequestStatus.CANCELLED; store.Touch(member); await store.SaveAsync(ct); return request;
        }, ct);
    }
}
