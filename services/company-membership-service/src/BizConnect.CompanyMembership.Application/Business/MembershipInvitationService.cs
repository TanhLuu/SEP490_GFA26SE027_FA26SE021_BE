using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed class InvitationCreateInput
{
    public Guid CompanyId { get; init; }
    public Guid? ProposedTierId { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}
// No status, actor, version or other caller-controlled system field exists for invitation responses.
public sealed class InvitationCommand { }
public sealed record MembershipInvitationView(MembershipInvitation Invitation, MembershipInvitationStatus EffectiveStatus);
public sealed record InvitationAcceptanceView(MembershipInvitationView Invitation, MembershipApplicationView Application);

public static class InvitationRules
{
    public static MembershipInvitationStatus EffectiveStatus(MembershipInvitation invitation, DateTimeOffset now) =>
        invitation.Status == MembershipInvitationStatus.PENDING && invitation.ExpiresAt <= now
            ? MembershipInvitationStatus.EXPIRED : invitation.Status;
    public static bool Transition(MembershipInvitationStatus from, MembershipInvitationStatus to) =>
        from == MembershipInvitationStatus.PENDING && to is MembershipInvitationStatus.ACCEPTED or
            MembershipInvitationStatus.DECLINED or MembershipInvitationStatus.CANCELLED or MembershipInvitationStatus.EXPIRED;
}

public sealed class MembershipInvitationService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, MembershipApplicationService applications)
{
    private MembershipInvitationView View(MembershipInvitation invitation) => new(invitation, InvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()));
    private async Task<Company> CompanyAsync(Guid id, CancellationToken ct) =>
        await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    private static void Page(MembershipInvitationStatus? status, int page, int size)
    { Rules.Page(page, size); Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS"); }
    private MembershipPage<MembershipInvitationView> Views(MembershipPage<MembershipInvitation> page) =>
        new(page.Items.Select(View).ToArray(), page.Page, page.PageSize, page.Total);
    /// <summary>
    /// Identifies invitable companies for the tenant's Association administrator. A search term is mandatory
    /// (exact tax identifier or a name fragment of at least 2 characters) and pages are small, so this is a
    /// lookup, not an enumeration. Only ACTIVE companies are returned, matching the invitation rule.
    /// </summary>
    public async Task<MembershipPage<CompanyLookupItem>> LookupCompaniesAsync(Guid tenantId, string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(page is >= 1 and <= 1000 && pageSize is >= 1 and <= 20, 400, "INVALID_PAGINATION");
        var term = search?.Trim() ?? "";
        Rules.Require(term.Length is >= 2 and <= 255 && !term.Any(char.IsControl), 400, "INVALID_SEARCH");
        return await store.ActiveCompaniesAsync(term, page, pageSize, ct);
    }
    public Task<MembershipInvitationView> CreateAsync(Guid tenantId, InvitationCreateInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(input.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        var company = await CompanyAsync(input.CompanyId, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        if (input.ProposedTierId is { } id)
        {
            var tier = await store.FindAsync<MembershipTier>(x => x.TierId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "TIER_NOT_FOUND");
            Rules.Require(MembershipRules.TierSelectable(tenantId, tier), 409, "TIER_NOT_ACTIVE");
        }
        var now = clock.GetUtcNow();
        Rules.Require(input.ExpiresAt is null || input.ExpiresAt > now, 400, "INVALID_INVITATION_EXPIRY");
        var invitation = new MembershipInvitation { InvitationId = Guid.NewGuid(), TenantId = tenantId, CompanyId = input.CompanyId,
            ProposedTierId = input.ProposedTierId, ExpiresAt = input.ExpiresAt?.ToUniversalTime(),
            InvitedByAccountId = actor.AccountId, Status = MembershipInvitationStatus.PENDING, CreatedAt = now };
        store.Add(invitation); await store.SaveAsync(ct); return View(invitation);
    }, ct);
    public async Task<MembershipPage<MembershipInvitationView>> AssociationListAsync(Guid tenantId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Page(status, page, size);
        return Views(await store.InvitationsAsync(tenantId, null, status, page, size, clock.GetUtcNow(), ct));
    }
    public async Task<MembershipInvitationView> AssociationGetAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return View(await store.FindAsync<MembershipInvitation>(x => x.InvitationId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND"));
    }
    public async Task<MembershipPage<MembershipInvitationView>> BusinessListAsync(Guid companyId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct); Page(status, page, size);
        return Views(await store.InvitationsAsync(null, companyId, status, page, size, clock.GetUtcNow(), ct));
    }
    public async Task<MembershipInvitationView> BusinessGetAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return View(await store.FindAsync<MembershipInvitation>(x => x.InvitationId == id && x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND"));
    }
    private sealed record Mutation(MembershipInvitation Invitation, MembershipApplicationView? Application = null, bool Expired = false);
    private async Task<bool> NormalizeExpiredAsync(MembershipInvitation invitation, CancellationToken ct)
    {
        if (invitation.Status != MembershipInvitationStatus.PENDING || InvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()) != MembershipInvitationStatus.EXPIRED) return false;
        invitation.Status = MembershipInvitationStatus.EXPIRED;
        await store.SaveAsync(ct);
        return true;
    }
    private static void Pending(MembershipInvitation invitation) => Rules.Require(invitation.Status == MembershipInvitationStatus.PENDING, 409, "INVALID_INVITATION_TRANSITION");
    private Mutation RejectExpired(Mutation mutation)
    {
        // Throw AFTER TransactionAsync commits the expiry normalization. Throwing inside would
        // roll back EXPIRED and leave an overdue PENDING row indefinitely.
        Rules.Require(!mutation.Expired, 409, "INVITATION_EXPIRED"); return mutation;
    }
    public async Task<MembershipInvitationView> CancelAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var mutation = await store.TransactionAsync(async () =>
        {
            await actor.AssociationAsync(tenantId, ct);
            var invitation = await store.LockInvitationAsync(id, tenantId, null, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
            if (await NormalizeExpiredAsync(invitation, ct)) return new Mutation(invitation, Expired: true);
            Pending(invitation); invitation.Status = MembershipInvitationStatus.CANCELLED;
            await store.SaveAsync(ct); return new Mutation(invitation);
        }, ct);
        return View(RejectExpired(mutation).Invitation);
    }
    private Task<Mutation> RespondAsync(Guid companyId, Guid id, bool accept, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.OwnerAsync(companyId, ct);
        var invitation = await store.LockInvitationAsync(id, null, companyId, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
        if (await NormalizeExpiredAsync(invitation, ct)) return new Mutation(invitation, Expired: true);
        Pending(invitation);
        var company = await CompanyAsync(companyId, ct);
        invitation.Status = accept ? MembershipInvitationStatus.ACCEPTED : MembershipInvitationStatus.DECLINED;
        invitation.RespondedByAccountId = actor.AccountId; invitation.RespondedAt = clock.GetUtcNow();
        if (!accept) { await store.SaveAsync(ct); return new Mutation(invitation); }
        // Reuse Phase3 validation, current ACTIVE-requirement snapshots and SaveChanges in THIS
        // transaction. A failure rolls back responder/status, application and snapshots together.
        // No Membership, IAM role, fee obligation, email or durable token payload is created here.
        var application = await applications.CreateDraftInTransactionAsync(company, invitation.TenantId, invitation.ProposedTierId, invitation.InvitationId, ct);
        return new Mutation(invitation, application);
    }, ct);
    public async Task<MembershipInvitationView> DeclineAsync(Guid companyId, Guid id, CancellationToken ct) =>
        View(RejectExpired(await RespondAsync(companyId, id, false, ct)).Invitation);
    public async Task<InvitationAcceptanceView> AcceptAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var mutation = RejectExpired(await RespondAsync(companyId, id, true, ct));
        return new(View(mutation.Invitation), mutation.Application!);
    }
}
