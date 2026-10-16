using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipApplicationService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage)
{
    private async Task<Company> OwnerCompanyAsync(Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(id, ct);
        return await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    }
    private async Task<MembershipApplication> OwnerApplicationAsync(Guid id, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        var application = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == id, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        await actor.OwnerAsync(application.CompanyId, ct);
        return application;
    }
    private async Task<MembershipApplication> ReviewApplicationAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipApplication>(x => x.TenantId == tenantId && x.ApplicationId == id, ct)
            ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
    }
    private async Task<MembershipApplicationView> ViewAsync(MembershipApplication application, CancellationToken ct, bool association = false)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == application.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // Company facts and approved evidence only; B2B conversations remain separate.
        return new(application, new(company.CompanyId, company.TaxId, company.LegalName, company.DisplayName, company.Status,
            company.FoundedDate, company.Description, company.Email, company.Phone, company.Address),
            association && application.Status == MembershipApplicationStatus.DRAFT ? null : await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct));
    }
    public Task<MembershipApplicationView> CreateAsync(Guid companyId, ApplicationCreateInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var company = await OwnerCompanyAsync(companyId, ct);
        return await CreateDraftInTransactionAsync(company, input.TenantId, null, ct);
    }, ct);
    // Both direct creation and authorized invitation acceptance own the outer local transaction.
    // No second workflow or snapshot policy; invitation provenance cannot be supplied by a public DTO.
    internal async Task<MembershipApplicationView> CreateDraftInTransactionAsync(Company company, Guid tenantId, Guid? invitationId, CancellationToken ct)
    {
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
        await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
        var now = clock.GetUtcNow();
        var application = new MembershipApplication { ApplicationId = Guid.NewGuid(), TenantId = tenantId, CompanyId = company.CompanyId,
            InvitationId = invitationId, Status = MembershipApplicationStatus.DRAFT, SubmittedByAccountId = actor.AccountId,
            CreatedAt = now, UpdatedAt = now };
        store.Add(application);
        // SA has already reviewed the business dossier. Joining a tenant does not
        // create a second set of document/information requirements.
        await store.SaveAsync(ct); return await ViewAsync(application, ct);
    }
    public async Task<MembershipApplicationView> GetAsync(Guid id, CancellationToken ct) => await ViewAsync(await OwnerApplicationAsync(id, ct), ct);
    public async Task<MembershipApplicationView> ReviewAsync(Guid tenantId, Guid id, CancellationToken ct) => await ViewAsync(await ReviewApplicationAsync(tenantId, id, ct), ct, true);
    /// <summary>The owner's own join applications to every association, newest first.</summary>
    public async Task<MembershipPage<MembershipApplication>> ListOwnedAsync(Guid companyId, MembershipApplicationStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        // A company applies to a handful of associations; ordering in memory keeps newest-first paging simple.
        var all = (await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && (status == null || x.Status == status), ct))
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId).ToArray();
        return new(all.Skip((page - 1) * size).Take(size).ToArray(), page, size, all.Length);
    }
    public async Task<MembershipPage<MembershipApplication>> ListAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.ApplicationsAsync(tenantId, status, search, page, size, ct);
    }
    private async Task SaveAsync(MembershipApplication application, CancellationToken ct)
    {
        application.UpdatedAt = clock.GetUtcNow();
        // Submission and review share the application concurrency token.
        store.Touch(application); await store.SaveAsync(ct);
    }
    public Task<MembershipApplicationView> SubmitAsync(Guid id, VersionCommand input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await OwnerApplicationAsync(id, ct);
        Rules.Version(application.Version, input.Version);
        Rules.Require(application.Status == MembershipApplicationStatus.DRAFT,
            409, "INVALID_APPLICATION_TRANSITION");
        var company = await OwnerCompanyAsync(application.CompanyId, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await MembershipRules.TenantAsync(tenantValidation, application.TenantId, ct);
        await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
        // Joining uses the SA-approved business dossier.
        application.Status = MembershipApplicationStatus.SUBMITTED; application.SubmittedAt = clock.GetUtcNow();
        await SaveAsync(application, ct); return await ViewAsync(application, ct);
    }, ct);
    public async Task<DocumentDownload> DownloadApprovedBusinessAsync(Guid id, Guid documentId, Guid? tenantId, CancellationToken ct)
    {
        var application = tenantId is { } tenant ? await ReviewApplicationAsync(tenant, id, ct) : await OwnerApplicationAsync(id, ct);
        Rules.Require(tenantId is null || application.Status != MembershipApplicationStatus.DRAFT, 403, "JOIN_REQUEST_NOT_SUBMITTED");
        var registration = await ApprovedBusinessProfile.RequireAsync(store, application.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId, ct)
            ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
    public Task<MembershipApplicationView> RejectAsync(Guid tenantId, Guid id, ApplicationRejectionInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await ReviewApplicationAsync(tenantId, id, ct);
        Rules.Version(application.Version, input.Version);
        Rules.Require(MembershipRules.Transition(application.Status, MembershipApplicationStatus.REJECTED), 409, "INVALID_APPLICATION_TRANSITION");
        Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
        application.Status = MembershipApplicationStatus.REJECTED; application.DecisionReason = input.Reason;
        application.ReviewedByAccountId = actor.AccountId; application.ReviewedAt = clock.GetUtcNow();
        // Committed with the decision; the Business Owner is notified after commit by the outbox dispatcher.
        store.Add(MembershipNotifications.JoinRejected(application, application.ReviewedAt.Value));
        await SaveAsync(application, ct); return await ViewAsync(application, ct);
    }, ct);
}
