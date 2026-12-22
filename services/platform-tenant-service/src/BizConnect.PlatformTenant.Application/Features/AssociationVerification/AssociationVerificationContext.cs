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
    protected async Task<AssociationLegalView> DecideAsync(Guid verificationId, AssociationVerificationDecision input, Action<LegalVerificationCase, Tenant, DateTimeOffset> decide, CancellationToken ct, bool notify = true)
    {
        Platform();
        var located = await reader.CaseAsync(verificationId, false, ct) ?? throw new NotFoundException("Legal dossier was not found.");
        await WriteAsync(located.TenantId, async (tenant, now) =>
        {
            var current = (await reader.CaseAsync(verificationId, true, ct))!;
            if (current.Version != input.Version)
                throw Stale();
            var from = current.Status;
            decide(current, tenant, now);
            current.DecidedByAccountId = Actor;
            Touch(current, now);
            if (current.Status != from)
                History(current, from, current.Status, current.DecisionReason, now);
            if (notify)
                Notice(current, "AA", now);
        }, ct);
        return await ReadLegalViewAsync(located.TenantId, ct);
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
        AssociationVerificationView View(LegalVerificationCase item) => new(item, documents.Where(d => d.VerificationId == item.VerificationId).Select(d => new AssociationVerificationDocumentView(d.DocumentId, d.VerificationId, d.DocumentTypeCode, d.DocumentTypeName, d.Required, d.FileName, d.ContentType, d.Size, d.UploadedAt, item.SubmittedAt is { } submitted && d.UploadedAt <= submitted, d.RemovedAt)).ToArray(), history.Where(h => h.VerificationId == item.VerificationId).Select(h => new AssociationVerificationHistoryView(h.FromStatus, h.ToStatus, h.Reason, h.ChangedAt)).ToArray(), item.IsOverdue(now));
        var open = cases.FirstOrDefault(x => x.IsOpen());
        var current = open ?? cases.FirstOrDefault();
        var openDocuments = open is null ? [] : documents.Where(d => d.VerificationId == open.VerificationId && d.RemovedAt == null).ToArray();
        var checklist = (open?.Kind == AssociationVerificationKind.REVERIFICATION ? open.RequestedDocumentTypes.Select(code => types.FirstOrDefault(t => t.Code == code) ?? new AssociationDocumentType(code, openDocuments.FirstOrDefault(d => d.DocumentTypeCode == code)?.DocumentTypeName ?? code, null, true)).Select(t => t with { Required = open.Severity == AssociationVerificationSeverity.SUSPEND }) : types).Select(t => new AssociationDocumentChecklistItem(t.Code, t.Name, t.Description, t.Required, openDocuments.Any(d => d.DocumentTypeCode == t.Code))).ToArray();
        var verifiedAt = cases.Where(x => x.Status == APPROVED).Max(x => x.DecidedAt);
        // Everything the association has sent for review: dossier files, then evidence attached to its profile change
        // requests. Files not sent yet are left out; files removed after review stay, marked as removed.
        var submitted = cases.SelectMany(c => documents.Where(d => d.VerificationId == c.VerificationId && c.SubmittedAt is { } sent && d.UploadedAt <= sent).Select(d => new AssociationSubmittedDocumentView(c.Kind.ToString(), c.VerificationId, c.Status.ToString(), d.DocumentId, d.DocumentTypeCode, d.DocumentTypeName, d.FileName, d.ContentType, d.Size, d.UploadedAt, d.RemovedAt))).ToList();
        var changes = await files.SubmittedChangesAsync(tenantId, ct);
        submitted.AddRange(changes.Select(x => new AssociationSubmittedDocumentView("CHANGE_REQUEST", x.Attachment.RequestId, x.Status.ToString(), x.Attachment.AttachmentId, x.Attachment.DocumentTypeCode, x.Attachment.DocumentTypeName, x.Attachment.FileName, x.Attachment.ContentType, x.Attachment.Size, x.Attachment.CreatedAt, x.Attachment.RemovedAt)));
        return new(tenantId, tenant.LegalName, tenant.Status.ToString(), verifiedAt, verifiedAt is not null, current is null ? null : View(current), checklist, cases.Where(x => x != current).Select(View).ToArray(), submitted.OrderByDescending(x => x.UploadedAt).ToArray(), tenant.TaxId);
    }

    protected void History(LegalVerificationCase item, AssociationVerificationStatus? from, AssociationVerificationStatus to, string? reason, DateTimeOffset now) => writer.AddHistory(new AssociationVerificationHistory { HistoryId = Guid.NewGuid(), VerificationId = item.VerificationId, FromStatus = from, ToStatus = to, Reason = reason, ChangedByAccountId = account.AccountId, ChangedAt = now });
    /// <summary>In-app notice: "SA" when the association submits, "AA" when the platform decides or asks for documents.</summary>
    protected void Notice(LegalVerificationCase item, string side, DateTimeOffset now) => writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), NoticeEvent, "LegalVerificationCase", item.VerificationId, 1, JsonSerializer.Serialize(new { tenantId = item.TenantId, verificationId = item.VerificationId, status = item.Status.ToString(), kind = item.Kind.ToString(), side }), now));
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
