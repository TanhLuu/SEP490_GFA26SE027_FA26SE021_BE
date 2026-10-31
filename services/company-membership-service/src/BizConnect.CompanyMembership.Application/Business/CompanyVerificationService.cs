using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

/// <summary>
/// Verification cases of verified companies. The owner asks to change verified values (CHANGE_REQUEST); the platform
/// asks for documents again (REVERIFICATION). Only the platform decides. Every case operation runs serialized on the
/// company, so a decision, the company values and the suspension state always change together.
/// </summary>
public sealed class CompanyVerificationService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage,
    CompanySuspensionService suspensions)
{
    private const string StorageKind = "verification";

    // ---------- Owner ----------

    public async Task<VerificationCaseView> CreateChangeRequestAsync(Guid companyId, ChangeRequestInput input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await CompanyAsync(companyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            Rules.Require(await OpenCaseAsync(companyId, VerificationCaseKind.CHANGE_REQUEST, ct) is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var item = new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = companyId, Kind = VerificationCaseKind.CHANGE_REQUEST,
                Status = VerificationCaseStatus.AWAITING_OWNER, OpenedByAccountId = actor.AccountId, CreatedAt = now, UpdatedAt = now };
            await ProposeAsync(item, company, input, ct);
            store.Add(item);
            AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, null, now);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<VerificationCaseView> UpdateChangeRequestAsync(Guid companyId, Guid caseId, ChangeRequestUpdateInput input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var (item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && item.Status == VerificationCaseStatus.AWAITING_OWNER,
                409, "VERIFICATION_CASE_NOT_EDITABLE");
            await ProposeAsync(item, company, input, ct);
            item.UpdatedAt = clock.GetUtcNow(); store.Touch(item);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<CompanyVerificationDocument> UploadAsync(Guid companyId, Guid caseId, long? version, string documentType, string fileName,
        string contentType, Stream content, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName)
            && fileName.Length <= 255 && !fileName.Any(char.IsControl), 400, "INVALID_DOCUMENT_METADATA");
        await DocumentTypeCatalogService.RequireActiveAsync(store, documentType, ct);
        var target = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId && x.CompanyId == companyId, ct)
            ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        Rules.Require(target.Kind == VerificationCaseKind.CHANGE_REQUEST || target.RequestedDocumentTypes.Contains(documentType),
            409, "DOCUMENT_TYPE_NOT_REQUESTED");
        var stored = await storage.PutAsync(StorageKind, caseId, content, contentType, ct);
        try
        {
            return await store.SerializedAsync(companyId, async () =>
            {
                var (item, _) = await LoadOwnedAsync(companyId, caseId, version, ct);
                Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
                // Submitted evidence stays in history; each new submission round accepts one file per type.
                Rules.Require(await store.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentType == documentType
                    && (item.SubmittedAt == null || x.UploadedAt > item.SubmittedAt), ct) == 0, 409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
                Rules.Require(await store.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId, ct) < CompanyVerificationRules.MaximumDocuments,
                    409, "DOCUMENT_LIMIT_REACHED");
                var now = clock.GetUtcNow();
                if (item.SubmittedAt is { } submitted && now <= submitted) now = submitted.AddTicks(10);
                var document = new CompanyVerificationDocument { DocumentId = Guid.NewGuid(), CaseId = caseId, DocumentType = documentType,
                    FileName = Path.GetFileName(fileName.Replace('\\', '/')), ObjectKey = stored.ObjectKey, ContentType = stored.ContentType,
                    ChecksumSha256 = stored.ChecksumSha256, UploadedAt = now };
                item.UpdatedAt = now; store.Touch(item); store.Add(document);
                await store.SaveAsync(ct);
                return document;
            }, ct);
        }
        catch { await storage.DeleteAsync(StorageKind, caseId, stored.ObjectKey, CancellationToken.None); throw; }
    }

    public async Task DeleteDocumentAsync(Guid companyId, Guid caseId, Guid documentId, VersionCommand input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        var key = await store.SerializedAsync(companyId, async () =>
        {
            var (item, _) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
            var document = await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentId == documentId, ct)
                ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
            // Documents already submitted for review stay as evidence of what the platform saw.
            Rules.Require(item.SubmittedAt is null || document.UploadedAt > item.SubmittedAt, 409, "DOCUMENT_ALREADY_SUBMITTED");
            store.Remove(document);
            item.UpdatedAt = clock.GetUtcNow(); store.Touch(item);
            await store.SaveAsync(ct);
            return document.ObjectKey;
        }, ct);
        await storage.DeleteAsync(StorageKind, caseId, key, CancellationToken.None);
    }

    public async Task<VerificationCaseView> SubmitAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var (item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "INVALID_VERIFICATION_TRANSITION");
            var documents = await store.ListAsync<CompanyVerificationDocument>(x => x.CaseId == caseId, ct);
            if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            {
                Rules.Require(HasProposal(item), 400, "CHANGE_REQUEST_EMPTY");
                ValidateMerged(item, company);
                if (item.ProposedTaxId is not null)
                    Rules.Require(!await store.TaxIdInUseAsync(item.ProposedTaxId, companyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                if (CompanyVerificationRules.ChangesLegalIdentity(item))
                    Rules.Require(documents.Count > 0, 400, "LEGAL_CHANGE_DOCUMENT_REQUIRED");
            }
            else
            {
                var missing = item.RequestedDocumentTypes.Where(type => documents.All(x => x.DocumentType != type)).ToArray();
                Rules.Require(missing.Length == 0, 400, "REQUESTED_DOCUMENTS_MISSING");
            }
            if (item.SubmittedAt is not null)
            {
                // A case the platform returned (always with a reason) is submitted again only after the owner supplemented it;
                // a request the owner recalled to edit can be sent again as it is.
                var returns = await store.ListAsync<CompanyVerificationHistory>(x => x.CaseId == caseId
                    && x.ToStatus == VerificationCaseStatus.AWAITING_OWNER && x.Reason != null, ct);
                if (returns.Count > 0)
                {
                    var returnedAt = returns.Max(x => x.ChangedAt);
                    Rules.Require(documents.Any(x => x.UploadedAt > returnedAt) || item.UpdatedAt > returnedAt, 400, "VERIFICATION_SUPPLEMENT_REQUIRED");
                }
            }
            var now = clock.GetUtcNow();
            Move(item, VerificationCaseStatus.SUBMITTED, null, now);
            item.SubmittedAt = documents.Select(x => x.UploadedAt).Append(now).Max();
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<VerificationCaseView> CancelAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var (item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            // Only the owner's own request can be withdrawn by the owner, at any time before the platform decides;
            // a reverification is the platform's.
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && CompanyVerificationRules.IsOpen(item.Status),
                409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.CANCELLED, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    /// <summary>The owner takes a submitted change request back to edit it; it leaves the platform's queue until sent again.</summary>
    public async Task<VerificationCaseView> RecallAsync(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var (item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && CompanyVerificationRules.AwaitingReview.Contains(item.Status),
                409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.AWAITING_OWNER, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<IReadOnlyList<VerificationCaseView>> MineAsync(Guid companyId, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        var company = await CompanyAsync(companyId, ct);
        var cases = (await store.ListAsync<CompanyVerificationCase>(x => x.CompanyId == companyId, ct))
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.CaseId).Take(50).ToArray();
        var views = new List<VerificationCaseView>(cases.Length);
        foreach (var item in cases) views.Add(await ViewAsync(item, company, ct));
        return views;
    }

    public async Task<VerificationCaseView> GetMineAsync(Guid companyId, Guid caseId, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        var (item, company) = await LoadOwnedAsync(companyId, caseId, null, ct, write: false);
        return await ViewAsync(item, company, ct);
    }

    public async Task<DocumentDownload> DownloadAsync(Guid caseId, Guid documentId, Guid? ownerCompanyId, CancellationToken ct)
    {
        if (ownerCompanyId is { } companyId) await actor.OwnerAsync(companyId, ct); else await actor.SuperAdminAsync(ct);
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        Rules.Require(ownerCompanyId is null || item.CompanyId == ownerCompanyId, 404, "VERIFICATION_CASE_NOT_FOUND");
        var document = await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentId == documentId, ct)
            ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync(StorageKind, caseId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }

    /// <summary>Document types an owner can attach to a change request, so the request form takes files before it is created.</summary>
    public async Task<IReadOnlyList<DocumentTypeRequirement>> ChangeDocumentTypesAsync(Guid companyId, CancellationToken ct)
    {
        await actor.OwnerAsync(companyId, ct);
        return (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct))
            .OrderBy(x => x.Name).Select(x => new DocumentTypeRequirement(x.Code, x.Name)).ToArray();
    }

    public async Task<IReadOnlyList<ProfileChangeView>> ProfileChangesAsync(Guid companyId, bool admin, CancellationToken ct)
    {
        if (admin) await actor.SuperAdminAsync(ct); else await actor.OwnerAsync(companyId, ct);
        await CompanyAsync(companyId, ct);
        return (await store.ListAsync<CompanyProfileChange>(x => x.CompanyId == companyId, ct))
            .OrderByDescending(x => x.ChangedAt).ThenBy(x => x.ChangeId).Take(200)
            .Select(x => new ProfileChangeView(x.ChangeId, x.Field, x.OldValue, x.NewValue, x.Source, x.CaseId, x.ChangedAt)).ToArray();
    }

    // ---------- Platform (Super Admin) ----------

    public async Task<VerificationCaseView> OpenReverificationAsync(Guid companyId, ReverificationInput input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var reason = Text(input.Reason, 10, 2000, "VERIFICATION_REASON_REQUIRED");
        Rules.Require(input.Severity is not null && Enum.IsDefined(input.Severity.Value), 400, "VERIFICATION_SEVERITY_REQUIRED");
        Rules.Require(input.DueDays is >= 1 and <= 90, 400, "VERIFICATION_DUE_DAYS_INVALID");
        var types = await DocumentTypesAsync(input.DocumentTypes, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null, ct)
                ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status is CompanyStatus.ACTIVE or CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_STATE");
            Rules.Require(await OpenCaseAsync(companyId, VerificationCaseKind.REVERIFICATION, ct) is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var item = new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = companyId, Kind = VerificationCaseKind.REVERIFICATION,
                Status = VerificationCaseStatus.AWAITING_OWNER, Severity = input.Severity, Reason = reason, RequestedDocumentTypes = types,
                DueAt = now.AddDays(input.DueDays), DecisionReason = reason, OpenedByAccountId = actor.AccountId, CreatedAt = now, UpdatedAt = now };
            // A company already suspended for another reason keeps that suspension; this case does not own it.
            if (input.Severity == VerificationSeverity.SUSPEND && company.Status == CompanyStatus.ACTIVE)
            {
                suspensions.SuspendLoaded(company, Clip("Yêu cầu xác minh lại: " + reason));
                item.SuspendedByCase = true;
            }
            store.Add(item);
            AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            store.Add(MembershipNotifications.Verification(item, "REQUESTED", now));
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<VerificationCasePage> ListAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search,
        int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false)
    {
        await actor.SuperAdminAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(companyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        return await store.VerificationCasesAsync(kind, status, overdue, search?.Trim(), clock.GetUtcNow(), page, pageSize, ct, companyId, review);
    }

    public async Task<VerificationQueueCounts> CountsAsync(CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var open = await store.ListAsync<CompanyVerificationCase>(x => x.Status == VerificationCaseStatus.AWAITING_OWNER
            || x.Status == VerificationCaseStatus.SUBMITTED || x.Status == VerificationCaseStatus.UNDER_REVIEW, ct);
        var now = clock.GetUtcNow();
        return new(open.Count(x => x.Status == VerificationCaseStatus.SUBMITTED), open.Count(x => x.Status == VerificationCaseStatus.UNDER_REVIEW),
            open.Count(x => x.Status == VerificationCaseStatus.AWAITING_OWNER), open.Count(x => CompanyVerificationRules.Overdue(x, now)));
    }

    public async Task<VerificationCaseView> GetAsync(Guid caseId, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        return await ViewAsync(item, await CompanyAsync(item.CompanyId, ct), ct);
    }

    public Task<VerificationCaseView> StartReviewAsync(Guid caseId, VersionCommand input, CancellationToken ct) =>
        DecideAsync(caseId, input.Version, (item, _, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.UNDER_REVIEW, null, now);
            return Task.CompletedTask;
        }, ct);

    public async Task<VerificationCaseView> RequestMoreInfoAsync(Guid caseId, VerificationMoreInfoInput input, CancellationToken ct)
    {
        var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
        Rules.Require(input.DueDays is null or (>= 1 and <= 90), 400, "VERIFICATION_DUE_DAYS_INVALID");
        return await DecideAsync(caseId, input.Version, async (item, _, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var types = input.DocumentTypes is { Length: > 0 } ? await DocumentTypesAsync(input.DocumentTypes, ct) : null;
            Move(item, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            item.DecisionReason = reason;
            if (item.Kind == VerificationCaseKind.REVERIFICATION)
            {
                if (types is not null) item.RequestedDocumentTypes = types;
                item.DueAt = now.AddDays(input.DueDays ?? CompanyVerificationRules.DefaultDueDays);
            }
            store.Add(MembershipNotifications.Verification(item, "MORE_INFO", now));
        }, ct);
    }

    public Task<VerificationCaseView> ApproveAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) =>
        DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var note = string.IsNullOrWhiteSpace(input.Reason) ? null : Text(input.Reason, 1, 2000, "VERIFICATION_REASON_INVALID");
            if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            {
                Rules.Require(company.Status is CompanyStatus.ACTIVE or CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_STATE");
                ValidateMerged(item, company);
                if (item.ProposedTaxId is not null)
                    Rules.Require(!await store.TaxIdInUseAsync(item.ProposedTaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                ApplyApproved(item, company, now);
            }
            else if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await suspensions.RestoreLoadedAsync(company, "Hồ sơ xác minh lại đã được chấp nhận.", ct);
            Move(item, VerificationCaseStatus.APPROVED, note, now);
            item.DecisionReason = note;
            store.Add(MembershipNotifications.Verification(item, "APPROVED", now));
        }, ct);

    public Task<VerificationCaseView> RejectAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) =>
        DecideAsync(caseId, input.Version, (item, company, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            if (item.Kind == VerificationCaseKind.REVERIFICATION && input.Suspend && company.Status == CompanyStatus.ACTIVE)
                suspensions.SuspendLoaded(company, Clip("Hồ sơ xác minh lại không được chấp nhận: " + reason));
            Move(item, VerificationCaseStatus.REJECTED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "REJECTED", now));
            return Task.CompletedTask;
        }, ct);

    /// <summary>The platform withdraws its own reverification (opened by mistake or no longer needed).</summary>
    public Task<VerificationCaseView> WithdrawAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct) =>
        DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Kind == VerificationCaseKind.REVERIFICATION && CompanyVerificationRules.IsOpen(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await suspensions.RestoreLoadedAsync(company, "Yêu cầu xác minh lại đã được rút.", ct);
            Move(item, VerificationCaseStatus.CANCELLED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "CANCELLED", now));
        }, ct);

    // ---------- Shared ----------

    private async Task<VerificationCaseView> DecideAsync(Guid caseId, long? version, Func<CompanyVerificationCase, Company, DateTimeOffset, Task> decide,
        CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var located = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        return await store.SerializedAsync(located.CompanyId, async () =>
        {
            var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
            Rules.Version(item.Version, version);
            var company = await CompanyAsync(item.CompanyId, ct);
            var now = clock.GetUtcNow();
            await decide(item, company, now);
            item.DecidedByAccountId = actor.AccountId;
            if (item.Status is VerificationCaseStatus.APPROVED or VerificationCaseStatus.REJECTED or VerificationCaseStatus.CANCELLED)
                item.DecidedAt = now;
            item.UpdatedAt = now; store.Touch(item);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    private async Task<(CompanyVerificationCase Item, Company Company)> LoadOwnedAsync(Guid companyId, Guid caseId, long? version, CancellationToken ct,
        bool write = true)
    {
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId && x.CompanyId == companyId, ct)
            ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        var company = await CompanyAsync(companyId, ct);
        if (!write) return (item, company);
        Rules.Version(item.Version, version);
        // A suspended owner can still answer a reverification (that is how the suspension ends) but cannot change values.
        Rules.Require(company.Status == CompanyStatus.ACTIVE
            || company.Status == CompanyStatus.SUSPENDED && item.Kind == VerificationCaseKind.REVERIFICATION, 409, "COMPANY_NOT_ACTIVE");
        return (item, company);
    }

    private async Task<Company> CompanyAsync(Guid companyId, CancellationToken ct) =>
        await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");

    private Task<CompanyVerificationCase?> OpenCaseAsync(Guid companyId, VerificationCaseKind kind, CancellationToken ct) =>
        store.FindAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && x.Kind == kind && (x.Status == VerificationCaseStatus.AWAITING_OWNER
            || x.Status == VerificationCaseStatus.SUBMITTED || x.Status == VerificationCaseStatus.UNDER_REVIEW), ct);

    private async Task<string[]> DocumentTypesAsync(string[]? codes, CancellationToken ct)
    {
        Rules.Require(codes is { Length: >= 1 and <= 10 } && codes.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 80)
            && codes.Distinct(StringComparer.Ordinal).Count() == codes.Length, 400, "VERIFICATION_DOCUMENT_TYPES_INVALID");
        foreach (var code in codes!) await DocumentTypeCatalogService.RequireActiveAsync(store, code, ct);
        return codes;
    }

    /// <summary>Stores what the owner proposes: only values that differ from the company's current ones.</summary>
    private async Task ProposeAsync(CompanyVerificationCase item, Company company, ChangeRequestInput input, CancellationToken ct)
    {
        item.Reason = Text(input.Reason, 10, 2000, "CHANGE_REQUEST_REASON_REQUIRED");
        item.ProposedLegalName = Differs(Clean(input.LegalName), company.LegalName);
        item.ProposedTaxId = Differs(input.TaxId is null ? null : Clean(CompanyProfileRules.TaxId(input.TaxId)), company.TaxId);
        item.ProposedDisplayName = Differs(Clean(input.DisplayName), company.DisplayName);
        item.ProposedEmail = Differs(Clean(input.Email), company.Email);
        item.ProposedPhone = Differs(input.Phone is null ? null : Clean(CompanyProfileRules.PhoneNumber(input.Phone)), company.Phone);
        item.ProposedAddress = Differs(Clean(input.Address), company.Address);
        item.ProposedFoundedDate = input.FoundedDate is { } date && date != company.FoundedDate ? date : null;
        Rules.Require(HasProposal(item), 400, "CHANGE_REQUEST_EMPTY");
        ValidateMerged(item, company);
        if (item.ProposedTaxId is not null)
            Rules.Require(!await store.TaxIdInUseAsync(item.ProposedTaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
    }

    private void ValidateMerged(CompanyVerificationCase item, Company company)
    {
        CompanyProfileRules.ValidateLegal(item.ProposedLegalName ?? company.LegalName, item.ProposedTaxId ?? company.TaxId);
        CompanyProfileRules.ValidateVerified(item.ProposedDisplayName ?? company.DisplayName, item.ProposedEmail ?? company.Email,
            item.ProposedPhone ?? company.Phone, item.ProposedAddress ?? company.Address, item.ProposedFoundedDate ?? company.FoundedDate, clock);
    }

    private void ApplyApproved(CompanyVerificationCase item, Company company, DateTimeOffset now)
    {
        void Change(string field, string? oldValue, string? newValue) =>
            ProfileHistory.Record(store, company.CompanyId, field, oldValue, newValue, ProfileChangeSource.CASE_APPROVED, item.CaseId, actor.AccountId, now);
        if (item.ProposedLegalName is { } legal) { Change("LEGAL_NAME", company.LegalName, legal); company.LegalName = legal; }
        if (item.ProposedTaxId is { } tax) { Change("TAX_ID", company.TaxId, tax); company.TaxId = tax; }
        if (item.ProposedDisplayName is { } display) { Change("DISPLAY_NAME", company.DisplayName, display); company.DisplayName = display; }
        if (item.ProposedEmail is { } email) { Change("EMAIL", company.Email, email); company.Email = email; }
        if (item.ProposedPhone is { } phone) { Change("PHONE", company.Phone, phone); company.Phone = phone; }
        if (item.ProposedAddress is { } address) { Change("ADDRESS", company.Address, address); company.Address = address; }
        if (item.ProposedFoundedDate is { } founded)
        {
            Change("FOUNDED_DATE", company.FoundedDate?.ToString("yyyy-MM-dd"), founded.ToString("yyyy-MM-dd"));
            company.FoundedDate = founded;
        }
        // The new version is what B2B and other readers synchronize from.
        company.UpdatedAt = now; store.Touch(company);
    }

    private async Task<VerificationCaseView> ViewAsync(CompanyVerificationCase item, Company company, CancellationToken ct)
    {
        var documents = await store.ListAsync<CompanyVerificationDocument>(x => x.CaseId == item.CaseId, ct);
        var codes = documents.Select(x => x.DocumentType).Concat(item.RequestedDocumentTypes).Distinct().ToArray();
        var catalog = await store.ListAsync<RegistrationDocumentType>(x => codes.Contains(x.Code) || x.Status == ActiveStatus.ACTIVE, ct);
        var names = catalog.ToDictionary(x => x.Code, x => x.Name);
        // A reverification accepts the requested types; a change request accepts any active type.
        var uploadable = catalog.Where(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness && (item.Kind == VerificationCaseKind.CHANGE_REQUEST
                || item.RequestedDocumentTypes.Contains(x.Code))
                && !documents.Any(d => d.DocumentType == x.Code && (item.SubmittedAt == null || d.UploadedAt > item.SubmittedAt)))
            .OrderBy(x => x.Name).Select(x => new DocumentTypeRequirement(x.Code, x.Name)).ToArray();
        var history = (await store.ListAsync<CompanyVerificationHistory>(x => x.CaseId == item.CaseId, ct))
            .OrderBy(x => x.ChangedAt).ThenBy(x => x.HistoryId).ToArray();
        var current = new VerifiedValues(company.LegalName, company.TaxId, company.DisplayName, company.Email, company.Phone, company.Address,
            company.FoundedDate, company.Status);
        return new(item, current, CompanyVerificationRules.Overdue(item, clock.GetUtcNow()),
            documents.OrderBy(x => x.UploadedAt).ThenBy(x => x.DocumentId).Select(x => new VerificationDocumentView(x.DocumentId, x.DocumentType,
                names.GetValueOrDefault(x.DocumentType, x.DocumentType), x.FileName, x.ContentType, x.UploadedAt,
                item.SubmittedAt is { } submitted && x.UploadedAt <= submitted)).ToArray(),
            history,
            item.RequestedDocumentTypes.Select(code => new DocumentTypeRequirement(code, names.GetValueOrDefault(code, code))).ToArray(),
            CompanyVerificationRules.IsOpen(item.Status) ? uploadable : []);
    }

    private void Move(CompanyVerificationCase item, VerificationCaseStatus target, string? reason, DateTimeOffset now)
    {
        Rules.Require(CompanyVerificationRules.Transition(item.Status, target), 409, "INVALID_VERIFICATION_TRANSITION");
        var previous = item.Status;
        item.Status = target; item.UpdatedAt = now; store.Touch(item);
        AddHistory(item, previous, target, reason, now);
    }

    private void AddHistory(CompanyVerificationCase item, VerificationCaseStatus? from, VerificationCaseStatus to, string? reason, DateTimeOffset now) =>
        store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = from, ToStatus = to,
            Reason = reason, ChangedByAccountId = actor.AccountId, ChangedAt = now });

    private static bool HasProposal(CompanyVerificationCase item) =>
        item.ProposedLegalName is not null || item.ProposedTaxId is not null || item.ProposedDisplayName is not null || item.ProposedEmail is not null
        || item.ProposedPhone is not null || item.ProposedAddress is not null || item.ProposedFoundedDate is not null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string? Differs(string? proposed, string? current) => proposed is not null && proposed != current ? proposed : null;
    private static string Clip(string value) => value.Length <= 500 ? value : value[..500];

    private static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        Rules.Require(clean.Length >= min && clean.Length <= max && !clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')), 400, code);
        return clean;
    }
}

/// <summary>Writes the append-only profile history (one row per changed value).</summary>
public static class ProfileHistory
{
    public static void Record(ICompanyStore store, Guid companyId, string field, string? oldValue, string? newValue, ProfileChangeSource source, Guid? caseId,
        Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue) return;
        store.Add(new CompanyProfileChange { ChangeId = Guid.NewGuid(), CompanyId = companyId, Field = field, OldValue = oldValue,
            NewValue = newValue, Source = source, CaseId = caseId, ChangedByAccountId = actorId, ChangedAt = at });
    }
}
