using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction;
public sealed class ApplicationCreateDraftInTransactionCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<ApplicationCreateDraftInTransactionCommand, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(ApplicationCreateDraftInTransactionCommand request, CancellationToken ct)
    {
        var company = request.company;
        var tenantId = request.tenantId;
        var invitationId = request.invitationId;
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
            Status = MembershipApplicationStatus.DRAFT,
            SubmittedByAccountId = actor.AccountId,
            CreatedAt = now,
            UpdatedAt = now
        };
        store.Add(application);
        // SA has already reviewed the business dossier. Joining a tenant does not
        // create a second set of document/information requirements.
        await store.SaveAsync(ct);
        return await ViewAsync(application, ct);
    }
}
