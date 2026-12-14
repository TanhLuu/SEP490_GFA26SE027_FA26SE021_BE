using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
/// <summary>
/// Every active company must hold, in an approved registration or reverification, each document type the platform
/// requires now, including companies created before a type became required. A company missing one gets a
/// reverification request with <see cref="CompanyVerificationRules.DefaultDueDays"/> days to send it; when that request
/// is still unanswered at its deadline the company is suspended until the platform approves the documents. A type the
/// Super Admin stops requiring leaves the requests the platform raised by itself; one left with nothing to send closes,
/// and a company it suspended is restored.
/// </summary>
public sealed class EnforceRequiredDocumentsCommandHandler(ICompanyDataStore store, TimeProvider clock, BillingInvoiceStatusHandlerActions? billing = null) : IRequestHandler<EnforceRequiredDocumentsCommand, RequiredDocumentsEnforcement>
{
    public const string RequestReason = "Bổ sung giấy tờ bắt buộc của nền tảng còn thiếu trong hồ sơ doanh nghiệp.";
    public const string SuspensionReason = "Quá hạn bổ sung giấy tờ bắt buộc của nền tảng.";
    public const string WithdrawReason = "Nền tảng không còn bắt buộc giấy tờ đã yêu cầu.";

    public async Task<RequiredDocumentsEnforcement> Handle(EnforceRequiredDocumentsCommand request, CancellationToken ct)
    {
        var required = (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.IsRequired && x.ForBusiness, ct)).Select(x => x.Code).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var withdrawn = 0;
        foreach (var item in await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION && x.OpenedByAccountId == Guid.Empty && x.Status == VerificationCaseStatus.AWAITING_OWNER, ct))
        {
            if (item.RequestedDocumentTypes.Any(code => !required.Contains(code, StringComparer.Ordinal)) && await WithdrawAsync(item.CaseId, item.CompanyId, required, ct))
                withdrawn++;
        }

        var requested = 0;
        if (required.Length > 0)
        {
            var companies = await store.ListAsync<Company>(x => x.VerifiedAt != null && x.Status == CompanyStatus.ACTIVE, ct);
            var held = await HeldDocumentsAsync(ct);
            foreach (var company in companies)
            {
                if (Missing(required, held, company.CompanyId).Length > 0 && await OpenAsync(company.CompanyId, held, required, ct))
                    requested++;
            }
        }

        if (required.Length > 0)
            foreach (var waiting in await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION && x.Status == VerificationCaseStatus.AWAITING_OWNER && x.Severity != VerificationSeverity.SUSPEND, ct))
                if (waiting.RequestedDocumentTypes.Any(code => required.Contains(code, StringComparer.Ordinal)))
                    await EscalateAsync(waiting.CaseId, waiting.CompanyId, required, ct);

        var suspended = 0;
        var now = clock.GetUtcNow();
        foreach (var overdue in await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION && x.Severity == VerificationSeverity.SUSPEND && x.Status == VerificationCaseStatus.AWAITING_OWNER && !x.SuspendedByCase && x.DueAt != null && x.DueAt <= now, ct))
        {
            if (await SuspendAsync(overdue.CaseId, overdue.CompanyId, ct))
                suspended++;
        }

        return new(requested, suspended, withdrawn);
    }

    /// <summary>Document types each company holds in an approved registration or an approved reverification.</summary>
    private async Task<ILookup<Guid, string>> HeldDocumentsAsync(CancellationToken ct)
    {
        var registrations = await store.ListAsync<BusinessRegistration>(x => x.Status == BusinessRegistrationStatus.APPROVED, ct);
        var registrationIds = registrations.Select(x => x.RegistrationId).ToArray();
        var owners = registrations.ToDictionary(x => x.RegistrationId, x => x.CompanyId);
        var registrationDocuments = await store.ListAsync<BusinessRegistrationDocument>(x => registrationIds.Contains(x.RegistrationId) && x.RemovedAt == null, ct);
        var cases = await store.ListAsync<CompanyVerificationCase>(x => x.Status == VerificationCaseStatus.APPROVED, ct);
        var caseIds = cases.Select(x => x.CaseId).ToArray();
        var caseOwners = cases.ToDictionary(x => x.CaseId, x => x.CompanyId);
        var caseDocuments = await store.ListAsync<CompanyVerificationDocument>(x => caseIds.Contains(x.CaseId) && x.RemovedAt == null, ct);
        return registrationDocuments.Select(x => (Company: owners[x.RegistrationId], Type: x.DocumentType))
            .Concat(caseDocuments.Select(x => (Company: caseOwners[x.CaseId], Type: x.DocumentType)))
            .ToLookup(x => x.Company, x => x.Type);
    }

    public static string[] Missing(IReadOnlyList<string> required, ILookup<Guid, string> held, Guid companyId) => required.Where(code => !held[companyId].Contains(code, StringComparer.Ordinal)).ToArray();

    private Task<bool> OpenAsync(Guid companyId, ILookup<Guid, string> held, string[] required, CancellationToken ct) => store.SerializedAsync(companyId, async () =>
    {
        // Rechecked under the company lock: the platform or the owner may have acted since the list was read.
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null && x.Status == CompanyStatus.ACTIVE, ct);
        if (company is null)
            return false;
        var missing = Missing(required, held, companyId);
        if (missing.Length == 0)
            return false;
        var now = clock.GetUtcNow();
        var open = await store.FindAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED), ct);
        if (open is not null)
            return Extend(open, missing, now) && await SavedAsync(open, now, ct);
        var item = new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = companyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            Severity = VerificationSeverity.SUSPEND,
            Reason = RequestReason,
            RequestedDocumentTypes = missing.Take(MaximumRequested).ToArray(),
            DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays),
            DecisionReason = RequestReason,
            // No account opens it: Guid.Empty marks a request the platform raised by itself.
            OpenedByAccountId = Guid.Empty,
            CreatedAt = now,
            UpdatedAt = now
        };
        store.Add(item);
        store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = null, ToStatus = VerificationCaseStatus.AWAITING_OWNER, Reason = RequestReason, ChangedByAccountId = null, ChangedAt = now });
        store.Add(MembershipNotifications.Verification(item, "REQUESTED", now));
        await store.SaveAsync(ct);
        return true;
    }, ct);

    private const int MaximumRequested = 10;

    /// <summary>
    /// A type made required while a reverification still waits for the owner joins that request, so the owner is asked
    /// again instead of only after it closes; the owner gets at least <see cref="CompanyVerificationRules.DefaultDueDays"/>
    /// days for the new document. A request already sent for review is left alone: the next pass after the decision
    /// asks for what is still missing.
    /// </summary>
    public static bool Extend(CompanyVerificationCase open, IReadOnlyList<string> missing, DateTimeOffset now)
    {
        if (open.Status != VerificationCaseStatus.AWAITING_OWNER)
            return false;
        var added = missing.Where(code => !open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)).Take(Math.Max(0, MaximumRequested - open.RequestedDocumentTypes.Length)).ToArray();
        if (added.Length == 0)
            return false;
        open.RequestedDocumentTypes = [.. open.RequestedDocumentTypes, .. added];
        // Mandatory documents are always enforced, whoever opened the request.
        open.Severity = VerificationSeverity.SUSPEND;
        var due = now.AddDays(CompanyVerificationRules.DefaultDueDays);
        if (!open.SuspendedByCase && (open.DueAt is null || open.DueAt < due))
            open.DueAt = due;
        open.DecisionReason = RequestReason;
        open.UpdatedAt = now;
        return true;
    }

    private async Task<bool> SavedAsync(CompanyVerificationCase open, DateTimeOffset now, CancellationToken ct)
    {
        store.Touch(open);
        store.Add(MembershipNotifications.Verification(open, "REQUESTED", now));
        await store.SaveAsync(ct);
        return true;
    }

    /// <summary>Drops the types no longer required from a waiting platform request; with none left the request closes.</summary>
    private Task<bool> WithdrawAsync(Guid caseId, Guid companyId, string[] required, CancellationToken ct) => store.SerializedAsync(companyId, async () =>
    {
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct);
        if (item is null || item.Status != VerificationCaseStatus.AWAITING_OWNER || item.OpenedByAccountId != Guid.Empty)
            return false;
        var keep = item.RequestedDocumentTypes.Where(code => required.Contains(code, StringComparer.Ordinal)).ToArray();
        if (keep.Length == item.RequestedDocumentTypes.Length)
            return false;
        var now = clock.GetUtcNow();
        if (keep.Length > 0)
            item.RequestedDocumentTypes = keep;
        else
        {
            var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct);
            if (item.SuspendedByCase && company?.Status == CompanyStatus.SUSPENDED)
            {
                // Restoring also activates package terms paid while suspended; without that step the request stays.
                if (billing is null)
                    return false;
                company.Status = CompanyStatus.ACTIVE;
                company.StatusReason = WithdrawReason;
                company.StatusChangedAt = company.UpdatedAt = now;
                company.StatusChangedByAccountId = null;
                store.Touch(company);
                store.Add(MembershipNotifications.CompanyStatus(company, now));
                await billing.BillingStatusActivateDeferredAsync(companyId, ct);
            }

            item.Status = VerificationCaseStatus.CANCELLED;
            item.DecisionReason = WithdrawReason;
            item.DecidedAt = now;
            store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = VerificationCaseStatus.AWAITING_OWNER, ToStatus = VerificationCaseStatus.CANCELLED, Reason = WithdrawReason, ChangedByAccountId = null, ChangedAt = now });
            store.Add(MembershipNotifications.Verification(item, "CANCELLED", now));
        }

        item.UpdatedAt = now;
        store.Touch(item);
        await store.SaveAsync(ct);
        return true;
    }, ct);

    /// <summary>
    /// Raises a waiting reminder that asks for a mandatory type to an enforced request, keeping its deadline and history;
    /// one already past its deadline gets <see cref="CompanyVerificationRules.DefaultDueDays"/> days so it is not suspended
    /// the moment it is raised.
    /// </summary>
    private Task<bool> EscalateAsync(Guid caseId, Guid companyId, string[] required, CancellationToken ct) => store.SerializedAsync(companyId, async () =>
    {
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct);
        if (item is null || item.Status != VerificationCaseStatus.AWAITING_OWNER || item.Severity == VerificationSeverity.SUSPEND ||
            !item.RequestedDocumentTypes.Any(code => required.Contains(code, StringComparer.Ordinal)))
            return false;
        var now = clock.GetUtcNow();
        item.Severity = VerificationSeverity.SUSPEND;
        if (item.DueAt is not { } due || due <= now)
            item.DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays);
        item.UpdatedAt = now;
        store.Touch(item);
        store.Add(MembershipNotifications.Verification(item, "REQUESTED", now));
        await store.SaveAsync(ct);
        return true;
    }, ct);

    private Task<bool> SuspendAsync(Guid caseId, Guid companyId, CancellationToken ct) => store.SerializedAsync(companyId, async () =>
    {
        var now = clock.GetUtcNow();
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct);
        // Only a still unanswered request suspends, and only a company that is active now; a suspension for
        // another reason is left alone, so approving these documents never lifts it.
        if (item is null || company is null || item.Severity != VerificationSeverity.SUSPEND || !CompanyVerificationRules.Overdue(item, now) || item.SuspendedByCase || company.Status != CompanyStatus.ACTIVE)
            return false;
        company.Status = CompanyStatus.SUSPENDED;
        company.StatusReason = SuspensionReason;
        company.StatusChangedAt = company.UpdatedAt = now;
        company.StatusChangedByAccountId = null;
        store.Touch(company);
        store.Add(MembershipNotifications.CompanyStatus(company, now));
        item.SuspendedByCase = true;
        item.UpdatedAt = now;
        store.Touch(item);
        await store.SaveAsync(ct);
        return true;
    }, ct);
}
