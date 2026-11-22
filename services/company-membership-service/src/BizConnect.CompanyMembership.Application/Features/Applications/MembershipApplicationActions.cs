using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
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
        return application;
    }

    public async Task<MembershipApplication> ReviewApplicationAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipApplication>(x => x.TenantId == tenantId && x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
    }

    public async Task<MembershipApplicationView> ViewAsync(MembershipApplication application, CancellationToken ct, bool association = false)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == application.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // Company facts and approved evidence only; B2B conversations remain separate. The association sees neither a
        // draft nor a request the company has withdrawn: only who asked, so the record keeps its history.
        if (association && application.Status is MembershipApplicationStatus.DRAFT or MembershipApplicationStatus.WITHDRAWN)
            return new(application, new(company.CompanyId, string.Empty, company.LegalName, company.DisplayName, company.Status, null, null, null, null, null));
        return new(application, new(company.CompanyId, company.TaxId, company.LegalName, company.DisplayName, company.Status, company.FoundedDate, company.Description, company.Email, company.Phone, company.Address), await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct));
    }

    public async Task EnsureAvailableAsync(Guid companyId, Guid tenantId, Guid? exceptApplicationId, CancellationToken ct)
    {
        var member = await store.FindAsync<Membership>(x => x.CompanyId == companyId && x.TenantId == tenantId, ct);
        Rules.Require(member is null || member.Status == MembershipStatus.CANCELLED, 409, "MEMBERSHIP_ALREADY_EXISTS");
        var open = await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && x.TenantId == tenantId && x.ApplicationId != exceptApplicationId && (x.Status == MembershipApplicationStatus.DRAFT || x.Status == MembershipApplicationStatus.SUBMITTED), ct);
        Rules.Require(open.Count == 0, 409, "MEMBERSHIP_APPLICATION_ALREADY_EXISTS");
    }

    public async Task SaveAsync(MembershipApplication application, CancellationToken ct)
    {
        application.UpdatedAt = clock.GetUtcNow();
        // Submission and review share the application concurrency token.
        store.Touch(application);
        await store.SaveAsync(ct);
    }

    /// <summary>Formerly the internal request ApplicationCreateDraftInTransactionCommand.</summary>
    public async Task<MembershipApplicationView> ApplicationCreateDraftInTransactionAsync(Company company, Guid tenantId, Guid? invitationId, CancellationToken ct){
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

    /// <summary>Formerly the internal request ApplicationCreateSubmittedInTransactionCommand.</summary>
    public async Task<MembershipApplicationView> ApplicationCreateSubmittedInTransactionAsync(Company company, Guid tenantId, Guid invitationId, CancellationToken ct){
        var view = await this.ApplicationCreateDraftInTransactionAsync(company, tenantId, invitationId, ct);
        view.Application.Status = MembershipApplicationStatus.SUBMITTED;
        view.Application.SubmittedAt = clock.GetUtcNow();
        await SaveAsync(view.Application, ct);
        return view;
    }
}
