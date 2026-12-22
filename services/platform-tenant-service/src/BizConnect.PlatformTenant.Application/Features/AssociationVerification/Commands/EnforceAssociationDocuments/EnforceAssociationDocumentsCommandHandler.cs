using System.Text.Json;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;
/// <summary>
/// An active association must hold, in its approved legal dossiers, every document type the platform requires now,
/// including associations created before a type became required. One missing a type gets a reverification request
/// with <see cref="DefaultDueDays"/> days to send it; still unanswered at its deadline, it suspends the association until
/// the platform approves the documents.
/// <para>One request holds one group of documents. An enforced request (SUSPEND) holds only required types: a type no
/// longer required leaves it, one left with nothing closes, and an association it suspended is restored. A reminder
/// (NOTICE) holds only optional types: it closes by itself at its deadline without suspending, and gives way to an
/// enforced request when a required document is needed.</para>
/// </summary>
public sealed class EnforceAssociationDocumentsCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, IAssociationDocumentRequirements requirements, TimeProvider clock) : IRequestHandler<EnforceAssociationDocumentsCommand, AssociationDocumentEnforcement>
{
    public const string RequestReason = "Bổ sung giấy tờ bắt buộc của nền tảng còn thiếu trong hồ sơ pháp lý của hiệp hội.";
    public const string SuspensionReason = "Quá hạn bổ sung hồ sơ pháp lý theo yêu cầu của nền tảng.";
    public const string WithdrawReason = "Nền tảng không còn bắt buộc giấy tờ đã yêu cầu.";
    public const string UnusedReason = "Nền tảng không còn dùng loại giấy tờ đã yêu cầu cho hiệp hội.";
    public const string ExpiredReason = "Đã quá hạn nộp nên hệ thống tự đóng hồ sơ. Hiệp hội không bị tạm đình chỉ.";
    public const string ReplacedReason = "Hệ thống đóng hồ sơ này vì hiệp hội cần nộp giấy tờ bắt buộc trong một yêu cầu mới.";
    public const string ReplacedNote = "Hồ sơ giấy tờ không bắt buộc đang làm dở đã được đóng, tệp đã tải vẫn xem được trong lịch sử.";
    public const string ExtensionReason = "Hệ thống thêm giấy tờ bắt buộc cần nộp:";
    public const string DropReason = "Hệ thống bỏ giấy tờ không còn cần nộp khỏi yêu cầu:";

    public async Task<AssociationDocumentEnforcement> Handle(EnforceAssociationDocumentsCommand request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var status = (await reader.TenantAsync(tenantId, ct))?.Status;
        if (status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
            return AssociationDocumentEnforcement.None;
        var open = await reader.OpenAsync(tenantId, false, ct);
        // An initial dossier is checked when it is submitted; a suspended association with nothing open has nothing to do.
        if (open is null ? status != TenantStatus.ACTIVE : open.Kind != AssociationVerificationKind.REVERIFICATION)
            return AssociationDocumentEnforcement.None;
        var catalog = await requirements.ListAsync(tenantId, ct);
        if (open is null)
            return await MissingAsync(tenantId, catalog, ct) is { Length: > 0 }
                ? await InLockAsync(tenantId, (tenant, now) => RequestMissingAsync(tenant, catalog, now, ct), ct) : AssociationDocumentEnforcement.None;
        var self = await SelfSubmittedAsync(open, ct);
        if (Outdated(open, catalog, clock.GetUtcNow(), self))
            return await InLockAsync(tenantId, (tenant, now) => ReconcileAsync(tenant, open.VerificationId, catalog, now, self, ct), ct);
        // One sent for review is decided first; the next pass asks for whatever is still missing.
        if (status != TenantStatus.ACTIVE || !Extendable(open))
            return AssociationDocumentEnforcement.None;
        if (Overdue(open, clock.GetUtcNow()))
            return await InLockAsync(tenantId, (tenant, now) => SuspendAsync(tenant, open.VerificationId, now, ct), ct);
        return (await MissingAsync(tenantId, catalog, ct)).Any(code => self || !open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal))
            ? await InLockAsync(tenantId, (tenant, now) => RequestMissingAsync(tenant, catalog, now, ct), ct) : AssociationDocumentEnforcement.None;
    }

    private const int MaximumRequested = 10;

    /// <summary>A reverification the association is still preparing or completing.</summary>
    public static bool Extendable(LegalVerificationCase item) => item.Kind == AssociationVerificationKind.REVERIFICATION && item.Status is DRAFT or NEED_MORE_INFO;

    /// <summary>A reverification that may suspend, still waiting for the association past its deadline.</summary>
    public static bool Overdue(LegalVerificationCase item, DateTimeOffset now) => item.Kind == AssociationVerificationKind.REVERIFICATION && item.Severity == AssociationVerificationSeverity.SUSPEND && item.IsOverdue(now) && !item.SuspendedByCase;

    /// <summary>True when the request no longer matches its group: an enforced one asks for a type that is not required; a
    /// waiting reminder asks for one that is, for one no longer offered to associations, or has passed its deadline. A dossier the
    /// association opened on its own gives way only when a required document is really missing, not because a type it already
    /// holds became required while a newer version was being prepared.</summary>
    private static bool Outdated(LegalVerificationCase item, IReadOnlyList<AssociationDocumentType> catalog, DateTimeOffset now, bool self)
    {
        var required = RequiredTypes(item.RequestedDocumentTypes, catalog).Length;
        if (item.Severity == AssociationVerificationSeverity.SUSPEND)
            return required < item.RequestedDocumentTypes.Length && (Extendable(item) || required == 0 && item.SuspendedByCase);
        return Extendable(item) && (required > 0 && !self || item.IsOverdue(now) || item.RequestedDocumentTypes.Any(code => catalog.All(x => x.Code != code)));
    }

    /// <summary>Every change rereads the association and its dossier under the association lock: the platform or the
    /// association may have acted since the pass read them.</summary>
    private async Task<AssociationDocumentEnforcement> InLockAsync(Guid tenantId, Func<Tenant, DateTimeOffset, Task<AssociationDocumentEnforcement>> work, CancellationToken ct)
    {
        var result = AssociationDocumentEnforcement.None;
        await writer.InLockAsync(tenantId, async tenant =>
        {
            if (tenant?.Status is TenantStatus.ACTIVE or TenantStatus.SUSPENDED)
                result = await work(tenant, clock.GetUtcNow());
        }, ct);
        return result;
    }

    /// <summary>Required types the association holds in no approved dossier.</summary>
    private Task<string[]> MissingAsync(Guid tenantId, IReadOnlyList<AssociationDocumentType> catalog, CancellationToken ct) => MissingAsync(reader, files, tenantId, catalog, ct);
    public static async Task<string[]> MissingAsync(IAssociationVerificationReader reader, IAssociationVerificationFiles files, Guid tenantId, IReadOnlyList<AssociationDocumentType> catalog, CancellationToken ct)
    {
        var required = catalog.Where(x => x.Required).Select(x => x.Code).ToArray();
        if (required.Length == 0)
            return [];
        var held = (await files.DocumentsAsync((await reader.ApprovedCasesAsync(tenantId, ct)).Select(x => x.VerificationId).ToArray(), ct)).Select(x => x.DocumentTypeCode).ToHashSet(StringComparer.Ordinal);
        return required.Where(code => !held.Contains(code)).ToArray();
    }

    /// <summary>Asks for the missing required types: in a new request, in the enforced one still waiting (at least
    /// <see cref="DefaultDueDays"/> days for them), or in a new one that takes the place of a waiting reminder.</summary>
    private async Task<AssociationDocumentEnforcement> RequestMissingAsync(Tenant tenant, IReadOnlyList<AssociationDocumentType> catalog, DateTimeOffset now, CancellationToken ct)
    {
        if (tenant.Status != TenantStatus.ACTIVE)
            return AssociationDocumentEnforcement.None;
        var missing = await MissingAsync(tenant.TenantId, catalog, ct);
        var open = await reader.OpenAsync(tenant.TenantId, true, ct);
        if (missing.Length == 0 || open is not null && !Extendable(open))
            return AssociationDocumentEnforcement.None;
        // Its deadline may have passed while this pass waited for the lock: an overdue request suspends, it is never extended.
        if (open is not null && Overdue(open, now))
            return await SuspendAsync(tenant, open.VerificationId, now, ct);
        if (open is null)
            AddRequest(tenant.TenantId, missing, now);
        else if (open.Severity != AssociationVerificationSeverity.SUSPEND)
            await ReplaceAsync(open, missing, now, ct);
        else
        {
            var added = missing.Where(code => !open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)).Take(Math.Max(0, MaximumRequested - open.RequestedDocumentTypes.Length)).ToArray();
            if (added.Length == 0)
                return AssociationDocumentEnforcement.None;
            open.RequestedDocumentTypes = [.. open.RequestedDocumentTypes, .. added];
            var due = now.AddDays(DefaultDueDays);
            if (!open.SuspendedByCase && (open.DueAt is null || open.DueAt < due))
                open.DueAt = due;
            Touch(open, now);
            History(open, open.Status, $"{ExtensionReason} {Names(added, catalog)}.", now);
            Notice(open, now);
        }

        return AssociationDocumentEnforcement.Requested;
    }

    /// <summary>Brings the request back to its group (see <see cref="Outdated"/>), whoever opened it.</summary>
    private async Task<AssociationDocumentEnforcement> ReconcileAsync(Tenant tenant, Guid verificationId, IReadOnlyList<AssociationDocumentType> catalog, DateTimeOffset now, bool self, CancellationToken ct)
    {
        var item = await reader.CaseAsync(verificationId, true, ct);
        if (item is null || !item.IsOpen() || !Outdated(item, catalog, now, self))
            return AssociationDocumentEnforcement.None;
        var required = RequiredTypes(item.RequestedDocumentTypes, catalog);
        if (item.Severity != AssociationVerificationSeverity.SUSPEND)
        {
            if (required.Length > 0 && !self)
            {
                var missing = tenant.Status == TenantStatus.ACTIVE ? await MissingAsync(tenant.TenantId, catalog, ct) : [];
                await ReplaceAsync(item, required.Union(missing, StringComparer.Ordinal), now, ct);
                return AssociationDocumentEnforcement.Requested;
            }

            var offered = item.RequestedDocumentTypes.Where(code => catalog.Any(x => x.Code == code)).ToArray();
            if (item.IsOverdue(now) || offered.Length == 0)
            {
                var reason = item.IsOverdue(now) ? ExpiredReason : UnusedReason;
                Close(item, reason, now);
                Notice(item, now, reason, self);
            }
            else
                Drop(item, offered, catalog, now);
            return AssociationDocumentEnforcement.Withdrawn;
        }

        if (required.Length > 0)
        {
            Drop(item, required, catalog, now);
            return AssociationDocumentEnforcement.Withdrawn;
        }

        if (item.SuspendedByCase && tenant.Status == TenantStatus.SUSPENDED)
        {
            tenant.RestoreAutomatically(WithdrawReason, now);
            StatusNotice(tenant, WithdrawReason, now);
        }

        item.SuspendedByCase = false;
        // A dossier under review keeps waiting for the Super Admin; only the suspension ends.
        if (Extendable(item))
        {
            Close(item, WithdrawReason, now);
            Notice(item, now, WithdrawReason);
        }
        else
            Touch(item, now);
        return AssociationDocumentEnforcement.Withdrawn;
    }

    private async Task<AssociationDocumentEnforcement> SuspendAsync(Tenant tenant, Guid verificationId, DateTimeOffset now, CancellationToken ct)
    {
        var item = await reader.CaseAsync(verificationId, true, ct);
        if (item is null || !SuspendOverdue(tenant, item, now))
            return AssociationDocumentEnforcement.None;
        StatusNotice(tenant, SuspensionReason, now);
        Touch(item, now);
        return AssociationDocumentEnforcement.Suspended;
    }

    /// <summary>Suspends the association for a required request still unanswered at its deadline, under the association lock;
    /// the caller sends the notice. A late submission uses it too, so the result depends on when the association sends the
    /// documents, never on when a pass runs.</summary>
    public static bool SuspendOverdue(Tenant tenant, LegalVerificationCase item, DateTimeOffset now)
    {
        // Only an association active now: a suspension for another reason is left alone, so approving these documents
        // never lifts it.
        if (tenant.Status != TenantStatus.ACTIVE || !Overdue(item, now))
            return false;
        tenant.SuspendAutomatically(SuspensionReason, now);
        item.SuspendedByCase = true;
        return true;
    }

    private void AddRequest(Guid tenantId, IEnumerable<string> types, DateTimeOffset now, string? note = null)
    {
        var item = new LegalVerificationCase
        {
            VerificationId = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = AssociationVerificationKind.REVERIFICATION,
            Status = DRAFT,
            RequestedDocumentTypes = types.Take(MaximumRequested).ToArray(),
            Reason = RequestReason,
            DueAt = now.AddDays(DefaultDueDays),
            Severity = AssociationVerificationSeverity.SUSPEND,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1
        };
        writer.AddCase(item);
        History(item, null, RequestReason, now);
        Notice(item, now, note);
    }

    /// <summary>An association has one open dossier, so the waiting reminder (its files and history are kept) makes room for
    /// an enforced request with a full deadline.</summary>
    private async Task ReplaceAsync(LegalVerificationCase reminder, IEnumerable<string> types, DateTimeOffset now, CancellationToken ct)
    {
        Close(reminder, ReplacedReason, now);
        await writer.FlushAsync(ct);
        AddRequest(reminder.TenantId, types, now, ReplacedNote);
    }

    private void Close(LegalVerificationCase item, string reason, DateTimeOffset now)
    {
        var from = item.Status;
        item.Status = CANCELLED;
        item.DecisionReason = reason;
        item.DecidedAt = now;
        Touch(item, now);
        History(item, from, reason, now);
    }

    private void Drop(LegalVerificationCase item, string[] keep, IReadOnlyList<AssociationDocumentType> catalog, DateTimeOffset now)
    {
        var names = Names(item.RequestedDocumentTypes.Except(keep, StringComparer.Ordinal), catalog);
        item.RequestedDocumentTypes = keep;
        Touch(item, now);
        History(item, item.Status, names.Length > 0 ? $"{DropReason} {names}." : UnusedReason, now);
    }

    /// <summary>Names as the association sees them; a type no longer offered has no name to show here.</summary>
    private static string Names(IEnumerable<string> codes, IReadOnlyList<AssociationDocumentType> catalog)
    {
        var names = string.Join(", ", codes.Select(code => catalog.FirstOrDefault(x => x.Code == code)?.Name).OfType<string>().Order(StringComparer.Ordinal));
        // A history line holds 1,000 characters.
        return names.Length > 900 ? names[..900] + "…" : names;
    }

    // From and to the same status with no account: the platform's own update of a request that keeps waiting.
    private void History(LegalVerificationCase item, AssociationVerificationStatus? from, string reason, DateTimeOffset now) =>
        writer.AddHistory(new AssociationVerificationHistory { HistoryId = Guid.NewGuid(), VerificationId = item.VerificationId, FromStatus = from, ToStatus = item.Status, Reason = reason, ChangedByAccountId = null, ChangedAt = now });

    private async Task<bool> SelfSubmittedAsync(LegalVerificationCase item, CancellationToken ct) => (await reader.SelfSubmittedAsync([item.VerificationId], ct)).Length > 0;

    private void Notice(LegalVerificationCase item, DateTimeOffset now, string? note = null, bool selfSubmitted = false) =>
        writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId = item.TenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side = "AA", note, selfSubmitted }), now));

    private void StatusNotice(Tenant tenant, string reason, DateTimeOffset now) =>
        writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenant.TenantId, 1, JsonSerializer.Serialize(new { tenantId = tenant.TenantId, status = tenant.Status.ToString(), reason }), now));
}
