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
/// is still unanswered at its deadline the company is suspended until the platform approves the documents.
/// <para>One request holds one group of documents. An enforced request (<see cref="VerificationSeverity.SUSPEND"/>) holds
/// only mandatory types: a type no longer mandatory leaves it, one left with nothing closes, and a company it suspended is
/// restored. A reminder (<see cref="VerificationSeverity.NOTICE"/>) holds only optional types: it closes by itself at its
/// deadline without suspending, and gives way to an enforced request when a mandatory document is needed.</para>
/// </summary>
public sealed class EnforceRequiredDocumentsCommandHandler(ICompanyDataStore store, TimeProvider clock, BillingInvoiceStatusHandlerActions? billing = null) : IRequestHandler<EnforceRequiredDocumentsCommand, RequiredDocumentsEnforcement>
{
    public const string RequestReason = "Bổ sung giấy tờ bắt buộc của nền tảng còn thiếu trong hồ sơ doanh nghiệp.";
    public const string SuspensionReason = "Quá hạn bổ sung giấy tờ bắt buộc của nền tảng.";
    public const string ExtensionReason = "Hệ thống thêm giấy tờ bắt buộc cần nộp:";
    public const string WithdrawReason = "Nền tảng không còn bắt buộc giấy tờ đã yêu cầu.";
    public const string DropReason = "Hệ thống bỏ giấy tờ không bắt buộc khỏi yêu cầu:";
    public const string ExpiredReason = "Đã quá hạn nộp nên hệ thống tự đóng hồ sơ. Doanh nghiệp không bị tạm đình chỉ.";
    public const string ReplacedReason = "Hệ thống đóng hồ sơ này vì doanh nghiệp cần nộp giấy tờ bắt buộc trong một yêu cầu mới.";
    public const string ReplacedNote = "Hồ sơ giấy tờ không bắt buộc đang làm dở đã được đóng, tệp đã tải vẫn xem được trong lịch sử.";

    public async Task<RequiredDocumentsEnforcement> Handle(EnforceRequiredDocumentsCommand request, CancellationToken ct)
    {
        var required = await RequiredAsync(ct);
        var withdrawn = 0;
        foreach (var item in await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED && x.SuspendedByCase), ct))
        {
            if (Outdated(item, required, clock.GetUtcNow()) && await ReconcileAsync(item.CaseId, item.CompanyId, required, ct))
                withdrawn++;
        }

        // Overdue requests first: a document that became mandatory meanwhile must not give an overdue company more time. It
        // is asked for once the company has answered the overdue request.
        var suspended = 0;
        var now = clock.GetUtcNow();
        foreach (var overdue in await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION && x.Severity == VerificationSeverity.SUSPEND && x.Status == VerificationCaseStatus.AWAITING_OWNER && !x.SuspendedByCase && x.DueAt != null && x.DueAt <= now, ct))
        {
            if (await SuspendAsync(overdue.CaseId, overdue.CompanyId, ct))
                suspended++;
        }

        var requested = 0;
        if (required.Length > 0)
        {
            var companies = await store.ListAsync<Company>(x => x.VerifiedAt != null && x.Status == CompanyStatus.ACTIVE, ct);
            var held = await HeldDocumentsAsync(store, null, ct);
            foreach (var company in companies)
            {
                if (Missing(required, held, company.CompanyId).Length > 0 && await OpenAsync(company.CompanyId, required, ct))
                    requested++;
            }
        }

        return new(requested, suspended, withdrawn);
    }

    /// <summary>Works on what is stored once the company lock is held, not on what this pass read before: an owner may have
    /// submitted meanwhile. A company changed outside the lock waits for the next pass instead of stopping this one.</summary>
    private async Task<bool> LockedAsync(Guid companyId, Func<Task<bool>> work, CancellationToken ct)
    {
        try
        {
            return await store.SerializedAsync(companyId, () =>
            {
                store.Forget();
                return work();
            }, ct);
        }
        catch (BusinessException conflict) when (conflict.Code == "CONCURRENCY_CONFLICT")
        {
            return false;
        }
    }

    /// <summary>The document types every company must hold now.</summary>
    private Task<string[]> RequiredAsync(CancellationToken ct) => RequiredAsync(store, ct);
    public static async Task<string[]> RequiredAsync(ICompanyDataStore store, CancellationToken ct) => (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.IsRequired && x.ForBusiness, ct)).Select(x => x.Code).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    private static string[] Mandatory(CompanyVerificationCase item, string[] required) => item.RequestedDocumentTypes.Where(code => required.Contains(code, StringComparer.Ordinal)).ToArray();

    /// <summary>True when the request no longer matches its group: an enforced one asks for a type that is not mandatory,
    /// or a waiting reminder asks for one that is, or has passed its deadline. A dossier the owner opened on their own only
    /// expires: it gives way when the company really misses a mandatory document (<see cref="OpenAsync"/>), not because a
    /// type it already holds became mandatory while a newer version was being prepared.</summary>
    private static bool Outdated(CompanyVerificationCase item, string[] required, DateTimeOffset now, bool self = false) => item.Severity == VerificationSeverity.SUSPEND
        ? Mandatory(item, required).Length < item.RequestedDocumentTypes.Length
        : item.Status == VerificationCaseStatus.AWAITING_OWNER && (!self && Mandatory(item, required).Length > 0 || CompanyVerificationRules.Overdue(item, now));

    /// <summary>Document types each company holds in an approved registration or an approved reverification.</summary>
    private static async Task<ILookup<Guid, string>> HeldDocumentsAsync(ICompanyDataStore store, Guid? companyId, CancellationToken ct)
    {
        var registrations = await store.ListAsync<BusinessRegistration>(x => x.Status == BusinessRegistrationStatus.APPROVED && (companyId == null || x.CompanyId == companyId), ct);
        var registrationIds = registrations.Select(x => x.RegistrationId).ToArray();
        var owners = registrations.ToDictionary(x => x.RegistrationId, x => x.CompanyId);
        var registrationDocuments = await store.ListAsync<BusinessRegistrationDocument>(x => registrationIds.Contains(x.RegistrationId) && x.RemovedAt == null, ct);
        var cases = await store.ListAsync<CompanyVerificationCase>(x => x.Status == VerificationCaseStatus.APPROVED && (companyId == null || x.CompanyId == companyId), ct);
        var caseIds = cases.Select(x => x.CaseId).ToArray();
        var caseOwners = cases.ToDictionary(x => x.CaseId, x => x.CompanyId);
        var caseDocuments = await store.ListAsync<CompanyVerificationDocument>(x => caseIds.Contains(x.CaseId) && x.RemovedAt == null, ct);
        return registrationDocuments.Select(x => (Company: owners[x.RegistrationId], Type: x.DocumentType))
            .Concat(caseDocuments.Select(x => (Company: caseOwners[x.CaseId], Type: x.DocumentType)))
            .ToLookup(x => x.Company, x => x.Type);
    }

    public static string[] Missing(IReadOnlyList<string> required, ILookup<Guid, string> held, Guid companyId) => required.Where(code => !held[companyId].Contains(code, StringComparer.Ordinal)).ToArray();

    /// <summary>The mandatory document types one company holds in no approved dossier now.</summary>
    public static async Task<string[]> MissingAsync(ICompanyDataStore store, Guid companyId, CancellationToken ct)
    {
        return await MissingAsync(store, companyId, await RequiredAsync(store, ct), ct);
    }

    public static async Task<string[]> MissingAsync(ICompanyDataStore store, Guid companyId, string[] required, CancellationToken ct) => required.Length == 0 ? [] : Missing(required, await HeldDocumentsAsync(store, companyId, ct), companyId);

    private Task<bool> OpenAsync(Guid companyId, string[] required, CancellationToken ct) => LockedAsync(companyId, async () =>
    {
        // Everything is read again under the company lock: the platform or the owner may have acted since the list was read.
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null && x.Status == CompanyStatus.ACTIVE, ct);
        if (company is null)
            return false;
        var missing = Missing(required, await HeldDocumentsAsync(store, companyId, ct), companyId);
        if (missing.Length == 0)
            return false;
        var now = clock.GetUtcNow();
        var open = await store.FindAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED), ct);
        if (open is null)
        {
            await RequestAsync(companyId, missing, now, ct);
            return true;
        }

        if (open.Status != VerificationCaseStatus.AWAITING_OWNER)
            return false;
        if (open.Severity != VerificationSeverity.SUSPEND)
        {
            await ReplaceAsync(open, missing, now, ct);
            return true;
        }

        var before = open.RequestedDocumentTypes;
        if (!Extend(open, missing, now))
            return false;
        var update = await PlatformUpdateAsync(open, ExtensionReason, open.RequestedDocumentTypes.Except(before, StringComparer.Ordinal).ToArray(), now, ct);
        store.Touch(open);
        store.Add(MembershipNotifications.Verification(open, "REQUESTED", now, reason: update));
        await store.SaveAsync(ct);
        return true;
    }, ct);

    private async Task RequestAsync(Guid companyId, IEnumerable<string> types, DateTimeOffset now, CancellationToken ct, string? note = null)
    {
        var item = new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = companyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            Severity = VerificationSeverity.SUSPEND,
            Reason = RequestReason,
            RequestedDocumentTypes = types.Take(MaximumRequested).ToArray(),
            DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays),
            DecisionReason = RequestReason,
            // No account opens it: Guid.Empty marks a request the platform raised by itself.
            OpenedByAccountId = Guid.Empty,
            CreatedAt = now,
            UpdatedAt = now
        };
        store.Add(item);
        store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = null, ToStatus = VerificationCaseStatus.AWAITING_OWNER, Reason = RequestReason, ChangedByAccountId = null, ChangedAt = now });
        store.Add(MembershipNotifications.Verification(item, "REQUESTED", now, reason: note is null ? null : $"{RequestReason} {note}"));
        await store.SaveAsync(ct);
    }

    /// <summary>A company has one open request, so the waiting reminder (its files and history are kept) makes room for an
    /// enforced one with a full deadline.</summary>
    private async Task ReplaceAsync(CompanyVerificationCase reminder, IEnumerable<string> types, DateTimeOffset now, CancellationToken ct)
    {
        Close(reminder, ReplacedReason, now);
        await store.SaveAsync(ct);
        await RequestAsync(reminder.CompanyId, types, now, ct, ReplacedNote);
    }

    private void Close(CompanyVerificationCase item, string reason, DateTimeOffset now)
    {
        item.Status = VerificationCaseStatus.CANCELLED;
        item.DecisionReason = reason;
        item.DecidedAt = item.UpdatedAt = now;
        store.Touch(item);
        store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = VerificationCaseStatus.AWAITING_OWNER, ToStatus = VerificationCaseStatus.CANCELLED, Reason = reason, ChangedByAccountId = null, ChangedAt = now });
    }

    private async Task<bool> SelfSubmittedAsync(CompanyVerificationCase item, CancellationToken ct) => item.Severity == VerificationSeverity.NOTICE && await CompanyVerificationActions.SelfSubmittedAsync(store, item, ct);

    private const int MaximumRequested = CompanyVerificationRules.MaximumRequestedTypes;

    /// <summary>
    /// A type made required while an enforced request still waits for the owner joins that request, so the owner is asked
    /// again instead of only after it closes; the owner gets at least <see cref="CompanyVerificationRules.DefaultDueDays"/>
    /// days for the new document. A request already sent for review is left alone: the next pass after the decision
    /// asks for what is still missing. The Super Admin's own message (<see cref="CompanyVerificationCase.DecisionReason"/>)
    /// is never replaced: the platform's update is a history line of its own. An overdue request is never extended: it
    /// suspends first.
    /// </summary>
    public static bool Extend(CompanyVerificationCase open, IReadOnlyList<string> missing, DateTimeOffset now)
    {
        if (open.Status != VerificationCaseStatus.AWAITING_OWNER || open.Severity != VerificationSeverity.SUSPEND || CompanyVerificationRules.Overdue(open, now))
            return false;
        var added = missing.Where(code => !open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)).Take(Math.Max(0, MaximumRequested - open.RequestedDocumentTypes.Length)).ToArray();
        if (added.Length == 0)
            return false;
        open.RequestedDocumentTypes = [.. open.RequestedDocumentTypes, .. added];
        var due = now.AddDays(CompanyVerificationRules.DefaultDueDays);
        if (!open.SuspendedByCase && (open.DueAt is null || open.DueAt < due))
            open.DueAt = due;
        open.UpdatedAt = now;
        return true;
    }

    /// <summary>Writes what the platform changed in a request that keeps waiting: from and to the same status, no account.</summary>
    private async Task<string> PlatformUpdateAsync(CompanyVerificationCase item, string reason, string[] types, DateTimeOffset now, CancellationToken ct)
    {
        var names = (await store.ListAsync<RegistrationDocumentType>(x => types.Contains(x.Code), ct)).Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal);
        var update = $"{reason} {string.Join(", ", names)}.";
        // Ten names of 200 characters exceed the 2,000 a history line holds.
        if (update.Length > 2000)
            update = update[..2000];
        store.Add(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = item.CaseId, FromStatus = item.Status, ToStatus = item.Status, Reason = update, ChangedByAccountId = null, ChangedAt = now });
        return update;
    }

    /// <summary>Brings one request back to its group (see <see cref="Outdated"/>), whoever opened it.</summary>
    private Task<bool> ReconcileAsync(Guid caseId, Guid companyId, string[] required, CancellationToken ct) => LockedAsync(companyId, async () =>
    {
        var now = clock.GetUtcNow();
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct);
        if (item is null || !CompanyVerificationRules.IsOpen(item.Status) || !Outdated(item, required, now, await SelfSubmittedAsync(item, ct)))
            return false;
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct);
        var mandatory = Mandatory(item, required);
        if (item.Severity != VerificationSeverity.SUSPEND)
        {
            if (mandatory.Length > 0 && !await SelfSubmittedAsync(item, ct))
            {
                var missing = company?.Status == CompanyStatus.ACTIVE ? Missing(required, await HeldDocumentsAsync(store, companyId, ct), companyId) : [];
                await ReplaceAsync(item, mandatory.Union(missing, StringComparer.Ordinal), now, ct);
                return true;
            }

            Close(item, ExpiredReason, now);
            store.Add(MembershipNotifications.Verification(item, "EXPIRED", now));
            await store.SaveAsync(ct);
            return true;
        }

        if (mandatory.Length > 0)
        {
            // What the owner already sent for review is decided as it is.
            if (item.Status != VerificationCaseStatus.AWAITING_OWNER)
                return false;
            await PlatformUpdateAsync(item, DropReason, item.RequestedDocumentTypes.Except(mandatory, StringComparer.Ordinal).ToArray(), now, ct);
            item.RequestedDocumentTypes = mandatory;
        }
        else
        {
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

            item.SuspendedByCase = false;
            // A dossier under review keeps waiting for the Super Admin; only the suspension ends.
            if (item.Status == VerificationCaseStatus.AWAITING_OWNER)
            {
                Close(item, WithdrawReason, now);
                store.Add(MembershipNotifications.Verification(item, "CANCELLED", now));
            }
        }

        item.UpdatedAt = now;
        store.Touch(item);
        await store.SaveAsync(ct);
        return true;
    }, ct);

    private Task<bool> SuspendAsync(Guid caseId, Guid companyId, CancellationToken ct) => LockedAsync(companyId, async () =>
    {
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct);
        if (item is null || company is null || !await SuspendOverdueAsync(store, item, company, clock.GetUtcNow(), ct))
            return false;
        await store.SaveAsync(ct);
        return true;
    }, ct);

    /// <summary>Suspends the company for a mandatory request still unanswered at its deadline, under the company lock; the
    /// caller saves. A late submission uses it too, so the result depends on when the owner sends the documents, never on
    /// when a pass runs.</summary>
    public static async Task<bool> SuspendOverdueAsync(ICompanyDataStore store, CompanyVerificationCase item, Company company, DateTimeOffset now, CancellationToken ct)
    {
        // Only a company that is active now: a suspension for another reason is left alone, so approving these documents
        // never lifts it.
        if (item.Severity != VerificationSeverity.SUSPEND || !CompanyVerificationRules.Overdue(item, now) || item.SuspendedByCase || company.Status != CompanyStatus.ACTIVE)
            return false;
        // The Super Admin may have made every requested type optional since the request was read.
        if (Mandatory(item, await RequiredAsync(store, ct)).Length == 0)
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
        return true;
    }
}
