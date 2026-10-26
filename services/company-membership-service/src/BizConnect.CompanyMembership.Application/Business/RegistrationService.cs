using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class RegistrationService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage)
{
    public async Task<RegistrationView> CreateAsync(RegistrationInput input, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        // Share the catalog lock with industry updates; the applicant unique index also guards duplicate companies.
        return await store.SerializedAsync(IndustryCatalogService.LockId, async () =>
        {
            Rules.Require(await store.CountAsync<BusinessRegistration>(x => x.ApplicantAccountId == actor.AccountId, ct) == 0,
                409, "REGISTRATION_ALREADY_EXISTS");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            Rules.Require(!await store.TaxIdInUseAsync(taxId, null, ct),
                409, "COMPANY_TAX_ID_IN_USE");
            var now = clock.GetUtcNow();
            var company = new Company { CompanyId = Guid.NewGuid(), TaxId = taxId, LegalName = input.LegalName.Trim(),
                Status = CompanyStatus.PENDING_VERIFICATION, CreatedAt = now, UpdatedAt = now };
            Apply(company, input);
            await ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
            var registration = new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = company.CompanyId,
                ApplicantAccountId = actor.AccountId, Status = BusinessRegistrationStatus.DRAFT, CreatedAt = now, UpdatedAt = now };
            store.Add(company); store.Add(registration);
            await store.SaveAsync(ct);
            return await ViewAsync(registration, company, ct);
        }, ct);
    }
    private async Task<BusinessRegistration> LoadAsync(Guid id, bool admin, CancellationToken ct)
    {
        if (admin) await actor.SuperAdminAsync(ct); else await actor.ApplicantAsync(ct);
        var registration = await store.FindAsync<BusinessRegistration>(x => x.RegistrationId == id, ct)
            ?? throw new BusinessException(404, "REGISTRATION_NOT_FOUND");
        Rules.Require(admin || registration.ApplicantAccountId == actor.AccountId, 403, "REGISTRATION_OWNER_REQUIRED");
        return registration;
    }
    private async Task<Company> CompanyAsync(BusinessRegistration registration, CancellationToken ct) =>
        await store.FindAsync<Company>(x => x.CompanyId == registration.CompanyId, ct)
            ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    public async Task<RegistrationView> GetAsync(Guid id, bool admin, CancellationToken ct)
    {
        var registration = await LoadAsync(id, admin, ct);
        return await ViewAsync(registration, await CompanyAsync(registration, ct), ct);
    }
    /// <summary>The caller's own registrations only: the applicant is the authenticated account, never a parameter.</summary>
    public async Task<MyRegistrationPage> MineAsync(BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct); Rules.Page(page, pageSize);
        return await store.MyRegistrationsAsync(actor.AccountId, status, page, pageSize, ct);
    }
    public async Task<RegistrationPage> ListAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.RegistrationsAsync(status, search, page, pageSize, ct);
    }
    public async Task<RegistrationView> EditAsync(Guid id, RegistrationInput input, CancellationToken ct) =>
        await store.SerializedAsync(IndustryCatalogService.LockId, async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await CompanyAsync(registration, ct);
            Rules.Version(company.Version, input.CompanyVersion);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            Rules.Require(!await store.TaxIdInUseAsync(taxId, company.CompanyId, ct),
                409, "COMPANY_TAX_ID_IN_USE");
            // A no-op save must not qualify as a correction after a review decision.
            var industryChanged = await ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
            if (!Changed(company, input) && !industryChanged) return await ViewAsync(registration, company, ct);
            company.TaxId = taxId; company.LegalName = input.LegalName.Trim(); Apply(company, input);
            company.UpdatedAt = registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(company); store.Touch(registration);
            await store.SaveAsync(ct);
            return await ViewAsync(registration, company, ct);
        }, ct);
    public async Task<RegistrationView> TransitionAsync(Guid id, BusinessRegistrationStatus target, ReviewCommand input,
        bool admin, bool resubmit, CancellationToken ct) => await store.SerializedAsync(DocumentTypeCatalogService.LockId, async () =>
    {
        var registration = await LoadAsync(id, admin, ct);
        Rules.Version(registration.Version, input.Version);
        // Separate routes cannot become an arbitrary workflow command.
        Rules.Require(admin ? target is BusinessRegistrationStatus.UNDER_REVIEW or BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED
            : target == BusinessRegistrationStatus.SUBMITTED && (resubmit
                ? registration.Status is BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.REJECTED
                : registration.Status == BusinessRegistrationStatus.DRAFT),
            409, "INVALID_REGISTRATION_TRANSITION");
        Rules.Require(Rules.Transition(registration.Status, target), 409, "INVALID_REGISTRATION_TRANSITION");
        if (target == BusinessRegistrationStatus.NEED_MORE_INFO)
            Rules.Require(!string.IsNullOrWhiteSpace(input.Reason), 400, "REASON_REQUIRED");
        var company = await CompanyAsync(registration, ct);
        if (resubmit)
        {
            var history = await store.ListAsync<BusinessRegistrationHistory>(x => x.RegistrationId == id, ct);
            var returnedAt = history.Where(x => x.ToStatus is BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.REJECTED)
                .Select(x => (DateTimeOffset?)x.ChangedAt).Max();
            var documents = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id, ct);
            Rules.Require(returnedAt is { } returned && (company.UpdatedAt > returned || registration.UpdatedAt > returned || documents.Any(x => x.UploadedAt > returned)),
                400, "REGISTRATION_SUPPLEMENT_REQUIRED");
        }
        if (target is BusinessRegistrationStatus.SUBMITTED or BusinessRegistrationStatus.APPROVED)
        {
            Rules.Require(await store.CountAsync<BusinessRegistration>(x => x.ApplicantAccountId == registration.ApplicantAccountId
                && x.RegistrationId != registration.RegistrationId, ct) == 0, 409, "REGISTRATION_ACCOUNT_CONFLICT");
            CompanyProfileRules.Validate(company, clock);
            await DocumentEvidence.RegistrationAsync(store, storage, id, ct);
        }
        var now = clock.GetUtcNow();
        var previous = registration.Status;
        var decisionReason = target == BusinessRegistrationStatus.NEED_MORE_INFO ? input.Reason?.Trim() : null;
        registration.Status = target; registration.UpdatedAt = now;
        if (target == BusinessRegistrationStatus.SUBMITTED) registration.SubmittedAt ??= now;
        if (resubmit)
        {
            // The old decision remains immutable in history; the new review has no decision yet.
            registration.DecisionReason = null;
            registration.ReviewedAt = null;
            registration.ReviewedByAccountId = null;
        }
        if (admin) registration.ReviewedByAccountId = actor.AccountId;
        if (target is BusinessRegistrationStatus.APPROVED or BusinessRegistrationStatus.NEED_MORE_INFO)
        { registration.ReviewedAt = now; registration.DecisionReason = decisionReason; }
        store.Add(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = id,
            FromStatus = previous, ToStatus = target, Reason = admin ? decisionReason : null,
            ChangedByAccountId = actor.AccountId, ChangedAt = now });
        if (target == BusinessRegistrationStatus.APPROVED)
        {
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "INVALID_COMPANY_STATE");
            company.Status = CompanyStatus.ACTIVE; company.VerifiedAt = company.UpdatedAt = now;
            // Commit approval and its authoritative owner evidence together. Delivery runs after commit.
            store.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = "BusinessRegistrationApproved",
                AggregateType = "BusinessRegistration", AggregateId = id, PayloadVersion = 1,
                Payload = JsonSerializer.Serialize(new { registrationId = id, companyId = company.CompanyId,
                    applicantAccountId = registration.ApplicantAccountId, approvedAt = now,
                    lifecycleVersion = checked(company.Version + 1) }),
                OccurredAt = now, Status = OutboxStatus.PENDING });
        }
        await store.SaveAsync(ct);
        return await ViewAsync(registration, company, ct);
    }, ct);
    public async Task<IReadOnlyList<BusinessRegistrationHistory>> HistoryAsync(Guid id, bool admin, CancellationToken ct)
    {
        await LoadAsync(id, admin, ct);
        return (await store.ListAsync<BusinessRegistrationHistory>(x => x.RegistrationId == id, ct)).OrderBy(x => x.ChangedAt).ThenBy(x => x.HistoryId).ToArray();
    }
    public async Task<IReadOnlyList<RegistrationDocumentView>> DocumentsAsync(Guid id, bool admin, CancellationToken ct)
    {
        await LoadAsync(id, admin, ct);
        return await RegistrationDocumentViews.ReadAsync(store, id, ct);
    }
    public async Task<BusinessRegistrationDocument> AddDocumentAsync(Guid id, DocumentInput input, CancellationToken ct) =>
        await store.SerializedAsync(DocumentTypeCatalogService.LockId, async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            Rules.Require(!string.IsNullOrWhiteSpace(input.FileName) && input.FileName.Length <= 255 && !input.FileName.Any(char.IsControl), 400, "INVALID_DOCUMENT_METADATA");
            await DocumentTypeCatalogService.RequireActiveAsync(store, input.DocumentType, ct);
            Rules.Require(await store.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentType == input.DocumentType, ct) == 0,
                409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
            var file = await storage.ReadAsync("registration", id, input.ObjectKey, input.ChecksumSha256, input.FileName, ct);
            await DocumentEvidence.EnsureUploadLimitAsync(store, storage, id, file, ct);
            var document = new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = id,
                DocumentType = input.DocumentType, FileName = file.FileName, ObjectKey = input.ObjectKey,
                ContentType = file.ContentType, ChecksumSha256 = input.ChecksumSha256, UploadedAt = clock.GetUtcNow() };
            registration.UpdatedAt = clock.GetUtcNow(); store.Touch(registration); store.Add(document);
            await store.SaveAsync(ct); return document;
        }, ct);
    public async Task<BusinessRegistrationDocument> UploadAsync(Guid id, long? version, string documentType, string fileName, string contentType, Stream content, CancellationToken ct)
    {
        var registration = await LoadAsync(id, false, ct); Rules.Version(registration.Version, version);
        Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255, 400, "INVALID_DOCUMENT_METADATA");
        await DocumentTypeCatalogService.RequireActiveAsync(store, documentType, ct);
        Rules.Require(await store.CountAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentType == documentType, ct) == 0,
            409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
        var stored = await storage.PutAsync("registration", id, content, contentType, ct);
        try { return await AddDocumentAsync(id, new DocumentInput { Version = version, DocumentType = documentType,
            FileName = Path.GetFileName(fileName.Replace('\\', '/')), ObjectKey = stored.ObjectKey, ContentType = stored.ContentType, ChecksumSha256 = stored.ChecksumSha256 }, ct); }
        catch { await storage.DeleteAsync("registration", id, stored.ObjectKey, CancellationToken.None); throw; }
    }
    public async Task DeleteDocumentAsync(Guid id, Guid documentId, VersionCommand input, CancellationToken ct)
    {
        var key = await store.TransactionAsync(async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await CompanyAsync(registration, ct);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            var document = await store.FindAsync<BusinessRegistrationDocument>(
                x => x.RegistrationId == id && x.DocumentId == documentId, ct)
                ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            store.Remove(document);
            registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(registration);
            await store.SaveAsync(ct);
            return await store.CountAsync<BusinessRegistrationDocument>(
                x => x.RegistrationId == id && x.ObjectKey == document.ObjectKey, ct) == 0 ? document.ObjectKey : null;
        }, ct);
        // File removal follows the committed metadata change, so a rollback cannot break a live dossier.
        if (key is not null) await storage.DeleteAsync("registration", id, key, CancellationToken.None);
    }
    public async Task<DocumentDownload> DownloadAsync(Guid id, Guid documentId, bool admin, CancellationToken ct)
    {
        await LoadAsync(id, admin, ct);
        var doc = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
    private async Task<RegistrationView> ViewAsync(BusinessRegistration registration, Company company, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == company.CompanyId, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return new(registration, company, industries.OrderBy(x => x.Name).Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray(),
            registration.Status == BusinessRegistrationStatus.APPROVED ? null : await DocumentEvidence.ChecklistAsync(store, registration.RegistrationId, ct));
    }
    private async Task<bool> ApplyIndustriesAsync(Guid companyId, Guid[]? ids, CancellationToken ct)
    {
        // Null preserves selections for older clients; an explicit empty list removes them.
        if (ids is null) return false;
        Rules.Require(ids.Length <= 20 && ids.All(x => x != Guid.Empty) && ids.Distinct().Count() == ids.Length, 400, "INVALID_INDUSTRY_SELECTION");
        var current = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == companyId, ct);
        var added = ids.Except(current.Select(x => x.IndustryId)).ToArray();
        var available = await store.ListAsync<Industry>(x => added.Contains(x.IndustryId) && x.Status == ActiveStatus.ACTIVE, ct);
        Rules.Require(available.Count == added.Length, 409, "INDUSTRY_NOT_ACTIVE");
        var removed = current.Where(x => !ids.Contains(x.IndustryId)).ToArray();
        foreach (var link in removed) store.Remove(link);
        foreach (var industryId in added) store.Add(new CompanyIndustry { CompanyId = companyId, IndustryId = industryId });
        return added.Length != 0 || removed.Length != 0;
    }
    private static bool Changed(Company company, RegistrationInput input) =>
        company.TaxId != CompanyProfileRules.TaxId(input.TaxId) || company.LegalName != input.LegalName.Trim() || company.DisplayName != input.DisplayName.Trim() ||
        company.FoundedDate != input.FoundedDate || company.Description != Clean(input.Description) ||
        company.LogoObjectKey != Clean(input.LogoObjectKey) || company.Email != Clean(input.Email) ||
        company.Phone != CompanyProfileRules.PhoneNumber(input.Phone) || company.Address != Clean(input.Address);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    internal static void Apply(Company company, ProfileFields input)
    {
        company.DisplayName = input.DisplayName.Trim(); company.FoundedDate = input.FoundedDate;
        company.Description = Clean(input.Description); company.LogoObjectKey = Clean(input.LogoObjectKey);
        company.Email = Clean(input.Email); company.Phone = CompanyProfileRules.PhoneNumber(input.Phone); company.Address = Clean(input.Address);
    }
}
