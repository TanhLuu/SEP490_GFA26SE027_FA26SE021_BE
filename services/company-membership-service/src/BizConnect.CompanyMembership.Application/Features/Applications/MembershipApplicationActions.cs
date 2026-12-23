using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Applications;
public sealed class MembershipApplicationActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ITargetTenantValidation tenantValidation = tenantValidation;
    private readonly IDocumentStorage storage = storage;
    private readonly IMembershipStore memberships = memberships;
    public async Task<Company> OwnerCompanyAsync(Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(id, ct);
        return await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    }

    public async Task<MembershipApplication> OwnerApplicationAsync(Guid id, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        var application = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        await actor.OwnerAsync(application.CompanyId, ct);
        return MembershipApplicationRules.Settle(application, clock.GetUtcNow());
    }

    public async Task<MembershipApplication> ReviewApplicationAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var application = await store.FindAsync<MembershipApplication>(x => x.TenantId == tenantId && x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        return MembershipApplicationRules.Settle(application, clock.GetUtcNow());
    }

    /// <summary>Only a request still waiting within its review deadline can be decided or withdrawn.</summary>
    public static void RequireOpen(MembershipApplication application, MembershipApplicationStatus target)
    {
        Rules.Require(application.Status != MembershipApplicationStatus.EXPIRED, 409, "APPLICATION_EXPIRED");
        Rules.Require(MembershipApplicationRules.Transition(application.Status, target), 409, "INVALID_APPLICATION_TRANSITION");
    }

    public async Task<MembershipApplicationView> ViewAsync(MembershipApplication application, CancellationToken ct, bool association = false)
    {
        MembershipApplicationRules.Settle(application, clock.GetUtcNow());
        var company = await store.FindAsync<Company>(x => x.CompanyId == application.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // Company facts and approved evidence only; B2B conversations remain separate. The association does not see a
        // request the company has withdrawn: only who asked, so the record keeps its history.
        if (association && application.Status == MembershipApplicationStatus.WITHDRAWN)
            return new(application, new(company.CompanyId, string.Empty, company.LegalName, company.DisplayName, company.Status, null, null, null, null, null));
        return new(application, new(company.CompanyId, company.TaxId, company.LegalName, company.DisplayName, company.Status, company.FoundedDate, company.Description, company.Email, company.Phone, company.Address), await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct),
            association ? await PriorMembershipAsync(application, ct) : null);
    }

    /// <summary>How the company's last membership in this association ended, so a request to rejoin is judged knowingly
    /// (for example a company that left while suspended).</summary>
    private async Task<PriorMembership?> PriorMembershipAsync(MembershipApplication application, CancellationToken ct)
    {
        var member = await store.FindAsync<Membership>(x => x.TenantId == application.TenantId && x.CompanyId == application.CompanyId && x.Status == MembershipStatus.CANCELLED, ct);
        if (member is null)
            return null;
        var history = (await store.ListAsync<MembershipHistory>(x => x.MembershipId == member.MembershipId, ct)).OrderBy(x => x.OccurredAt).ToArray();
        var ended = history.LastOrDefault(x => x.ToStatus == MembershipStatus.CANCELLED);
        if (ended is null)
            return null;
        var suspended = ended.FromStatus == MembershipStatus.SUSPENDED ? history.LastOrDefault(x => x.ToStatus == MembershipStatus.SUSPENDED && x.OccurredAt <= ended.OccurredAt) : null;
        return new(ended.EventType, ended.OccurredAt, ended.Reason, member.CreatedAt, suspended?.OccurredAt, suspended?.Reason);
    }

    public async Task EnsureAvailableAsync(Guid companyId, Guid tenantId, Guid? exceptApplicationId, CancellationToken ct)
    {
        var member = await store.FindAsync<Membership>(x => x.CompanyId == companyId && x.TenantId == tenantId, ct);
        Rules.Require(member is null || member.Status == MembershipStatus.CANCELLED, 409, "MEMBERSHIP_ALREADY_EXISTS");
        // A request past its review deadline no longer blocks a new one.
        var now = clock.GetUtcNow();
        var open = await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && x.TenantId == tenantId && x.ApplicationId != exceptApplicationId && x.Status == MembershipApplicationStatus.SUBMITTED, ct);
        Rules.Require(open.All(x => MembershipApplicationRules.Settle(x, now).Status == MembershipApplicationStatus.EXPIRED), 409, "MEMBERSHIP_APPLICATION_ALREADY_EXISTS");
    }

    public async Task SaveAsync(MembershipApplication application, CancellationToken ct)
    {
        application.UpdatedAt = clock.GetUtcNow();
        // Submission and review share the application concurrency token.
        store.Touch(application);
        await store.SaveAsync(ct);
    }

    /// <summary>Asking to join answers an invitation still open from that association, so it does not keep waiting for a reply.
    /// Returns the invitation the request came from (the newest one), or null when none is open. Runs under the association's
    /// lock; the row lock settles a cancellation at the same moment.</summary>
    public async Task<Guid?> AcceptOpenInvitationAsync(Guid companyId, Guid tenantId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var open = await store.ListAsync<MembershipInvitation>(x => x.TenantId == tenantId && x.CompanyId == companyId && x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt > now, ct);
        Guid? source = null;
        foreach (var candidate in open.OrderByDescending(x => x.CreatedAt))
        {
            var invitation = await memberships.LockInvitationAsync(candidate.InvitationId, tenantId, null, ct);
            if (invitation?.Status != MembershipInvitationStatus.PENDING)
                continue;
            invitation.Status = MembershipInvitationStatus.ACCEPTED;
            invitation.RespondedByAccountId = actor.AccountId;
            invitation.RespondedAt = now;
            source ??= invitation.InvitationId;
        }

        return source;
    }

    /// <summary>Sends a join request to the association: there is no draft, and the association has 30 days to decide.
    /// Used both when the company applies and when it accepts an invitation.</summary>
    public async Task<MembershipApplicationView> ApplicationCreateSubmittedInTransactionAsync(Company company, Guid tenantId, Guid? invitationId, CancellationToken ct){
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
        await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
        await EnsureAvailableAsync(company.CompanyId, tenantId, null, ct);
        var now = clock.GetUtcNow();
        var application = new MembershipApplication
        {
            ApplicationId = Guid.NewGuid(),
            TenantId = tenantId,
            CompanyId = company.CompanyId,
            InvitationId = invitationId,
            Status = MembershipApplicationStatus.SUBMITTED,
            SubmittedByAccountId = actor.AccountId,
            SubmittedAt = now,
            ExpiresAt = MembershipApplicationRules.ReviewDeadline(now),
            CreatedAt = now,
            UpdatedAt = now
        };
        store.Add(application);
        store.Add(MembershipNotifications.JoinRequested(application, now));
        // SA has already reviewed the business dossier. Joining a tenant does not
        // create a second set of document/information requirements.
        await store.SaveAsync(ct);
        return await ViewAsync(application, ct);
    }

}
