using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications;
public abstract class MembershipApplicationContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ITargetTenantValidation tenantValidation = tenantValidation;
    protected readonly IDocumentStorage storage = storage;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
    protected async Task<Company> OwnerCompanyAsync(Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(id, ct);
        return await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    }

    protected async Task<MembershipApplication> OwnerApplicationAsync(Guid id, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        var application = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        await actor.OwnerAsync(application.CompanyId, ct);
        return application;
    }

    protected async Task<MembershipApplication> ReviewApplicationAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipApplication>(x => x.TenantId == tenantId && x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
    }

    protected async Task<MembershipApplicationView> ViewAsync(MembershipApplication application, CancellationToken ct, bool association = false)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == application.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // Company facts and approved evidence only; B2B conversations remain separate.
        return new(application, new(company.CompanyId, company.TaxId, company.LegalName, company.DisplayName, company.Status, company.FoundedDate, company.Description, company.Email, company.Phone, company.Address), association && application.Status == MembershipApplicationStatus.DRAFT ? null : await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct));
    }

    protected async Task EnsureAvailableAsync(Guid companyId, Guid tenantId, Guid? exceptApplicationId, CancellationToken ct)
    {
        var member = await store.FindAsync<Membership>(x => x.CompanyId == companyId && x.TenantId == tenantId, ct);
        Rules.Require(member is null || member.Status == MembershipStatus.CANCELLED, 409, "MEMBERSHIP_ALREADY_EXISTS");
        var open = await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && x.TenantId == tenantId && x.ApplicationId != exceptApplicationId && (x.Status == MembershipApplicationStatus.DRAFT || x.Status == MembershipApplicationStatus.SUBMITTED), ct);
        Rules.Require(open.Count == 0, 409, "MEMBERSHIP_APPLICATION_ALREADY_EXISTS");
    }

    protected async Task SaveAsync(MembershipApplication application, CancellationToken ct)
    {
        application.UpdatedAt = clock.GetUtcNow();
        // Submission and review share the application concurrency token.
        store.Touch(application);
        await store.SaveAsync(ct);
    }
}
