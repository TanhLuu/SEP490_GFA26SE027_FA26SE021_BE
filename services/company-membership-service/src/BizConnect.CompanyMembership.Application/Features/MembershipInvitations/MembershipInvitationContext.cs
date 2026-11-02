using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public abstract class MembershipInvitationContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly MediatR.ISender applications = applications;
    protected readonly ICompanyOwnerLookup owners = owners;
    protected readonly IMembershipInvitationDelivery delivery = delivery;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
    protected MembershipInvitationView View(MembershipInvitation invitation) => new(invitation, InvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()));
    protected async Task<Company> CompanyAsync(Guid id, CancellationToken ct) => await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    protected static void Page(MembershipInvitationStatus? status, int page, int size)
    {
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
    }

    protected MembershipPage<MembershipInvitationView> Views(MembershipPage<MembershipInvitation> page) => new(page.Items.Select(View).ToArray(), page.Page, page.PageSize, page.Total);
    protected static string MaskEmail(string email, string term)
    {
        if (email.Equals(term, StringComparison.OrdinalIgnoreCase))
            return email;
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[..Math.Min(2, at)]}***{email[at..]}";
    }

    protected sealed record Mutation(MembershipInvitation Invitation, MembershipApplicationView? Application = null, bool Expired = false);
    protected async Task<bool> NormalizeExpiredAsync(MembershipInvitation invitation, CancellationToken ct)
    {
        if (invitation.Status != MembershipInvitationStatus.PENDING || InvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()) != MembershipInvitationStatus.EXPIRED)
            return false;
        invitation.Status = MembershipInvitationStatus.EXPIRED;
        await store.SaveAsync(ct);
        return true;
    }

    protected static void Pending(MembershipInvitation invitation) => Rules.Require(invitation.Status == MembershipInvitationStatus.PENDING, 409, "INVALID_INVITATION_TRANSITION");
    protected Mutation RejectExpired(Mutation mutation)
    {
        // Throw AFTER TransactionAsync commits the expiry normalization. Throwing inside would
        // roll back EXPIRED and leave an overdue PENDING row indefinitely.
        Rules.Require(!mutation.Expired, 409, "INVITATION_EXPIRED");
        return mutation;
    }

    protected async Task<Mutation> RespondAsync(Guid companyId, Guid id, bool accept, CancellationToken ct)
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
            var application = await applications.Send(new BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateSubmittedInTransaction.ApplicationCreateSubmittedInTransactionCommand(company, invitation.TenantId, invitation.InvitationId), ct);
            return new Mutation(invitation, application);
        }, ct);
    }
}
