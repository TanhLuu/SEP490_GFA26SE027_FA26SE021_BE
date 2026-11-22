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
/// with <see cref="DueDays"/> days to send it; a reverification that may suspend and is still unanswered at its
/// deadline suspends the association until the platform approves the documents. A type the Super Admin stops requiring
/// leaves the request the platform raised by itself; one left with nothing to send closes and lifts its suspension.
/// </summary>
public sealed class EnforceAssociationDocumentsCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, IAssociationDocumentRequirements requirements, TimeProvider clock) : IRequestHandler<EnforceAssociationDocumentsCommand, AssociationDocumentEnforcement>
{
    public const int DueDays = 14;
    public const string RequestReason = "Bổ sung giấy tờ bắt buộc của nền tảng còn thiếu trong hồ sơ pháp lý của hiệp hội.";
    public const string SuspensionReason = "Quá hạn bổ sung hồ sơ pháp lý theo yêu cầu của nền tảng.";
    public const string WithdrawReason = "Nền tảng không còn bắt buộc giấy tờ đã yêu cầu.";

    public async Task<AssociationDocumentEnforcement> Handle(EnforceAssociationDocumentsCommand request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var status = (await reader.TenantAsync(tenantId, ct))?.Status;
        if (status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
            return AssociationDocumentEnforcement.None;
        var open = await reader.OpenAsync(tenantId, false, ct);
        // A type the Super Admin no longer requires leaves the request the platform raised by itself, even while the
        // association is suspended for it.
        if (open is not null && RaisedByPlatform(open) && Extendable(open))
        {
            var stillRequired = (await requirements.ListAsync(tenantId, ct)).Where(x => x.Required).Select(x => x.Code).ToArray();
            if (open.RequestedDocumentTypes.Any(code => !stillRequired.Contains(code, StringComparer.Ordinal)))
                return await WithdrawAsync(tenantId, open.VerificationId, stillRequired, ct) ? AssociationDocumentEnforcement.Withdrawn : AssociationDocumentEnforcement.None;
        }

        if (status != TenantStatus.ACTIVE)
            return AssociationDocumentEnforcement.None;
        if (open is not null && Overdue(open, clock.GetUtcNow()))
            return await SuspendAsync(tenantId, open.VerificationId, ct) ? AssociationDocumentEnforcement.Suspended : AssociationDocumentEnforcement.None;
        // Only a reverification still waiting for the association can take a newly required type; one sent for review
        // is decided first and the next pass asks for whatever is still missing.
        if (open is not null && !Extendable(open))
            return AssociationDocumentEnforcement.None;
        var required = (await requirements.ListAsync(tenantId, ct)).Where(x => x.Required).Select(x => x.Code).ToArray();
        if (required.Length == 0)
            return AssociationDocumentEnforcement.None;
        var approved = (await reader.CasesAsync(tenantId, ct)).Where(x => x.Status == APPROVED).Select(x => x.VerificationId).ToArray();
        var held = (await files.DocumentsAsync(approved, ct)).Select(x => x.DocumentTypeCode).ToHashSet(StringComparer.Ordinal);
        var missing = required.Where(code => !held.Contains(code)).ToArray();
        if (missing.Length == 0)
            return AssociationDocumentEnforcement.None;
        if (open is not null)
            return missing.Any(code => !open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)) && await ExtendAsync(tenantId, open.VerificationId, missing, ct) ? AssociationDocumentEnforcement.Requested : AssociationDocumentEnforcement.None;
        return await RequestAsync(tenantId, missing.Take(MaximumRequested).ToArray(), ct) ? AssociationDocumentEnforcement.Requested : AssociationDocumentEnforcement.None;
    }

    private const int MaximumRequested = 10;

    /// <summary>A reverification the association is still preparing or completing.</summary>
    public static bool Extendable(LegalVerificationCase item) => item.Kind == AssociationVerificationKind.REVERIFICATION && item.Status is DRAFT or NEED_MORE_INFO;

    /// <summary>
    /// Adds newly required types to the waiting request, so the association is asked again instead of only after it
    /// closes, and gives it at least <see cref="DueDays"/> days for them.
    /// </summary>
    public static bool Extend(LegalVerificationCase item, IReadOnlyList<string> missing, DateTimeOffset now)
    {
        if (!Extendable(item))
            return false;
        var added = missing.Where(code => !item.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)).Take(Math.Max(0, MaximumRequested - item.RequestedDocumentTypes.Length)).ToArray();
        if (added.Length == 0)
            return false;
        item.RequestedDocumentTypes = [.. item.RequestedDocumentTypes, .. added];
        var due = now.AddDays(DueDays);
        if (!item.SuspendedByCase && (item.DueAt is null || item.DueAt < due))
            item.DueAt = due;
        Touch(item, now);
        return true;
    }

    private async Task<bool> ExtendAsync(Guid tenantId, Guid verificationId, string[] missing, CancellationToken ct)
    {
        var extended = false;
        await writer.InLockAsync(tenantId, async tenant =>
        {
            var now = clock.GetUtcNow();
            var item = await reader.CaseAsync(verificationId, true, ct);
            if (tenant?.Status != TenantStatus.ACTIVE || item is null || !Extend(item, missing, now))
                return;
            writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side = "AA" }), now));
            extended = true;
        }, ct);
        return extended;
    }

    /// <summary>A reverification that may suspend, still waiting for the association past its deadline.</summary>
    public static bool Overdue(LegalVerificationCase item, DateTimeOffset now) => item.Kind == AssociationVerificationKind.REVERIFICATION && item.Severity == AssociationVerificationSeverity.SUSPEND && item.IsOverdue(now) && !item.SuspendedByCase;

    private async Task<bool> RequestAsync(Guid tenantId, string[] missing, CancellationToken ct)
    {
        var opened = false;
        await writer.InLockAsync(tenantId, async tenant =>
        {
            // Rechecked under the association lock: the platform or the association may have acted meanwhile.
            if (tenant?.Status != TenantStatus.ACTIVE || await reader.OpenAsync(tenantId, false, ct) is not null)
                return;
            var now = clock.GetUtcNow();
            var item = new LegalVerificationCase
            {
                VerificationId = Guid.NewGuid(),
                TenantId = tenantId,
                Kind = AssociationVerificationKind.REVERIFICATION,
                Status = DRAFT,
                RequestedDocumentTypes = missing,
                Reason = RequestReason,
                DueAt = now.AddDays(DueDays),
                Severity = AssociationVerificationSeverity.SUSPEND,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1
            };
            writer.AddCase(item);
            writer.AddHistory(new AssociationVerificationHistory { HistoryId = Guid.NewGuid(), VerificationId = item.VerificationId, FromStatus = null, ToStatus = DRAFT, Reason = RequestReason, ChangedByAccountId = null, ChangedAt = now });
            writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side = "AA" }), now));
            opened = true;
        }, ct);
        return opened;
    }

    /// <summary>A request opened by this check rather than by the Super Admin.</summary>
    public static bool RaisedByPlatform(LegalVerificationCase item) => item.Kind == AssociationVerificationKind.REVERIFICATION && item.Reason == RequestReason;

    /// <summary>Drops the types no longer required; with none left the request closes and its suspension is lifted.</summary>
    public static bool Withdraw(LegalVerificationCase item, Tenant tenant, IReadOnlyList<string> required, DateTimeOffset now)
    {
        if (!RaisedByPlatform(item) || !Extendable(item))
            return false;
        var keep = item.RequestedDocumentTypes.Where(code => required.Contains(code, StringComparer.Ordinal)).ToArray();
        if (keep.Length == item.RequestedDocumentTypes.Length)
            return false;
        if (keep.Length > 0)
            item.RequestedDocumentTypes = keep;
        else
        {
            item.Status = CANCELLED;
            item.DecisionReason = WithdrawReason;
            item.DecidedAt = now;
            if (item.SuspendedByCase && tenant.TenantId == item.TenantId && tenant.Status == TenantStatus.SUSPENDED)
                tenant.RestoreAutomatically(WithdrawReason, now);
            item.SuspendedByCase = false;
        }

        Touch(item, now);
        return true;
    }

    private async Task<bool> WithdrawAsync(Guid tenantId, Guid verificationId, string[] required, CancellationToken ct)
    {
        var withdrawn = false;
        await writer.InLockAsync(tenantId, async tenant =>
        {
            var now = clock.GetUtcNow();
            var item = await reader.CaseAsync(verificationId, true, ct);
            if (tenant is null || item is null)
                return;
            var from = item.Status;
            var suspended = tenant.Status == TenantStatus.SUSPENDED;
            if (!Withdraw(item, tenant, required, now))
                return;
            if (item.Status != from)
                writer.AddHistory(new AssociationVerificationHistory { HistoryId = Guid.NewGuid(), VerificationId = item.VerificationId, FromStatus = from, ToStatus = item.Status, Reason = WithdrawReason, ChangedByAccountId = null, ChangedAt = now });
            if (suspended && tenant.Status == TenantStatus.ACTIVE)
                writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenantId, 1, JsonSerializer.Serialize(new { tenantId, status = tenant.Status.ToString(), reason = WithdrawReason }), now));
            writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side = "AA" }), now));
            withdrawn = true;
        }, ct);
        return withdrawn;
    }

    private async Task<bool> SuspendAsync(Guid tenantId, Guid verificationId, CancellationToken ct)
    {
        var suspended = false;
        await writer.InLockAsync(tenantId, async tenant =>
        {
            var now = clock.GetUtcNow();
            var item = await reader.CaseAsync(verificationId, true, ct);
            // Only an association active now: a suspension for another reason is left alone, so approving these
            // documents never lifts it.
            if (tenant?.Status != TenantStatus.ACTIVE || item is null || !Overdue(item, now))
                return;
            tenant.SuspendAutomatically(SuspensionReason, now);
            writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenantId, 1, JsonSerializer.Serialize(new { tenantId, status = tenant.Status.ToString(), reason = SuspensionReason }), now));
            item.SuspendedByCase = true;
            Touch(item, now);
            suspended = true;
        }, ct);
        return suspended;
    }
}
