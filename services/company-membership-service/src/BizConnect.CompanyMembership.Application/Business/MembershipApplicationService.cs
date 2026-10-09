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
    private async Task<MembershipTier?> TierAsync(Guid tenantId, Guid? tierId, CancellationToken ct)
    {
        if (tierId is null) return null;
        var tier = await store.FindAsync<MembershipTier>(x => x.TierId == tierId && x.TenantId == tenantId, ct)
            ?? throw new BusinessException(404, "TIER_NOT_FOUND");
        Rules.Require(MembershipRules.TierSelectable(tenantId, tier), 409, "TIER_NOT_ACTIVE");
        return tier;
    }
    private async Task<MembershipApplicationView> ViewAsync(MembershipApplication application, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == application.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        var tier = application.RequestedTierId is { } id ? await store.FindAsync<MembershipTier>(x => x.TierId == id && x.TenantId == application.TenantId, ct) : null;
        // A review is not blanket access to private CompanyContact/representative/B2B data.
        return new(application, new(company.CompanyId, company.TaxId, company.LegalName, company.DisplayName, company.Status,
            company.FoundedDate, company.WebsiteUrl, company.Description, company.CompanySize), tier,
            await store.ListAsync<MembershipApplicationRequirement>(x => x.ApplicationId == application.ApplicationId, ct),
            await store.ListAsync<MembershipApplicationDocument>(x => x.ApplicationId == application.ApplicationId, ct),
            (await store.ListAsync<MembershipInformationRequest>(x => x.ApplicationId == application.ApplicationId, ct))
                .OrderBy(x => x.RequestedAt).ThenBy(x => x.InformationRequestId).ToArray());
    }
    public Task<MembershipApplicationView> CreateAsync(Guid companyId, ApplicationCreateInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var company = await OwnerCompanyAsync(companyId, ct);
        return await CreateDraftInTransactionAsync(company, input.TenantId, input.RequestedTierId, null, ct);
    }, ct);
    // Both direct creation and authorized invitation acceptance own the outer local transaction.
    // No second workflow or snapshot policy; invitation provenance cannot be supplied by a public DTO.
    internal async Task<MembershipApplicationView> CreateDraftInTransactionAsync(Company company, Guid tenantId, Guid? requestedTierId, Guid? invitationId, CancellationToken ct)
    {
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
        await TierAsync(tenantId, requestedTierId, ct);
        var now = clock.GetUtcNow();
        var application = new MembershipApplication { ApplicationId = Guid.NewGuid(), TenantId = tenantId, CompanyId = company.CompanyId,
            InvitationId = invitationId, RequestedTierId = requestedTierId, Status = MembershipApplicationStatus.DRAFT, SubmittedByAccountId = actor.AccountId,
            CreatedAt = now, UpdatedAt = now };
        store.Add(application);
        // Snapshot once at DRAFT creation, including all ACTIVE target-Tenant requirements.
        var definitions = await store.ListAsync<MembershipRequirement>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE, ct);
        foreach (var definition in definitions) store.Add(MembershipRules.Snapshot(application.ApplicationId, definition, now));
        await store.SaveAsync(ct); return await ViewAsync(application, ct);
    }
    public async Task<MembershipApplicationView> GetAsync(Guid id, CancellationToken ct) => await ViewAsync(await OwnerApplicationAsync(id, ct), ct);
    public async Task<MembershipApplicationView> ReviewAsync(Guid tenantId, Guid id, CancellationToken ct) => await ViewAsync(await ReviewApplicationAsync(tenantId, id, ct), ct);
    public async Task<MembershipPage<MembershipApplication>> ListAsync(Guid tenantId, MembershipApplicationStatus? status, Guid? companyId, string? search, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.ApplicationsAsync(tenantId, status, companyId, search, page, size, ct);
    }
    private async Task<MembershipApplication> EditableAsync(Guid id, long? version, CancellationToken ct)
    {
        var application = await OwnerApplicationAsync(id, ct);
        Rules.Version(application.Version, version);
        Rules.Require(MembershipRules.Editable(application.Status), 409, "APPLICATION_NOT_EDITABLE");
        return application;
    }
    private async Task SaveAsync(MembershipApplication application, CancellationToken ct)
    {
        application.UpdatedAt = clock.GetUtcNow();
        // Child responses/documents/information requests share the existing application concurrency token.
        store.Touch(application); await store.SaveAsync(ct);
    }
    public Task<MembershipApplicationView> UpdateAsync(Guid id, ApplicationUpdateInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await EditableAsync(id, input.Version, ct);
        await TierAsync(application.TenantId, input.RequestedTierId, ct);
        application.RequestedTierId = input.RequestedTierId;
        await SaveAsync(application, ct); return await ViewAsync(application, ct);
    }, ct);
    public async Task<IReadOnlyList<MembershipApplicationRequirement>> RequirementsAsync(Guid id, CancellationToken ct)
    { await OwnerApplicationAsync(id, ct); return await store.ListAsync<MembershipApplicationRequirement>(x => x.ApplicationId == id, ct); }
    public Task<MembershipApplicationRequirement> RespondRequirementAsync(Guid id, Guid requirementId, InformationResponseInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await EditableAsync(id, input.Version, ct);
        var requirement = await store.FindAsync<MembershipApplicationRequirement>(x => x.ApplicationId == id && x.ApplicationRequirementId == requirementId, ct)
            ?? throw new BusinessException(404, "APPLICATION_REQUIREMENT_NOT_FOUND");
        Rules.Require(requirement.RequirementTypeSnapshot == RequirementType.INFORMATION, 400, "INFORMATION_REQUIREMENT_REQUIRED");
        requirement.ResponseText = input.ResponseText; requirement.CompletedAt = string.IsNullOrWhiteSpace(input.ResponseText) ? null : clock.GetUtcNow();
        requirement.UpdatedAt = clock.GetUtcNow();
        await SaveAsync(application, ct); return requirement;
    }, ct);
    public async Task<IReadOnlyList<MembershipApplicationDocument>> DocumentsAsync(Guid id, CancellationToken ct)
    { await OwnerApplicationAsync(id, ct); return await store.ListAsync<MembershipApplicationDocument>(x => x.ApplicationId == id, ct); }
    public Task<MembershipApplicationDocument> WriteDocumentAsync(Guid id, Guid? documentId, ApplicationDocumentInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await EditableAsync(id, input.Version, ct);
        MembershipApplicationRequirement? requirement = null;
        if (input.ApplicationRequirementId is { } requirementId)
        {
            requirement = await store.FindAsync<MembershipApplicationRequirement>(x => x.ApplicationId == id && x.ApplicationRequirementId == requirementId, ct)
                ?? throw new BusinessException(404, "APPLICATION_REQUIREMENT_NOT_FOUND");
            Rules.Require(requirement.RequirementTypeSnapshot == RequirementType.DOCUMENT, 400, "DOCUMENT_REQUIREMENT_REQUIRED");
        }
        await storage.ReadAsync("membership", id, input.ObjectKey, input.ChecksumSha256, input.FileName, ct);
        var document = documentId is null ? new MembershipApplicationDocument { DocumentId = Guid.NewGuid(), ApplicationId = id, UploadedAt = clock.GetUtcNow() }
            : await store.FindAsync<MembershipApplicationDocument>(x => x.ApplicationId == id && x.DocumentId == documentId, ct)
                ?? throw new BusinessException(404, "APPLICATION_DOCUMENT_NOT_FOUND");
        document.ApplicationRequirementId = input.ApplicationRequirementId; document.DocumentType = input.DocumentType;
        document.FileName = input.FileName; document.ObjectKey = input.ObjectKey; document.ChecksumSha256 = input.ChecksumSha256;
        if (documentId is null) store.Add(document);
        if (requirement is not null) { requirement.CompletedAt = clock.GetUtcNow(); requirement.UpdatedAt = clock.GetUtcNow(); }
        // Completeness is derived from actual linked documents, not completed_at alone.
        await SaveAsync(application, ct); return document;
    }, ct);
    public Task<MembershipApplicationView> SubmitAsync(Guid id, VersionCommand input, bool resubmit, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await OwnerApplicationAsync(id, ct);
        Rules.Version(application.Version, input.Version);
        Rules.Require(application.Status == (resubmit ? MembershipApplicationStatus.NEED_MORE_INFO : MembershipApplicationStatus.DRAFT),
            409, "INVALID_APPLICATION_TRANSITION");
        var company = await OwnerCompanyAsync(application.CompanyId, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await MembershipRules.TenantAsync(tenantValidation, application.TenantId, ct);
        await TierAsync(application.TenantId, application.RequestedTierId, ct);
        var requirements = await store.ListAsync<MembershipApplicationRequirement>(x => x.ApplicationId == id, ct);
        var documents = await store.ListAsync<MembershipApplicationDocument>(x => x.ApplicationId == id, ct);
        MembershipRules.Complete(requirements, documents);
        await DocumentEvidence.MembershipAsync(storage, id, documents, ct);
        if (resubmit)
        {
            var requests = await store.ListAsync<MembershipInformationRequest>(x => x.ApplicationId == id, ct);
            Rules.Require(requests.All(x => x.Status != InformationRequestStatus.OPEN), 409, "OPEN_INFORMATION_REQUESTS");
            foreach (var request in requests.Where(x => x.Status == InformationRequestStatus.RESPONDED))
            {
                var tracked = await store.FindAsync<MembershipInformationRequest>(x => x.InformationRequestId == request.InformationRequestId && x.ApplicationId == id, ct);
                tracked!.Status = InformationRequestStatus.CLOSED;
            }
        }
        application.Status = MembershipApplicationStatus.SUBMITTED; application.SubmittedAt = clock.GetUtcNow();
        await SaveAsync(application, ct); return await ViewAsync(application, ct);
    }, ct);
    public Task<MembershipInformationRequest> MoreInfoAsync(Guid tenantId, Guid id, MoreInformationInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await ReviewApplicationAsync(tenantId, id, ct);
        Rules.Version(application.Version, input.Version);
        Rules.Require(MembershipRules.Transition(application.Status, MembershipApplicationStatus.NEED_MORE_INFO), 409, "INVALID_APPLICATION_TRANSITION");
        Rules.Require(!string.IsNullOrWhiteSpace(input.Message), 400, "MESSAGE_REQUIRED");
        var request = new MembershipInformationRequest { InformationRequestId = Guid.NewGuid(), ApplicationId = id,
            RequestedByAccountId = actor.AccountId, Message = input.Message, Status = InformationRequestStatus.OPEN, RequestedAt = clock.GetUtcNow() };
        store.Add(request); application.Status = MembershipApplicationStatus.NEED_MORE_INFO;
        await SaveAsync(application, ct); return request;
    }, ct);
    public async Task<IReadOnlyList<MembershipInformationRequest>> RequestsAsync(Guid id, CancellationToken ct)
    { await OwnerApplicationAsync(id, ct); return (await store.ListAsync<MembershipInformationRequest>(x => x.ApplicationId == id, ct)).OrderBy(x => x.RequestedAt).ThenBy(x => x.InformationRequestId).ToArray(); }
    public Task<MembershipInformationRequest> RespondRequestAsync(Guid id, Guid requestId, InformationRequestResponseInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await EditableAsync(id, input.Version, ct);
        Rules.Require(application.Status == MembershipApplicationStatus.NEED_MORE_INFO, 409, "INVALID_APPLICATION_TRANSITION");
        var request = await store.FindAsync<MembershipInformationRequest>(x => x.ApplicationId == id && x.InformationRequestId == requestId, ct)
            ?? throw new BusinessException(404, "INFORMATION_REQUEST_NOT_FOUND");
        Rules.Require(MembershipRules.InformationTransition(request.Status, InformationRequestStatus.RESPONDED), 409, "INVALID_INFORMATION_REQUEST_TRANSITION");
        Rules.Require(!string.IsNullOrWhiteSpace(input.ResponseMessage), 400, "RESPONSE_REQUIRED");
        request.Status = InformationRequestStatus.RESPONDED; request.ResponseMessage = input.ResponseMessage; request.RespondedAt = clock.GetUtcNow();
        await SaveAsync(application, ct); return request;
    }, ct);
    public async Task<MembershipApplicationDocument> UploadAsync(Guid id, Guid? documentId, long? version, Guid? requirementId, string documentType, string fileName, string contentType, Stream content, CancellationToken ct)
    {
        await EditableAsync(id, version, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255, 400, "INVALID_DOCUMENT_METADATA");
        var stored = await storage.PutAsync("membership", id, content, contentType, ct);
        try { return await WriteDocumentAsync(id, documentId, new ApplicationDocumentInput { Version = version, ApplicationRequirementId = requirementId, DocumentType = documentType,
            FileName = Path.GetFileName(fileName.Replace('\\', '/')), ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256 }, ct); }
        catch { await storage.DeleteAsync("membership", id, stored.ObjectKey, CancellationToken.None); throw; }
    }
    public async Task<DocumentDownload> DownloadAsync(Guid id, Guid documentId, Guid? tenantId, CancellationToken ct)
    {
        if (tenantId is { } tenant) await ReviewApplicationAsync(tenant, id, ct); else await OwnerApplicationAsync(id, ct);
        var doc = await store.FindAsync<MembershipApplicationDocument>(x => x.ApplicationId == id && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("membership", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
    public Task<MembershipApplicationView> RejectAsync(Guid tenantId, Guid id, ApplicationRejectionInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var application = await ReviewApplicationAsync(tenantId, id, ct);
        Rules.Version(application.Version, input.Version);
        Rules.Require(MembershipRules.Transition(application.Status, MembershipApplicationStatus.REJECTED), 409, "INVALID_APPLICATION_TRANSITION");
        Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
        application.Status = MembershipApplicationStatus.REJECTED; application.DecisionReason = input.Reason;
        application.ReviewedByAccountId = actor.AccountId; application.ReviewedAt = clock.GetUtcNow();
        await SaveAsync(application, ct); return await ViewAsync(application, ct);
    }, ct);
}
