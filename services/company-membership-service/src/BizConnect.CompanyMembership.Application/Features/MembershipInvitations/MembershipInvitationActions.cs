using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public sealed class MembershipInvitationActions(MembershipApplicationActions membershipApplicationActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyOwnerLookup owners = owners;
    private readonly IMembershipInvitationDelivery delivery = delivery;
    private readonly ICompanyQueryStore queries = queries;
    private readonly IMembershipStore memberships = memberships;
    public MembershipInvitationView View(MembershipInvitation invitation) => new(invitation, MembershipInvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()));
    public async Task<Company> CompanyAsync(Guid id, CancellationToken ct) => await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    /// <summary>The company could accept: not a member (an expired one buys a package again), no request waiting for
    /// this association and no other open invitation. Runs under the association's lock, like joining and accepting.</summary>
    public async Task EnsureInvitableAsync(Guid tenantId, Guid companyId, CancellationToken ct)
    {
        await membershipApplicationActions.EnsureAvailableAsync(companyId, tenantId, null, ct);
        var now = clock.GetUtcNow();
        var open = await store.ListAsync<MembershipInvitation>(x => x.TenantId == tenantId && x.CompanyId == companyId && x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt > now, ct);
        Rules.Require(open.Count == 0, 409, "INVITATION_ALREADY_PENDING");
    }

    public static void Page(MembershipInvitationStatus? status, int page, int size)
    {
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
    }

    public MembershipPage<MembershipInvitationView> Views(MembershipPage<MembershipInvitation> page) => new(page.Items.Select(View).ToArray(), page.Page, page.PageSize, page.Total);
    public static string MaskEmail(string email, string term)
    {
        if (email.Equals(term, StringComparison.OrdinalIgnoreCase))
            return email;
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[..Math.Min(2, at)]}***{email[at..]}";
    }

    public sealed record Mutation(MembershipInvitation Invitation, MembershipApplicationView? Application = null, bool Expired = false);
    public async Task<bool> NormalizeExpiredAsync(MembershipInvitation invitation, CancellationToken ct)
    {
        if (invitation.Status != MembershipInvitationStatus.PENDING || MembershipInvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()) != MembershipInvitationStatus.EXPIRED)
            return false;
        invitation.Status = MembershipInvitationStatus.EXPIRED;
        await store.SaveAsync(ct);
        return true;
    }

    public static void Pending(MembershipInvitation invitation) => Rules.Require(invitation.Status == MembershipInvitationStatus.PENDING, 409, "INVALID_INVITATION_TRANSITION");
    public Mutation RejectExpired(Mutation mutation)
    {
        // Throw AFTER TransactionAsync commits the expiry normalization. Throwing inside would
        // roll back EXPIRED and leave an overdue PENDING row indefinitely.
        Rules.Require(!mutation.Expired, 409, "INVITATION_EXPIRED");
        return mutation;
    }

    public async Task<Mutation> RespondAsync(Guid companyId, Guid id, bool accept, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        var candidate = (await store.ListAsync<MembershipInvitation>(x => x.InvitationId == id && x.CompanyId == companyId, ct)).SingleOrDefault() ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
        return await store.SerializedAsync(candidate.TenantId, async () =>
        {
            var invitation = await memberships.LockInvitationAsync(id, null, companyId, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
            if (await NormalizeExpiredAsync(invitation, ct))
                return new Mutation(invitation, Expired: true);
            Pending(invitation);
            var company = await CompanyAsync(companyId, ct);
            invitation.Status = accept ? MembershipInvitationStatus.ACCEPTED : MembershipInvitationStatus.DECLINED;
            invitation.RespondedByAccountId = actor.AccountId;
            invitation.RespondedAt = clock.GetUtcNow();
            if (!accept)
            {
                await store.SaveAsync(ct);
                return new Mutation(invitation);
            }

            // Accept and submit the SA-approved dossier in the same transaction.
            // Membership and payment still require the association's approval.
            var application = await membershipApplicationActions.ApplicationCreateSubmittedInTransactionAsync(company, invitation.TenantId, invitation.InvitationId, ct);
            return new Mutation(invitation, application);
        }, ct);
    }
}
