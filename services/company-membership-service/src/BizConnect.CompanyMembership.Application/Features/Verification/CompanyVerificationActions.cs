using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class CompanyVerificationActions(CompanySuspensionActions companySuspensionActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly IDocumentStorage storage = storage;
    private readonly ICompanyQueryStore queries = queries;
    private readonly IRegistrationStore registrationStore = registrationStore;
    private readonly IVerificationStore verificationStore = verificationStore;
    public const string StorageKind = "verification";
    // ---------- Shared ----------
    public async Task<VerificationCaseView> DecideAsync(Guid caseId, long? version, Func<CompanyVerificationCase, Company, DateTimeOffset, Task> decide, CancellationToken ct)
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
            item.UpdatedAt = now;
            store.Touch(item);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }

    public async Task<(CompanyVerificationCase Item, Company Company)> LoadOwnedAsync(Guid companyId, Guid caseId, long? version, CancellationToken ct, bool write = true)
    {
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId && x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        var company = await CompanyAsync(companyId, ct);
        if (!write)
            return (item, company);
        Rules.Version(item.Version, version);
        // A suspended owner can still answer a reverification (that is how the suspension ends) but cannot change values.
        Rules.Require(company.Status == CompanyStatus.ACTIVE || company.Status == CompanyStatus.SUSPENDED && item.Kind == VerificationCaseKind.REVERIFICATION, 409, "COMPANY_NOT_ACTIVE");
        // An optional request ends at its deadline, even in the minutes before the platform closes it.
        Rules.Require(item.Severity == VerificationSeverity.SUSPEND || !CompanyVerificationRules.Overdue(item, clock.GetUtcNow()), 409, "VERIFICATION_REQUEST_EXPIRED");
        return (item, company);
    }

    public async Task<Company> CompanyAsync(Guid companyId, CancellationToken ct) => await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    public Task<CompanyVerificationCase?> OpenCaseAsync(Guid companyId, VerificationCaseKind kind, CancellationToken ct) => store.FindAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && x.Kind == kind && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED), ct);
    /// <summary>One request holds one group: all mandatory (missing the deadline suspends the company) or all optional
    /// (a reminder that closes by itself).</summary>
    public static VerificationSeverity Severity(string[] codes, string[] required)
    {
        var mandatory = Mandatory(codes, required).Length;
        Rules.Require(mandatory == 0 || mandatory == codes.Length, 400, "VERIFICATION_DOCUMENT_GROUPS_MIXED");
        return mandatory > 0 ? VerificationSeverity.SUSPEND : VerificationSeverity.NOTICE;
    }

    /// <summary>The document types every company must hold now. A decision reads them once and uses the same list to check
    /// the consequence the Super Admin confirmed and to carry it out, so both always agree.</summary>
    public Task<string[]> RequiredTypesAsync(CancellationToken ct) => EnforceRequiredDocumentsCommandHandler.RequiredAsync(store, ct);

    /// <summary>The codes that are required, in the given order.</summary>
    public static string[] Mandatory(string[] codes, string[] required) => codes.Where(code => required.Contains(code, StringComparer.Ordinal)).ToArray();

    /// <summary>The owner opened the case to add optional documents on their own: its opener is the account whose approved
    /// registration owns the company. One the platform raised by itself (no account), one a Super Admin opened, and one
    /// whose opener is not that account are the platform's.</summary>
    public Task<bool> SelfSubmittedAsync(CompanyVerificationCase item, CancellationToken ct) => SelfSubmittedAsync(store, item, ct);
    public static async Task<bool> SelfSubmittedAsync(ICompanyDataStore store, CompanyVerificationCase item, CancellationToken ct) => item.Kind == VerificationCaseKind.REVERIFICATION && item.Severity == VerificationSeverity.NOTICE && item.OpenedByAccountId != Guid.Empty && await OwnedByAsync(store, item.CompanyId, item.OpenedByAccountId, ct);
    private static async Task<bool> OwnedByAsync(ICompanyDataStore store, Guid companyId, Guid accountId, CancellationToken ct) => await store.FindAsync<BusinessRegistration>(x => x.CompanyId == companyId && x.Status == BusinessRegistrationStatus.APPROVED && x.ApplicantAccountId == accountId, ct) is not null;

    /// <summary>Why the owner cannot add optional documents on their own now; null when they can. Mandatory documents come
    /// first, so a dossier of optional ones never holds back what the company still owes.</summary>
    public async Task<string?> SelfSubmissionBlockAsync(Company company, CancellationToken ct)
    {
        if (company.VerifiedAt is null)
            return "COMPANY_NOT_VERIFIED";
        if (company.Status != CompanyStatus.ACTIVE)
            return "COMPANY_NOT_ACTIVE";
        if (!await OwnedByAsync(store, company.CompanyId, actor.AccountId, ct))
            return "SELF_SUBMISSION_OWNER_UNKNOWN";
        return (await EnforceRequiredDocumentsCommandHandler.MissingAsync(store, company.CompanyId, ct)).Length > 0 ? "MANDATORY_DOCUMENTS_MISSING" : null;
    }

    public async Task RequireSelfSubmissionAsync(Company company, CancellationToken ct)
    {
        var block = await SelfSubmissionBlockAsync(company, ct);
        Rules.Require(block is null, 409, block ?? "");
    }

    /// <summary>What each decision would do now, from the required types, the case and what suspended the company.</summary>
    public async Task<VerificationConsequences> ConsequencesAsync(CompanyVerificationCase item, Company company, string[] required, CancellationToken ct)
    {
        var suspended = company.Status == CompanyStatus.SUSPENDED;
        var owns = suspended && item.SuspendedByCase;
        var stays = !suspended ? StandingAfter.UNCHANGED : owns ? StandingAfter.STILL_SUSPENDED
            : await store.FindAsync<CompanyVerificationCase>(x => x.CompanyId == company.CompanyId && x.CaseId != item.CaseId && x.SuspendedByCase, ct) is null ? StandingAfter.SUSPENDED_BY_ADMIN : StandingAfter.SUSPENDED_BY_REQUEST;
        var freed = owns ? StandingAfter.RESTORED : stays;
        var submitted = item.Status == VerificationCaseStatus.SUBMITTED;
        if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            return new(submitted ? new(stays, NextStep.DONE) : null, submitted ? new(stays, NextStep.RETURNED) : null, null, null, submitted ? new(stays, NextStep.CLOSED) : null, null);
        var self = await SelfSubmittedAsync(item, ct);
        var mandatory = !self && Mandatory(item.RequestedDocumentTypes, required).Length > 0;
        var missing = (await EnforceRequiredDocumentsCommandHandler.MissingAsync(store, item.CompanyId, required, ct)).Length > 0;
        var closed = new VerificationConsequence(freed, missing ? NextStep.ASKED_AGAIN : NextStep.CLOSED);
        var withdraw = CompanyVerificationRules.IsOpen(item.Status) && !self ? closed : null;
        if (!submitted)
            return new(null, null, null, null, null, withdraw);
        var strict = new VerificationConsequence(stays, NextStep.RETURNED_MANDATORY);
        var optional = new VerificationConsequence(freed, missing ? NextStep.RETURNED_REPLACED : NextStep.RETURNED_OPTIONAL);
        var enforced = mandatory && item.Severity == VerificationSeverity.SUSPEND;
        return new(new(freed, NextStep.DONE), mandatory ? strict : optional, self ? null : strict, self || mandatory ? null : optional,
            enforced ? new(suspended ? stays : StandingAfter.SUSPENDED, NextStep.NEW_REQUEST) : closed, withdraw);
    }

    /// <summary>The Super Admin confirmed one consequence. When the catalog or the company changed since, nothing is done and
    /// the new consequence has to be confirmed. A caller that sends none keeps working.</summary>
    public async Task RequireConsequenceAsync(string? confirmed, CompanyVerificationCase item, Company company, string[] required, Func<VerificationConsequences, VerificationConsequence?> decision, CancellationToken ct)
    {
        if (confirmed is not null)
            Rules.Require(decision(await ConsequencesAsync(item, company, required, ct))?.Code == confirmed, 409, "VERIFICATION_CONSEQUENCE_CHANGED");
    }

    /// <summary>Restores a company this request suspended; a suspension the Super Admin set by hand is left alone.</summary>
    public async Task ReleaseSuspensionAsync(CompanyVerificationCase item, Company company, CancellationToken ct)
    {
        if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
            await companySuspensionActions.CompanyRestoreLoadedAsync(company, "Giấy tờ được yêu cầu không còn bắt buộc.", ct);
        item.SuspendedByCase = false;
    }

    public async Task<string[]> DocumentTypesAsync(string[]? codes, CancellationToken ct)
    {
        Rules.Require(codes is { Length: >= 1 and <= CompanyVerificationRules.MaximumRequestedTypes } && codes.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 80) && codes.Distinct(StringComparer.Ordinal).Count() == codes.Length, 400, "VERIFICATION_DOCUMENT_TYPES_INVALID");
        foreach (var code in codes!)
            await DocumentTypeCatalogActions.RequireActiveAsync(store, code, ct);
        return codes;
    }

    /// <summary>Stores what the owner proposes: only values that differ from the company's current ones.</summary>
    public async Task ProposeAsync(CompanyVerificationCase item, Company company, ChangeRequestInput input, CancellationToken ct)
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
        {
            CompanyProfileRules.RequireIssuableTaxId(item.ProposedTaxId);
            Rules.Require(!await registrationStore.TaxIdInUseAsync(item.ProposedTaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
        }
    }

    public void ValidateMerged(CompanyVerificationCase item, Company company)
    {
        CompanyProfileRules.ValidateLegal(item.ProposedLegalName ?? company.LegalName, item.ProposedTaxId ?? company.TaxId);
        CompanyProfileRules.ValidateVerified(item.ProposedDisplayName ?? company.DisplayName, item.ProposedEmail ?? company.Email, item.ProposedPhone ?? company.Phone, item.ProposedAddress ?? company.Address, item.ProposedFoundedDate ?? company.FoundedDate, clock);
    }

    public void ApplyApproved(CompanyVerificationCase item, Company company, DateTimeOffset now)
    {
        void Change(string field, string? oldValue, string? newValue) => ProfileHistory.Record(store, company.CompanyId, field, oldValue, newValue, ProfileChangeSource.CASE_APPROVED, item.CaseId, actor.AccountId, now);
        if (item.ProposedLegalName is { } legal)
        {
            Change("LEGAL_NAME", company.LegalName, legal);
            company.LegalName = legal;
        }

        if (item.ProposedTaxId is { } tax)
        {
            Change("TAX_ID", company.TaxId, tax);
            company.TaxId = tax;
        }

        if (item.ProposedDisplayName is { } display)
        {
            Change("DISPLAY_NAME", company.DisplayName, display);
            company.DisplayName = display;
        }

        if (item.ProposedEmail is { } email)
        {
            Change("EMAIL", company.Email, email);
            company.Email = email;
        }

        if (item.ProposedPhone is { } phone)
        {
            Change("PHONE", company.Phone, phone);
            company.Phone = phone;
        }

        if (item.ProposedAddress is { } address)
        {
            Change("ADDRESS", company.Address, address);
            company.Address = address;
        }

        if (item.ProposedFoundedDate is { } founded)
        {
            Change("FOUNDED_DATE", company.FoundedDate?.ToString("yyyy-MM-dd"), founded.ToString("yyyy-MM-dd"));
            company.FoundedDate = founded;
        }

        // The new version is what B2B and other readers synchronize from.
        company.UpdatedAt = now;
        store.Touch(company);
    }

    /// <param name="includeRemoved">Platform view: also the reviewed files the owner removed, as evidence of earlier rounds.</param>
    public async Task<VerificationCaseView> ViewAsync(CompanyVerificationCase item, Company company, CancellationToken ct, bool includeRemoved = false)
    {
        var documents = await store.ListAsync<CompanyVerificationDocument>(x => x.CaseId == item.CaseId && (includeRemoved || x.RemovedAt == null), ct);
        var codes = documents.Select(x => x.DocumentType).Concat(item.RequestedDocumentTypes).Distinct().ToArray();
        var catalog = await store.ListAsync<RegistrationDocumentType>(x => codes.Contains(x.Code) || x.Status == ActiveStatus.ACTIVE, ct);
        var names = catalog.ToDictionary(x => x.Code, x => x.Name);
        var self = await SelfSubmittedAsync(item, ct);
        // A reverification accepts the requested types, one the owner opened also any other optional type, and a change
        // request any active type; each up to its file limit.
        var addable = self && item.RequestedDocumentTypes.Length < CompanyVerificationRules.MaximumRequestedTypes;
        var uploadable = catalog.Where(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness && (item.Kind == VerificationCaseKind.CHANGE_REQUEST || item.RequestedDocumentTypes.Contains(x.Code) || addable && !x.IsRequired) && documents.Count(d => d.DocumentType == x.Code && d.RemovedAt == null) < DocumentEvidence.MaximumFilesPerType).OrderBy(x => x.Name).Select(x => new DocumentTypeRequirement(x.Code, x.Name, x.Description)).ToArray();
        var history = (await store.ListAsync<CompanyVerificationHistory>(x => x.CaseId == item.CaseId, ct)).OrderBy(x => x.ChangedAt).ThenBy(x => x.HistoryId).ToArray();
        var current = new VerifiedValues(company.LegalName, company.TaxId, company.DisplayName, company.Email, company.Phone, company.Address, company.FoundedDate, company.Status);
        return new(item, current, CompanyVerificationRules.Overdue(item, clock.GetUtcNow()), documents.OrderBy(x => x.UploadedAt).ThenBy(x => x.DocumentId).Select(x => new VerificationDocumentView(x.DocumentId, x.DocumentType, names.GetValueOrDefault(x.DocumentType, x.DocumentType), x.FileName, x.ContentType, x.UploadedAt, item.SubmittedAt is { } submitted && x.UploadedAt <= submitted, x.RemovedAt)).ToArray(), history, item.RequestedDocumentTypes.Select(code => new DocumentTypeRequirement(code, names.GetValueOrDefault(code, code))).ToArray(), CompanyVerificationRules.IsOpen(item.Status) ? uploadable : [], self, includeRemoved && CompanyVerificationRules.IsOpen(item.Status) ? await ConsequencesAsync(item, company, await RequiredTypesAsync(ct), ct) : null);
    }

    public void Move(CompanyVerificationCase item, VerificationCaseStatus target, string? reason, DateTimeOffset now)
    {
        Rules.Require(CompanyVerificationRules.Transition(item.Status, target), 409, "INVALID_VERIFICATION_TRANSITION");
        var previous = item.Status;
        item.Status = target;
        item.UpdatedAt = now;
        store.Touch(item);
        AddHistory(item, previous, target, reason, now);
    }

    public void AddHistory(CompanyVerificationCase item, VerificationCaseStatus? from, VerificationCaseStatus to, string? reason, DateTimeOffset now) => store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = from, ToStatus = to, Reason = reason, ChangedByAccountId = actor.AccountId, ChangedAt = now });
    public static bool HasProposal(CompanyVerificationCase item) => item.ProposedLegalName is not null || item.ProposedTaxId is not null || item.ProposedDisplayName is not null || item.ProposedEmail is not null || item.ProposedPhone is not null || item.ProposedAddress is not null || item.ProposedFoundedDate is not null;
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string? Differs(string? proposed, string? current) => proposed is not null && proposed != current ? proposed : null;
    public static string Clip(string value) => value.Length <= 500 ? value : value[..500];
    public static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        Rules.Require(clean.Length >= min && clean.Length <= max && !clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')), 400, code);
        return clean;
    }

    /// <summary>Formerly the internal request VerificationApproveCommand.</summary>
    public Task<VerificationCaseView> VerificationApproveAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct){
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            await RequireConsequenceAsync(input.Consequence, item, company, await RequiredTypesAsync(ct), x => x.Approve, ct);
            var note = string.IsNullOrWhiteSpace(input.Reason) ? null : CompanyVerificationActions.Text(input.Reason, 1, 2000, "VERIFICATION_REASON_INVALID");
            if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            {
                Rules.Require(company.Status is CompanyStatus.ACTIVE or CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_STATE");
                ValidateMerged(item, company);
                if (item.ProposedTaxId is not null)
                    Rules.Require(!await registrationStore.TaxIdInUseAsync(item.ProposedTaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                ApplyApproved(item, company, now);
            }
            else if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await companySuspensionActions.CompanyRestoreLoadedAsync(company, "Hồ sơ xác minh lại đã được chấp nhận.", ct);
            Move(item, VerificationCaseStatus.APPROVED, note, now);
            item.DecisionReason = note;
            store.Add(MembershipNotifications.Verification(item, "APPROVED", now));
        }, ct);
    }

    /// <summary>Formerly the internal request VerificationRejectCommand.</summary>
    /// <remarks>Rejecting an enforced reverification suspends an active company and, in the same transaction, opens one
    /// new request for the same documents (14 days) that owns the suspension, so approving it restores the company.
    /// Only types that are still mandatory count: with none left, and for an optional request, rejecting only closes.
    /// A suspension the Super Admin set by hand is never taken over.</remarks>
    public Task<VerificationCaseView> VerificationRejectAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct){
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            var required = await RequiredTypesAsync(ct);
            await RequireConsequenceAsync(input.Consequence, item, company, required, x => x.Reject, ct);
            var reason = CompanyVerificationActions.Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            var mandatory = item.Kind == VerificationCaseKind.REVERIFICATION && item.Severity == VerificationSeverity.SUSPEND ? Mandatory(item.RequestedDocumentTypes, required) : [];
            var enforced = mandatory.Length > 0;
            var owns = enforced && item.SuspendedByCase;
            if (enforced && company.Status == CompanyStatus.ACTIVE)
            {
                await companySuspensionActions.CompanySuspendLoadedAsync(company, CompanyVerificationActions.Clip("Hồ sơ xác minh lại không được chấp nhận: " + reason), default);
                owns = true;
            }

            if (!enforced)
                await ReleaseSuspensionAsync(item, company, ct);
            item.SuspendedByCase = false;
            Move(item, VerificationCaseStatus.REJECTED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "REJECTED", now));
            if (!enforced)
                return;
            // The closed case leaves the one-open-request slot before the remediation request takes it.
            await store.SaveAsync(ct);
            var next = new CompanyVerificationCase
            {
                CaseId = Guid.NewGuid(),
                CompanyId = item.CompanyId,
                Kind = VerificationCaseKind.REVERIFICATION,
                Status = VerificationCaseStatus.AWAITING_OWNER,
                Severity = VerificationSeverity.SUSPEND,
                Reason = item.Reason,
                RequestedDocumentTypes = mandatory,
                DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays),
                DecisionReason = reason,
                OpenedByAccountId = item.OpenedByAccountId,
                SuspendedByCase = owns,
                CreatedAt = now,
                UpdatedAt = now
            };
            store.Add(next);
            AddHistory(next, null, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            store.Add(MembershipNotifications.Verification(next, "REQUESTED", now));
        }, ct);
    }

    /// <summary>Formerly the internal request VerificationWithdrawCommand.</summary>
    public Task<VerificationCaseView> VerificationWithdrawAsync(Guid caseId, VerificationDecisionInput input, CancellationToken ct){
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Kind == VerificationCaseKind.REVERIFICATION && CompanyVerificationRules.IsOpen(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            Rules.Require(!await SelfSubmittedAsync(item, ct), 409, "VERIFICATION_CASE_SELF_SUBMITTED");
            await RequireConsequenceAsync(input.Consequence, item, company, await RequiredTypesAsync(ct), x => x.Withdraw, ct);
            var reason = CompanyVerificationActions.Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await companySuspensionActions.CompanyRestoreLoadedAsync(company, "Yêu cầu xác minh lại đã được rút.", ct);
            Move(item, VerificationCaseStatus.CANCELLED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "CANCELLED", now));
        }, ct);
    }
}
