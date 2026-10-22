using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed class InvitationCreateInput
{
    public Guid? ClientRequestId { get; init; }
    public Guid CompanyId { get; init; }
    public Guid? ProposedPackageId { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}
// No status, actor, version or other caller-controlled system field exists for invitation responses.
public sealed class InvitationCommand { }
public sealed record MembershipInvitationView(MembershipInvitation Invitation, MembershipInvitationStatus EffectiveStatus,
    string? CompanyName = null, string? ProposedPackageName = null);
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

public sealed class MembershipInvitationService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, MembershipApplicationService applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery)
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
    /// (company name or owner email of at least 2 characters) and pages are small, so this is a
    /// lookup, not an enumeration. Only ACTIVE companies are returned, matching the invitation rule.
    /// </summary>
    public async Task<MembershipPage<CompanyLookupItem>> LookupCompaniesAsync(Guid tenantId, string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(page is >= 1 and <= 1000 && pageSize is >= 1 and <= 20, 400, "INVALID_PAGINATION");
        var term = search?.Trim() ?? "";
        Rules.Require(term.Length is >= 2 and <= 255 && !term.Any(char.IsControl), 400, "INVALID_SEARCH");
        // Search only Company-owned ACTIVE identities, then intersect live IAM owner authority.
        // Bounded pages protect the private contract; never query IAM persistence directly.
        var matches = new List<CompanyLookupItem>(); var examined = 0;
        for (var batch = 1; ; batch++)
        {
            var candidates = await store.PageAsync<Company>(x => x.Status == CompanyStatus.ACTIVE, x => x.CompanyId, batch, 100, ct);
            examined += candidates.Items.Count;
            Rules.Require(examined <= 10000, 503, "BUSINESS_LOOKUP_CAPACITY_EXCEEDED");
            if (candidates.Items.Count == 0) break;
            var live = await owners.LookupAsync(tenantId, candidates.Items.Select(x => x.CompanyId).ToArray(), ct);
            foreach (var company in candidates.Items)
            {
                var activeOwners = live.Where(x => x.CompanyId == company.CompanyId).ToArray();
                var byEmail = activeOwners.FirstOrDefault(x => x.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
                if (activeOwners.Length > 0 && (byEmail is not null || company.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    company.LegalName.Contains(term, StringComparison.OrdinalIgnoreCase)))
                    matches.Add(new(company.CompanyId, company.DisplayName, MaskEmail((byEmail ?? activeOwners[0]).Email, term)));
            }
            if (examined >= candidates.Total) break;
        }
        var ordered = matches.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.CompanyId).ToArray();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        var ids = items.Select(x => x.CompanyId).ToArray();
        var now = clock.GetUtcNow();
        // Shown next to each suggestion so the administrator does not invite a member or re-invite while one is open.
        var members = (await store.ListAsync<Membership>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) &&
            (x.Status == MembershipStatus.ACTIVE || x.Status == MembershipStatus.PENDING_FEE || x.Status == MembershipStatus.SUSPENDED), ct))
            .Select(x => x.CompanyId).ToHashSet();
        var invited = (await store.ListAsync<MembershipInvitation>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) &&
            x.Status == MembershipInvitationStatus.PENDING && (x.ExpiresAt == null || x.ExpiresAt > now), ct))
            .Select(x => x.CompanyId).ToHashSet();
        return new(items.Select(x => x with { Relationship = members.Contains(x.CompanyId) ? "MEMBER" : invited.Contains(x.CompanyId) ? "INVITED" : null })
            .ToArray(), page, pageSize, ordered.Length);
    }
    private static string MaskEmail(string email, string term)
    {
        if (email.Equals(term, StringComparison.OrdinalIgnoreCase)) return email;
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[..Math.Min(2, at)]}***{email[at..]}";
    }
    public async Task<MembershipInvitationView> CreateAsync(Guid tenantId, InvitationCreateInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(input.ClientRequestId != Guid.Empty, 400, "INVALID_CLIENT_REQUEST_ID");
        var idBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"membership-invitation:{tenantId:D}:{actor.AccountId:D}:{input.ClientRequestId:D}"));
        var invitationId = input.ClientRequestId is null ? Guid.NewGuid() : new Guid(idBytes.AsSpan(0, 16));
        var view = await store.SerializedAsync(invitationId, async () =>
        {
        var existing = await store.FindAsync<MembershipInvitation>(x => x.InvitationId == invitationId, ct);
        if (existing is not null)
        {
            Rules.Require(existing.TenantId == tenantId && existing.CompanyId == input.CompanyId && existing.InvitedByAccountId == actor.AccountId &&
                existing.ProposedPackageId == input.ProposedPackageId && existing.ExpiresAt == input.ExpiresAt?.ToUniversalTime(), 409, "INVITATION_REQUEST_ID_CONFLICT");
            return View(existing);
        }
        Rules.Require(input.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        var company = await CompanyAsync(input.CompanyId, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        Rules.Require((await owners.LookupAsync(tenantId, [company.CompanyId], ct)).Count > 0, 409, "BUSINESS_OWNER_REQUIRED");
        if (input.ProposedPackageId is { } id)
        {
            var package = await store.FindAsync<MembershipPackage>(x => x.PackageId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
            Rules.Require(MembershipRules.PackageSelectable(tenantId, package), 409, "PACKAGE_NOT_ACTIVE");
        }
        var now = clock.GetUtcNow();
        Rules.Require(input.ExpiresAt is null || input.ExpiresAt > now, 400, "INVALID_INVITATION_EXPIRY");
        var invitation = new MembershipInvitation { InvitationId = invitationId, TenantId = tenantId, CompanyId = input.CompanyId,
            ProposedPackageId = input.ProposedPackageId, ExpiresAt = input.ExpiresAt?.ToUniversalTime(),
            InvitedByAccountId = actor.AccountId, Status = MembershipInvitationStatus.PENDING, CreatedAt = now };
        store.Add(invitation);
        store.Add(new OutboxMessage { EventId = invitation.InvitationId, EventType = MembershipInvitationDelivery.EventType,
            AggregateType = "MembershipInvitation", AggregateId = invitation.InvitationId, PayloadVersion = 1,
            Payload = System.Text.Json.JsonSerializer.Serialize(new { invitationId = invitation.InvitationId, tenantId = invitation.TenantId }), OccurredAt = now, Status = OutboxStatus.PENDING });
        await store.SaveAsync(ct); return View(invitation);
        }, ct);
        // Invitation is durable before any delivery. Failed delivery leaves it discoverable.
        try { await delivery.DeliverAsync(view.Invitation.InvitationId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { /* Durable outbox retains the delivery intent; never roll back invitation. */ }
        return view;
    }
    public async Task<MembershipPage<MembershipInvitationView>> AssociationListAsync(Guid tenantId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Page(status, page, size);
        return Views(await store.InvitationsAsync(tenantId, null, status, page, size, clock.GetUtcNow(), ct));
    }
    public async Task<MembershipPage<MembershipInvitationView>> BusinessListAsync(Guid companyId, MembershipInvitationStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct); Page(status, page, size);
        return Views(await store.InvitationsAsync(null, companyId, status, page, size, clock.GetUtcNow(), ct));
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
    private async Task<Mutation> RespondAsync(Guid companyId, Guid id, bool accept, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        var candidate = (await store.ListAsync<MembershipInvitation>(x => x.InvitationId == id && x.CompanyId == companyId, ct)).SingleOrDefault()
            ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
        return await store.SerializedAsync(candidate.TenantId, async () =>
        {
            var invitation = await store.LockInvitationAsync(id, null, companyId, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
            if (await NormalizeExpiredAsync(invitation, ct)) return new Mutation(invitation, Expired: true);
            Pending(invitation);
            var company = await CompanyAsync(companyId, ct);
            invitation.Status = accept ? MembershipInvitationStatus.ACCEPTED : MembershipInvitationStatus.DECLINED;
            invitation.RespondedByAccountId = actor.AccountId; invitation.RespondedAt = clock.GetUtcNow();
            if (!accept) { await store.SaveAsync(ct); return new Mutation(invitation); }
            // Accept and submit the SA-approved dossier in the same transaction.
            // Membership and payment still require the association's approval.
            var application = await applications.CreateSubmittedInTransactionAsync(company, invitation.TenantId, invitation.InvitationId, ct);
            return new Mutation(invitation, application);
        }, ct);
    }
    public async Task<MembershipInvitationView> DeclineAsync(Guid companyId, Guid id, CancellationToken ct) =>
        View(RejectExpired(await RespondAsync(companyId, id, false, ct)).Invitation);
    public async Task<InvitationAcceptanceView> AcceptAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var mutation = RejectExpired(await RespondAsync(companyId, id, true, ct));
        return new(View(mutation.Invitation), mutation.Application!);
    }
}
