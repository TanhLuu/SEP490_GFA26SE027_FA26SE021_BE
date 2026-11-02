using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;
using BizConnect.Storage;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

/// <summary>Legal standing of associations; read by plan purchase, payment activity, activation and the public badge.</summary>
public static class AssociationLegalRules
{
    public static Task<bool> ApprovedAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) =>
        db.AssociationVerifications.AnyAsync(x => x.TenantId == tenantId && x.Status == APPROVED, ct);

    public static async Task<DateTimeOffset?> VerifiedAtAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) =>
        await db.AssociationVerifications.Where(x => x.TenantId == tenantId && x.Status == APPROVED)
            .MaxAsync(x => (DateTimeOffset?)x.DecidedAt, ct);
}

/// <summary>
/// The association uploads the document types the Super Admin shows to associations, then submits; the Super Admin approves,
/// rejects or asks for more. A plan can be bought only after an INITIAL dossier is approved. Every write locks the association
/// row, so status, files and the suspension they may cause are committed together.
/// </summary>
public sealed class AssociationVerificationService(PlatformTenantDbContext db, ICurrentAccount account, ITenantAccessAuthorizer access,
    TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog)
{
    public const string StorageKind = "tenant-legal";
    public const string NoticeEvent = "platform.association.verification.v1";
    public const int MaximumDocuments = 20, MaximumFileBytes = 5 * 1024 * 1024;
    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    // ---------- Who may act ----------

    /// <summary>The assigned administrator of an association still being set up (no association authority yet).</summary>
    public async Task<Guid> OnboardingTenantAsync(Guid registrationId, CancellationToken ct)
    {
        if (!account.IsAuthenticated || account.IsSuperAdmin || account.AccountId is not { } actor)
            throw new ForbiddenException("The assigned association administrator is required.");
        var registration = await db.AssociationRegistrations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.AssociationRegistrationId == registrationId, ct);
        if (registration is null || registration.SubmittedByAccountId != actor) throw new NotFoundException("Association was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenantId)
            throw new ConflictException("The association has not been created yet.", "ASSOCIATION_NOT_ESTABLISHED");
        return tenantId;
    }

    /// <summary>An association operator; a suspended association can still read and supplement its dossier.</summary>
    public void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin) throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
    }

    // ---------- Association ----------

    public async Task<AssociationLegalView> GetAsync(Guid tenantId, CancellationToken ct)
    {
        var types = await catalog.ListAsync(ct);
        return await ViewAsync(tenantId, types, ct);
    }

    public async Task<AssociationLegalView> UploadAsync(Guid tenantId, long? version, string documentType, string fileName, string mediaType,
        byte[] content, CancellationToken ct)
    {
        ValidateFile(fileName, mediaType, content);
        var types = await catalog.ListAsync(ct);
        var type = types.SingleOrDefault(x => x.Code == documentType)
            ?? throw new ConflictException("This document type is not accepted for associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        var document = new AssociationVerificationDocument
        {
            DocumentId = Guid.NewGuid(),
            DocumentTypeCode = type.Code,
            DocumentTypeName = type.Name,
            FileName = Path.GetFileName(fileName.Replace('\\', '/')),
            ContentType = mediaType,
            UploadedByAccountId = Actor
        };
        StoredPrivateFile? stored = null;
        try
        {
            await WriteAsync(tenantId, async (tenant, now) =>
            {
                var current = await OpenAsync(tenantId, ct);
                if (current is null)
                {
                    // Nothing open: an association that never had an approved dossier starts (or restarts) its initial one.
                    if (version is not (null or 0)) throw Stale();
                    if (await AssociationLegalRules.ApprovedAsync(db, tenantId, ct))
                        throw new ConflictException("No dossier is open; use a change request to update approved documents.",
                            "LEGAL_VERIFICATION_NOT_OPEN");
                    if (tenant.Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
                        throw new ConflictException("A closed association cannot submit documents.", "TENANT_NOT_OPERATIONAL");
                    current = new AssociationVerification
                    {
                        VerificationId = Guid.NewGuid(),
                        TenantId = tenantId,
                        Kind = AssociationVerificationKind.INITIAL,
                        Status = DRAFT,
                        CreatedAt = now,
                        UpdatedAt = now,
                        Version = 1
                    };
                    db.AssociationVerifications.Add(current);
                    History(current, null, DRAFT, null, now);
                }
                else
                {
                    if (current.Version != version) throw Stale();
                    if (!current.IsEditable) throw Rule("LEGAL_VERIFICATION_NOT_EDITABLE");
                    Touch(current, now);
                }
                if (current.Kind == AssociationVerificationKind.REVERIFICATION && !current.RequestedDocumentTypes.Contains(type.Code))
                    throw Rule("DOCUMENT_TYPE_NOT_REQUESTED");
                if (await db.AssociationVerificationDocuments.CountAsync(x => x.VerificationId == current.VerificationId, ct) >= MaximumDocuments)
                    throw Rule("LEGAL_DOCUMENT_LIMIT_REACHED");
                document.VerificationId = current.VerificationId;
                document.Required = type.Required || current.Kind == AssociationVerificationKind.REVERIFICATION;
                document.UploadedAt = now;
                stored = await storage.PutAsync(StorageKind, current.VerificationId, document.DocumentId, content, ct);
                document.ObjectKey = stored.ObjectKey; document.ChecksumSha256 = stored.ChecksumSha256; document.Size = stored.Size;
                db.AssociationVerificationDocuments.Add(document);
            }, ct);
        }
        catch when (stored is not null)
        {
            // The row was not committed: remove the orphaned binary (best effort; the write error is what the caller sees).
            try { await storage.DeleteAsync(StorageKind, document.VerificationId, stored.ObjectKey, CancellationToken.None); } catch { }
            throw;
        }
        return await ViewAsync(tenantId, types, ct);
    }

    public async Task<AssociationLegalView> DeleteDocumentAsync(Guid tenantId, Guid documentId, long version, CancellationToken ct)
    {
        AssociationVerificationDocument? removed = null;
        await WriteAsync(tenantId, async (_, now) =>
        {
            var current = await OpenAsync(tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            if (current.Version != version) throw Stale();
            if (!current.IsEditable) throw Rule("LEGAL_VERIFICATION_NOT_EDITABLE");
            var document = await db.AssociationVerificationDocuments.SingleOrDefaultAsync(x => x.DocumentId == documentId
                && x.VerificationId == current.VerificationId, ct) ?? throw new NotFoundException("Document was not found.");
            // Files the platform has already reviewed stay with the dossier.
            if (current.SubmittedAt is { } submitted && document.UploadedAt <= submitted) throw Rule("LEGAL_DOCUMENT_ALREADY_SUBMITTED");
            db.AssociationVerificationDocuments.Remove(document);
            removed = document;
            Touch(current, now);
        }, ct);
        if (removed is not null)
            try { await storage.DeleteAsync(StorageKind, removed.VerificationId, removed.ObjectKey, ct); } catch { }
        return await GetAsync(tenantId, ct);
    }

    public async Task<AssociationLegalView> SubmitAsync(Guid tenantId, long version, CancellationToken ct)
    {
        var types = await catalog.ListAsync(ct);
        await WriteAsync(tenantId, async (_, now) =>
        {
            var current = await OpenAsync(tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            if (current.Version != version) throw Stale();
            if (!current.IsEditable) throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            var documents = await db.AssociationVerificationDocuments.AsNoTracking()
                .Where(x => x.VerificationId == current.VerificationId).ToArrayAsync(ct);
            if (documents.Length == 0) throw Rule("LEGAL_DOCUMENTS_REQUIRED");
            var present = documents.Select(x => x.DocumentTypeCode).ToHashSet(StringComparer.Ordinal);
            // An initial dossier needs every type the catalog requires now; a reverification needs what was asked for,
            // sent after the request (or after the last "more information" message).
            var since = current.Status == NEED_MORE_INFO
                ? await db.AssociationVerificationHistory.AsNoTracking()
                    .Where(x => x.VerificationId == current.VerificationId && x.ToStatus == NEED_MORE_INFO)
                    .MaxAsync(x => (DateTimeOffset?)x.ChangedAt, ct) ?? current.CreatedAt
                : current.CreatedAt;
            var missing = current.Kind == AssociationVerificationKind.INITIAL
                ? types.Where(x => x.Required && !present.Contains(x.Code)).Select(x => x.Code).ToArray()
                : current.RequestedDocumentTypes.Where(code => !documents.Any(d => d.DocumentTypeCode == code && d.UploadedAt >= since)).ToArray();
            if (missing.Length > 0)
                throw new ConflictException("Required documents are missing: " + string.Join(", ", missing), "LEGAL_DOCUMENTS_REQUIRED");
            var from = current.Status;
            current.Status = SUBMITTED;
            current.SubmittedAt = now;
            Touch(current, now);
            History(current, from, SUBMITTED, null, now);
            Notice(current, "SA", now);
        }, ct);
        return await ViewAsync(tenantId, types, ct);
    }

    public async Task<AssociationVerificationFile> ReadDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        var document = await (from d in db.AssociationVerificationDocuments.AsNoTracking()
                              join v in db.AssociationVerifications.AsNoTracking() on d.VerificationId equals v.VerificationId
                              where d.DocumentId == documentId && v.TenantId == tenantId
                              select d).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Document was not found.");
        return new(document.FileName, document.ContentType,
            await storage.ReadAsync(StorageKind, document.VerificationId, document.ObjectKey, document.ChecksumSha256, document.Size, ct));
    }

    // ---------- Platform (Super Admin) ----------

    public async Task<IReadOnlyList<AssociationVerificationQueueItem>> QueueAsync(string? status, CancellationToken ct)
    {
        Platform();
        AssociationVerificationStatus[] filter;
        if (status is null) filter = [SUBMITTED];
        else if (status == "OPEN") filter = [DRAFT, SUBMITTED, NEED_MORE_INFO];
        else if (Enum.TryParse<AssociationVerificationStatus>(status, out var parsed) && Enum.IsDefined(parsed) && status == parsed.ToString())
            filter = [parsed];
        else throw new ApplicationValidationException("Unknown status.", "INVALID_STATUS");
        var now = clock.GetUtcNow();
        var rows = await (from v in db.AssociationVerifications.AsNoTracking()
                          join t in db.Tenants.AsNoTracking() on v.TenantId equals t.TenantId
                          where filter.Contains(v.Status)
                          orderby v.SubmittedAt ?? v.UpdatedAt
                          select new { v, t.LegalName, t.Status }).Take(200).ToArrayAsync(ct);
        var ids = rows.Select(x => x.v.VerificationId).ToArray();
        var counts = await db.AssociationVerificationDocuments.AsNoTracking().Where(x => ids.Contains(x.VerificationId))
            .GroupBy(x => x.VerificationId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return rows.Select(x => new AssociationVerificationQueueItem(x.v.VerificationId, x.v.TenantId, x.LegalName, x.Status.ToString(),
            x.v.Kind, x.v.Status, x.v.SubmittedAt, x.v.DueAt, x.v.IsOverdue(now), counts.GetValueOrDefault(x.v.VerificationId),
            x.v.UpdatedAt)).ToArray();
    }

    public async Task<AssociationLegalView> AdminGetAsync(Guid tenantId, CancellationToken ct)
    {
        Platform();
        return await GetAsync(tenantId, ct);
    }

    public async Task<AssociationVerificationFile> AdminReadDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct)
    {
        Platform();
        return await ReadDocumentAsync(tenantId, documentId, ct);
    }

    public Task<AssociationLegalView> ApproveAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        DecideAsync(verificationId, input, (current, tenant, now) =>
        {
            if (current.Status != SUBMITTED) throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = APPROVED;
            current.DecisionReason = Clean(input.Reason);
            current.DecidedAt = now;
            Restore(current, tenant, "Hồ sơ pháp lý bổ sung đã được duyệt.", now);
        }, ct);

    public Task<AssociationLegalView> RejectAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        DecideAsync(verificationId, input, (current, _, now) =>
        {
            if (current.Status != SUBMITTED) throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = REJECTED;
            current.DecisionReason = Required(input.Reason);
            current.DecidedAt = now;
        }, ct);

    public Task<AssociationLegalView> RequestMoreInfoAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        DecideAsync(verificationId, input, (current, _, _) =>
        {
            if (current.Status != SUBMITTED) throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = NEED_MORE_INFO;
            current.DecisionReason = Required(input.Reason);
        }, ct);

    /// <summary>Withdraws a reverification; restores the association when this request had suspended it.</summary>
    public Task<AssociationLegalView> CancelAsync(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) =>
        DecideAsync(verificationId, input, (current, tenant, now) =>
        {
            if (current.Kind != AssociationVerificationKind.REVERIFICATION || !current.IsOpen) throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = CANCELLED;
            current.DecisionReason = Required(input.Reason);
            current.DecidedAt = now;
            Restore(current, tenant, "Quản trị nền tảng đã hủy yêu cầu xác minh lại hồ sơ pháp lý.", now);
        }, ct);

    /// <summary>Suspends an association whose reverification (severity SUSPEND) is overdue; approval restores it.</summary>
    public Task<AssociationLegalView> SuspendOverdueAsync(Guid verificationId, AssociationVerificationVersion input, CancellationToken ct) =>
        DecideAsync(verificationId, new AssociationVerificationDecision { Version = input.Version }, (current, tenant, now) =>
        {
            if (current.Kind != AssociationVerificationKind.REVERIFICATION || current.Severity != AssociationVerificationSeverity.SUSPEND
                || !current.IsOverdue(now) || current.SuspendedByCase)
                throw Rule("LEGAL_VERIFICATION_NOT_OVERDUE");
            if (tenant.Status != TenantStatus.ACTIVE) throw Rule("TENANT_NOT_ACTIVE");
            const string reason = "Quá hạn bổ sung hồ sơ pháp lý theo yêu cầu của quản trị nền tảng.";
            tenant.Suspend(Actor, reason, now);
            StatusNotice(tenant, reason, now);
            current.SuspendedByCase = true;
        }, ct, notify: false);

    public async Task<AssociationLegalView> OpenReverificationAsync(Guid tenantId, AssociationReverificationRequest input, CancellationToken ct)
    {
        Platform();
        var codes = input.DocumentTypes;
        if (codes is not { Length: >= 1 and <= 10 } || codes.Distinct(StringComparer.Ordinal).Count() != codes.Length)
            throw new ApplicationValidationException("Choose 1 to 10 different document types.", "LEGAL_DOCUMENT_TYPES_INVALID");
        if (input.DueDays is < 1 or > 90) throw new ApplicationValidationException("The deadline must be 1 to 90 days.", "LEGAL_DUE_DAYS_INVALID");
        if (!Enum.IsDefined(input.Severity)) throw new ApplicationValidationException("Unknown severity.", "INVALID_SEVERITY");
        var reason = Text(input.Reason, 5, 1000, "LEGAL_REASON_REQUIRED");
        var types = await catalog.ListAsync(ct);
        if (codes.Any(code => types.All(t => t.Code != code)))
            throw new ConflictException("A requested document type is not shown to associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        await WriteAsync(tenantId, async (tenant, now) =>
        {
            if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED)) throw Rule("TENANT_NOT_ACTIVE");
            if (await OpenAsync(tenantId, ct) is not null) throw Rule("LEGAL_VERIFICATION_ALREADY_OPEN");
            var current = new AssociationVerification
            {
                VerificationId = Guid.NewGuid(),
                TenantId = tenantId,
                Kind = AssociationVerificationKind.REVERIFICATION,
                Status = DRAFT,
                RequestedDocumentTypes = codes,
                Reason = reason,
                DueAt = now.AddDays(input.DueDays),
                Severity = input.Severity,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1
            };
            db.AssociationVerifications.Add(current);
            History(current, null, DRAFT, reason, now);
            Notice(current, "AA", now);
        }, ct);
        return await ViewAsync(tenantId, types, ct);
    }

    // ---------- Public ----------

    public async Task<AssociationLegalBadge> BadgeAsync(Guid tenantId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var verifiedAt = await AssociationLegalRules.VerifiedAtAsync(db, tenantId, ct);
        var open = await OpenAsync(tenantId, ct, tracking: false);
        return new(tenantId, verifiedAt is not null, verifiedAt,
            open is { Kind: AssociationVerificationKind.REVERIFICATION } && open.IsOverdue(now));
    }

    // ---------- Shared ----------

    private async Task<AssociationLegalView> DecideAsync(Guid verificationId, AssociationVerificationDecision input,
        Action<AssociationVerification, Tenant, DateTimeOffset> decide, CancellationToken ct, bool notify = true)
    {
        Platform();
        var located = await db.AssociationVerifications.AsNoTracking().SingleOrDefaultAsync(x => x.VerificationId == verificationId, ct)
            ?? throw new NotFoundException("Legal dossier was not found.");
        await WriteAsync(located.TenantId, async (tenant, now) =>
        {
            var current = await db.AssociationVerifications.SingleAsync(x => x.VerificationId == verificationId, ct);
            if (current.Version != input.Version) throw Stale();
            var from = current.Status;
            decide(current, tenant, now);
            current.DecidedByAccountId = Actor;
            Touch(current, now);
            if (current.Status != from) History(current, from, current.Status, current.DecisionReason, now);
            if (notify) Notice(current, "AA", now);
        }, ct);
        return await GetAsync(located.TenantId, ct);
    }

    private async Task WriteAsync(Guid tenantId, Func<Tenant, DateTimeOffset, Task> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var tenant = await db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE")
            .Include(x => x.StatusHistory).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Association was not found.");
        await work(tenant, clock.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException("The legal dossier changed concurrently; reload before saving.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique
            && unique.ConstraintName == AssociationVerificationConfiguration.OpenIndex)
        {
            throw new ConflictException("The association already has an open legal dossier.", "LEGAL_VERIFICATION_ALREADY_OPEN");
        }
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    private Task<AssociationVerification?> OpenAsync(Guid tenantId, CancellationToken ct, bool tracking = true)
    {
        var source = tracking ? db.AssociationVerifications : db.AssociationVerifications.AsNoTracking();
        return source.SingleOrDefaultAsync(x => x.TenantId == tenantId && (x.Status == DRAFT || x.Status == SUBMITTED || x.Status == NEED_MORE_INFO), ct);
    }

    private async Task<AssociationLegalView> ViewAsync(Guid tenantId, IReadOnlyList<AssociationDocumentType> types, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new NotFoundException("Association was not found.");
        var now = clock.GetUtcNow();
        var cases = await db.AssociationVerifications.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAt).Take(20).ToArrayAsync(ct);
        var ids = cases.Select(x => x.VerificationId).ToArray();
        var documents = await db.AssociationVerificationDocuments.AsNoTracking().Where(x => ids.Contains(x.VerificationId))
            .OrderBy(x => x.UploadedAt).ToArrayAsync(ct);
        var history = await db.AssociationVerificationHistory.AsNoTracking().Where(x => ids.Contains(x.VerificationId))
            .OrderBy(x => x.ChangedAt).ToArrayAsync(ct);
        AssociationVerificationView View(AssociationVerification item) => new(item,
            documents.Where(d => d.VerificationId == item.VerificationId).Select(d => new AssociationVerificationDocumentView(d.DocumentId,
                d.VerificationId, d.DocumentTypeCode, d.DocumentTypeName, d.Required, d.FileName, d.ContentType, d.Size, d.UploadedAt,
                item.SubmittedAt is { } submitted && d.UploadedAt <= submitted)).ToArray(),
            history.Where(h => h.VerificationId == item.VerificationId)
                .Select(h => new AssociationVerificationHistoryView(h.FromStatus, h.ToStatus, h.Reason, h.ChangedAt)).ToArray(),
            item.IsOverdue(now));
        var open = cases.FirstOrDefault(x => x.IsOpen);
        var current = open ?? cases.FirstOrDefault();
        var openDocuments = open is null ? [] : documents.Where(d => d.VerificationId == open.VerificationId).ToArray();
        var checklist = (open?.Kind == AssociationVerificationKind.REVERIFICATION
                ? open.RequestedDocumentTypes.Select(code => types.FirstOrDefault(t => t.Code == code)
                    ?? new AssociationDocumentType(code, openDocuments.FirstOrDefault(d => d.DocumentTypeCode == code)?.DocumentTypeName ?? code, null, true))
                    .Select(t => t with { Required = true })
                : types)
            .Select(t => new AssociationDocumentChecklistItem(t.Code, t.Name, t.Description, t.Required,
                openDocuments.Any(d => d.DocumentTypeCode == t.Code))).ToArray();
        var verifiedAt = cases.Where(x => x.Status == APPROVED).Max(x => x.DecidedAt);
        // Everything the association has sent: dossier files, then evidence attached to its profile change requests.
        var submitted = cases.SelectMany(c => documents.Where(d => d.VerificationId == c.VerificationId)
                .Select(d => new AssociationSubmittedDocumentView(c.Kind.ToString(), c.VerificationId, c.Status.ToString(), d.DocumentId,
                    d.DocumentTypeCode, d.DocumentTypeName, d.FileName, d.ContentType, d.Size, d.UploadedAt))).ToList();
        var changes = await (from a in db.TenantChangeAttachments.AsNoTracking()
                             join r in db.TenantChangeRequests.AsNoTracking() on a.RequestId equals r.RequestId
                             where r.TenantId == tenantId
                             orderby a.CreatedAt descending
                             select new { a, r.Status }).Take(100).ToArrayAsync(ct);
        submitted.AddRange(changes.Select(x => new AssociationSubmittedDocumentView("CHANGE_REQUEST", x.a.RequestId, x.Status.ToString(),
            x.a.AttachmentId, x.a.DocumentTypeCode, x.a.DocumentTypeName, x.a.FileName, x.a.ContentType, x.a.Size, x.a.CreatedAt)));
        return new(tenantId, tenant.LegalName, tenant.Status.ToString(), verifiedAt, verifiedAt is not null,
            current is null ? null : View(current), checklist,
            cases.Where(x => x != current).Select(View).ToArray(),
            submitted.OrderByDescending(x => x.UploadedAt).ToArray());
    }

    private void History(AssociationVerification item, AssociationVerificationStatus? from, AssociationVerificationStatus to, string? reason,
        DateTimeOffset now) =>
        db.AssociationVerificationHistory.Add(new AssociationVerificationHistory
        {
            HistoryId = Guid.NewGuid(),
            VerificationId = item.VerificationId,
            FromStatus = from,
            ToStatus = to,
            Reason = reason,
            ChangedByAccountId = account.AccountId,
            ChangedAt = now
        });

    /// <summary>In-app notice: "SA" when the association submits, "AA" when the platform decides or asks for documents.</summary>
    private void Notice(AssociationVerification item, string side, DateTimeOffset now) =>
        db.OutboxMessages.Add(OutboxMessage.Create(Guid.NewGuid(), NoticeEvent, "AssociationVerification", item.VerificationId, 1,
            JsonSerializer.Serialize(new
            {
                tenantId = item.TenantId,
                verificationId = item.VerificationId,
                status = item.Status.ToString(),
                kind = item.Kind.ToString(),
                side
            }), now));

    private void StatusNotice(Tenant tenant, string reason, DateTimeOffset now) =>
        db.OutboxMessages.Add(OutboxMessage.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenant.TenantId, 1,
            JsonSerializer.Serialize(new { tenantId = tenant.TenantId, status = tenant.Status.ToString(), reason }), now));

    private void Restore(AssociationVerification dossier, Tenant tenant, string reason, DateTimeOffset now)
    {
        if (dossier.RestoreOwnedSuspension(tenant, Actor, reason, now)) StatusNotice(tenant, reason, now);
    }

    private static void Touch(AssociationVerification item, DateTimeOffset now) { item.UpdatedAt = now; item.Version++; }

    private static void ValidateFile(string name, string mediaType, byte[] content)
    {
        if (content.Length is < 12 or > MaximumFileBytes || string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl))
            throw new ApplicationValidationException("A document must be a file of at most 5 MB.", "LEGAL_DOCUMENT_INVALID");
        var valid = mediaType switch
        {
            "application/pdf" => content.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            "image/png" => content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => content[0] == 255 && content[1] == 216 && content[2] == 255,
            _ => false
        };
        if (!valid) throw new ApplicationValidationException("Only PDF, PNG and JPEG files are accepted.", "LEGAL_DOCUMENT_INVALID");
    }

    private static ConflictException Stale() => new("The legal dossier changed; reload before saving.", "CONCURRENCY_CONFLICT");
    private static ConflictException Rule(string code) => new(code, code);
    private static string Required(string? value) => Text(value, 5, 1000, "DECISION_REASON_REQUIRED");
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : Text(value, 1, 1000, "DECISION_REASON_INVALID");
    private static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        if (clean.Length < min || clean.Length > max || clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new ApplicationValidationException("Invalid text.", code);
        return clean;
    }
}
