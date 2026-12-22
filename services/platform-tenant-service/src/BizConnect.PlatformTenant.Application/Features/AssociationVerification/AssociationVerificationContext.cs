using BizConnect.Storage;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification;
/// <summary>Shared dossier transaction, view and decision mechanics; public use cases live in handlers.</summary>
public abstract class AssociationVerificationContext(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog)
{
    protected readonly IAssociationVerificationReader reader = reader;
    protected readonly IAssociationVerificationFiles files = files;
    protected readonly IAssociationVerificationWriter writer = writer;
    protected readonly ICurrentAccount account = account;
    protected readonly ITenantAccessAuthorizer access = access;
    protected readonly TimeProvider clock = clock;
    protected readonly IPrivateFileStorage storage = storage;
    protected readonly IAssociationDocumentCatalog catalog = catalog;
    protected Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    protected void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }

    // ---------- Shared ----------
    /// <param name="decide">Gets the same catalog the confirmed consequence was checked against, so both always agree.</param>
    protected async Task<AssociationLegalView> DecideAsync(Guid verificationId, AssociationVerificationDecision input, Func<AssociationVerificationConsequences, AssociationVerificationConsequence?> consequence, Action<LegalVerificationCase, Tenant, bool, IReadOnlyList<AssociationDocumentType>, DateTimeOffset> decide, CancellationToken ct, bool notify = true)
    {
        Platform();
        var located = await reader.CaseAsync(verificationId, false, ct) ?? throw new NotFoundException("Legal dossier was not found.");
        var types = await catalog.ListAsync(ct);
        await WriteAsync(located.TenantId, async (tenant, now) =>
        {
            var current = (await reader.CaseAsync(verificationId, true, ct))!;
            if (current.Version != input.Version)
                throw Stale();
            var self = await SelfSubmittedAsync(current, ct);
            if (input.Consequence is not null)
                RequireConsequence(input.Consequence, consequence(await ConsequencesAsync(current, tenant, self, types, ct)));
            var from = current.Status;
            decide(current, tenant, self, types, now);
            current.DecidedByAccountId = Actor;
            Touch(current, now);
            if (current.Status != from)
                History(current, from, current.Status, current.DecisionReason, now);
            if (notify)
                Notice(current, "AA", now, self);
        }, ct);
        return await ViewAsync(located.TenantId, types, ct);
    }

    protected async Task<bool> SelfSubmittedAsync(LegalVerificationCase item, CancellationToken ct) => (await reader.SelfSubmittedAsync([item.VerificationId], ct)).Length > 0;

    /// <summary>What each decision would do now, from the current catalog, the dossier and what suspended the association.</summary>
    protected async Task<AssociationVerificationConsequences> ConsequencesAsync(LegalVerificationCase item, Tenant tenant, bool self, IReadOnlyList<AssociationDocumentType> types, CancellationToken ct)
    {
        var suspended = tenant.Status == TenantStatus.SUSPENDED;
        var owns = suspended && item.SuspendedByCase;
        var stays = owns ? StandingAfter.STILL_SUSPENDED : suspended ? StandingAfter.SUSPENDED_BY_ADMIN : tenant.Status == TenantStatus.ACTIVE ? StandingAfter.UNCHANGED : StandingAfter.NOT_ACTIVATED;
        var freed = owns ? StandingAfter.RESTORED : stays;
        var submitted = item.Status == SUBMITTED;
        if (item.Kind == AssociationVerificationKind.INITIAL)
            return submitted ? new(new(stays, tenant.Status == TenantStatus.PENDING ? NextStep.CAN_PURCHASE : NextStep.DONE), new(stays, NextStep.RETURNED), new(stays, NextStep.MAY_RESUBMIT), null) : new(null, null, null, null);
        var required = !self && RequiredTypes(item.RequestedDocumentTypes, types).Length > 0;
        var missing = (await EnforceAssociationDocumentsCommandHandler.MissingAsync(reader, files, item.TenantId, types, ct)).Length > 0;
        var closed = new AssociationVerificationConsequence(freed, missing ? NextStep.ASKED_AGAIN : NextStep.CLOSED);
        var cancel = item.IsOpen() && !self ? closed : null;
        if (!submitted)
            return new(null, null, null, cancel);
        var enforced = required && item.Severity == AssociationVerificationSeverity.SUSPEND;
        return new(new(freed, NextStep.DONE),
            required ? new(stays, NextStep.RETURNED_MANDATORY) : new(freed, missing ? NextStep.RETURNED_REPLACED : NextStep.RETURNED_OPTIONAL),
            enforced ? new(suspended ? stays : tenant.Status == TenantStatus.ACTIVE ? StandingAfter.SUSPENDED : stays, NextStep.NEW_REQUEST) : closed, cancel);
    }

    /// <summary>The Super Admin confirmed one consequence; when it changed since, nothing is done and the new one has to be
    /// confirmed.</summary>
    protected static void RequireConsequence(string confirmed, AssociationVerificationConsequence? actual)
    {
        if (actual?.Code != confirmed)
            throw Rule("LEGAL_CONSEQUENCE_CHANGED");
    }

    /// <summary>Why the administrator cannot add optional documents on their own now; null when they can. Required documents
    /// come first, so a dossier of optional ones never holds back what the association still owes.</summary>
    protected async Task<string?> SelfSubmissionBlockAsync(Tenant tenant, IReadOnlyList<AssociationDocumentType> types, CancellationToken ct)
    {
        if (!await reader.ApprovedAsync(tenant.TenantId, ct))
            return "LEGAL_NOT_VERIFIED";
        if (tenant.Status != TenantStatus.ACTIVE)
            return "TENANT_NOT_ACTIVE";
        if (account.AccountId is not { } actor || !await reader.AdministeredByAsync(tenant.TenantId, actor, ct))
            return "SELF_SUBMISSION_OWNER_UNKNOWN";
        return (await EnforceAssociationDocumentsCommandHandler.MissingAsync(reader, files, tenant.TenantId, types, ct)).Length > 0 ? "MANDATORY_DOCUMENTS_MISSING" : null;
    }

    protected async Task RequireSelfSubmissionAsync(Tenant tenant, IReadOnlyList<AssociationDocumentType> types, CancellationToken ct)
    {
        if (await SelfSubmissionBlockAsync(tenant, types, ct) is { } block)
            throw Rule(block);
    }

    protected async Task<AssociationLegalView> ViewAsync(Guid tenantId, IReadOnlyList<AssociationDocumentType> types, CancellationToken ct)
    {
        var tenant = await reader.TenantAsync(tenantId, ct) ?? throw new NotFoundException("Association was not found.");
        var now = clock.GetUtcNow();
        var cases = await reader.CasesAsync(tenantId, ct);
        var ids = cases.Select(x => x.VerificationId).ToArray();
        // Every file ever sent, removed ones included, so each round shows what the platform reviewed.
        var documents = await files.DocumentsAsync(ids, ct, includeRemoved: true);
        var history = await files.HistoryAsync(ids, ct);
        var self = (await reader.SelfSubmittedAsync(ids, ct)).ToHashSet();
        var open = cases.FirstOrDefault(x => x.IsOpen());
        var consequences = open is not null && account.IsSuperAdmin ? await ConsequencesAsync(open, tenant, self.Contains(open.VerificationId), types, ct) : null;
        AssociationVerificationView View(LegalVerificationCase item) => new(item, documents.Where(d => d.VerificationId == item.VerificationId).Select(d => new AssociationVerificationDocumentView(d.DocumentId, d.VerificationId, d.DocumentTypeCode, d.DocumentTypeName, d.Required, d.FileName, d.ContentType, d.Size, d.UploadedAt, item.SubmittedAt is { } submitted && d.UploadedAt <= submitted, d.RemovedAt)).ToArray(), history.Where(h => h.VerificationId == item.VerificationId).Select(h => new AssociationVerificationHistoryView(h.FromStatus, h.ToStatus, h.Reason, h.ChangedAt)).ToArray(), item.IsOverdue(now), self.Contains(item.VerificationId), item == open ? consequences : null);
        var current = open ?? cases.FirstOrDefault();
        var openDocuments = open is null ? [] : documents.Where(d => d.VerificationId == open.VerificationId && d.RemovedAt == null).ToArray();
        var checklist = (open?.Kind == AssociationVerificationKind.REVERIFICATION ? open.RequestedDocumentTypes.Select(code => types.FirstOrDefault(t => t.Code == code) ?? new AssociationDocumentType(code, openDocuments.FirstOrDefault(d => d.DocumentTypeCode == code)?.DocumentTypeName ?? code, null, true)).Select(t => t with { Required = open.Severity == AssociationVerificationSeverity.SUSPEND }) : types).Select(t => new AssociationDocumentChecklistItem(t.Code, t.Name, t.Description, t.Required, openDocuments.Any(d => d.DocumentTypeCode == t.Code))).ToArray();
        var verifiedAt = await reader.VerifiedAtAsync(tenantId, ct);
        // Everything the association has sent for review: dossier files, then evidence attached to its profile change
        // requests. Files not sent yet are left out; files removed after review stay, marked as removed.
        var submitted = cases.SelectMany(c => documents.Where(d => d.VerificationId == c.VerificationId && c.SubmittedAt is { } sent && d.UploadedAt <= sent).Select(d => new AssociationSubmittedDocumentView(self.Contains(c.VerificationId) ? SelfSubmittedSource : c.Kind.ToString(), c.VerificationId, c.Status.ToString(), d.DocumentId, d.DocumentTypeCode, d.DocumentTypeName, d.FileName, d.ContentType, d.Size, d.UploadedAt, d.RemovedAt))).ToList();
        var changes = await files.SubmittedChangesAsync(tenantId, ct);
        submitted.AddRange(changes.Select(x => new AssociationSubmittedDocumentView("CHANGE_REQUEST", x.Attachment.RequestId, x.Status.ToString(), x.Attachment.AttachmentId, x.Attachment.DocumentTypeCode, x.Attachment.DocumentTypeName, x.Attachment.FileName, x.Attachment.ContentType, x.Attachment.Size, x.Attachment.CreatedAt, x.Attachment.RemovedAt)));
        // The administrator's own dossier still being prepared takes more files; any other open one has to end first.
        var own = open is not null && self.Contains(open.VerificationId);
        var blocked = account.IsSuperAdmin ? null : await SelfSubmissionBlockAsync(tenant, types, ct)
            ?? (open is null ? null : !own || !open.IsEditable() ? "LEGAL_VERIFICATION_ALREADY_OPEN" : open.IsOverdue(now) ? "LEGAL_REQUEST_EXPIRED" : null);
        var items = await DocumentItemsAsync(tenantId, types, open, own, openDocuments, blocked is null && !account.IsSuperAdmin, ct);
        return new(tenantId, tenant.LegalName, tenant.Status.ToString(), verifiedAt, verifiedAt is not null, current is null ? null : View(current), checklist, cases.Where(x => x != current).Select(View).ToArray(), submitted.OrderByDescending(x => x.UploadedAt).ToArray(), tenant.TaxId, items, blocked);
    }

    /// <summary>Each type with its current approved version (from every approved dossier, however old) and what the open
    /// dossier does with it.</summary>
    private async Task<IReadOnlyList<AssociationLegalDocumentItem>> DocumentItemsAsync(Guid tenantId, IReadOnlyList<AssociationDocumentType> types, LegalVerificationCase? open, bool own, AssociationVerificationDocument[] openDocuments, bool canAdd, CancellationToken ct)
    {
        var approved = (await reader.ApprovedCasesAsync(tenantId, ct)).ToDictionary(x => x.VerificationId, x => x.DecidedAt ?? x.UpdatedAt);
        var held = await files.DocumentsAsync(approved.Keys.ToArray(), ct);
        DocumentProgress? Progress(string code) => open is null ? null
            : openDocuments.Any(d => d.DocumentTypeCode == code) ? open.Status == SUBMITTED ? DocumentProgress.IN_REVIEW : open.Status == NEED_MORE_INFO ? DocumentProgress.NEEDS_MORE : DocumentProgress.DRAFT
            : !own && open.IsEditable() && (open.Kind == AssociationVerificationKind.INITIAL || open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal)) ? DocumentProgress.REQUESTED : null;
        return types.OrderByDescending(x => x.Required).ThenBy(x => x.Name, StringComparer.Ordinal).Select(type =>
        {
            var current = held.Where(d => d.DocumentTypeCode == type.Code).GroupBy(d => d.VerificationId).OrderByDescending(g => approved[g.Key]).FirstOrDefault();
            return new AssociationLegalDocumentItem(type.Code, type.Name, type.Description, type.Required, current is null ? null : approved[current.Key],
                current?.OrderBy(d => d.UploadedAt).Select(d => new AssociationVerificationDocumentView(d.DocumentId, d.VerificationId, d.DocumentTypeCode, d.DocumentTypeName, d.Required, d.FileName, d.ContentType, d.Size, d.UploadedAt, true)).ToArray() ?? [],
                Progress(type.Code), canAdd && !type.Required);
        }).ToArray();
    }

    protected void History(LegalVerificationCase item, AssociationVerificationStatus? from, AssociationVerificationStatus to, string? reason, DateTimeOffset now) => writer.AddHistory(new AssociationVerificationHistory { HistoryId = Guid.NewGuid(), VerificationId = item.VerificationId, FromStatus = from, ToStatus = to, Reason = reason, ChangedByAccountId = account.AccountId, ChangedAt = now });
    /// <summary>In-app notice: "SA" when the association submits, "AA" when the platform decides or asks for documents.</summary>
    protected void Notice(LegalVerificationCase item, string side, DateTimeOffset now, bool selfSubmitted = false) => writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId = item.TenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side, selfSubmitted }), now));
    protected void StatusNotice(Tenant tenant, string reason, DateTimeOffset now) => writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenant.TenantId, 1, JsonSerializer.Serialize(new { tenantId = tenant.TenantId, status = tenant.Status.ToString(), reason }), now));
    protected void Restore(LegalVerificationCase dossier, Tenant tenant, string reason, DateTimeOffset now)
    {
        if (dossier.RestoreOwnedSuspension(tenant, Actor, reason, now))
            StatusNotice(tenant, reason, now);
    }

    /// <summary>An optional request ends at its deadline, even in the minutes before the platform closes it.</summary>
    protected static void RequireNotExpired(LegalVerificationCase item, DateTimeOffset now)
    {
        if (item.Kind == AssociationVerificationKind.REVERIFICATION && item.Severity != AssociationVerificationSeverity.SUSPEND && item.IsOverdue(now))
            throw Rule("LEGAL_REQUEST_EXPIRED");
    }

    protected Task WriteAsync(Guid tenantId, Func<Tenant, DateTimeOffset, Task> work, CancellationToken ct) => writer.InLockAsync(tenantId, tenant =>
    {
        if ((tenant ?? throw new NotFoundException("Association was not found.")).Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
            throw new ConflictException("Hiệp hội đã đóng nên hồ sơ pháp lý chỉ còn để xem.", "TENANT_CLOSED");
        return work(tenant, clock.GetUtcNow());
    }, ct);
    protected Task<LegalVerificationCase?> OpenAsync(Guid tenantId, CancellationToken ct, bool tracking = true) => reader.OpenAsync(tenantId, tracking, ct);
    protected Task<bool> IsApprovedAsync(Guid tenantId, CancellationToken ct) => reader.ApprovedAsync(tenantId, ct);
    protected async Task<AssociationLegalView> ReadLegalViewAsync(Guid tenantId, CancellationToken ct) => await ViewAsync(tenantId, await catalog.ListAsync(ct), ct);
    protected async Task<AssociationVerificationFile> ReadLegalFileAsync(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        var document = await files.FindAsync(documentId, null, tenantId, false, ct) ?? throw new NotFoundException("Document was not found.");
        return new(document.FileName, document.ContentType, await storage.ReadAsync(StorageKind, document.VerificationId, document.ObjectKey, document.ChecksumSha256, document.Size, ct));
    }
}
