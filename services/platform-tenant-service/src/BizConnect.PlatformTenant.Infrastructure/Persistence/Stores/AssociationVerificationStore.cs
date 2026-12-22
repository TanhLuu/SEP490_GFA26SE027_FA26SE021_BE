using Microsoft.EntityFrameworkCore;
using Npgsql;
using BizConnect.PlatformTenant.Application.Common;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;

using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class AssociationVerificationStore(PlatformTenantDbContext db) : IAssociationVerificationReader, IAssociationVerificationFiles, IAssociationVerificationWriter, IAssociationEnforcementTargets
{
    public Task<Guid[]> EnforceableTenantIdsAsync(CancellationToken ct) => db.Tenants.AsNoTracking().Where(x => x.Status == TenantStatus.ACTIVE || x.Status == TenantStatus.SUSPENDED).OrderBy(x => x.CreatedAt).Select(x => x.TenantId).ToArrayAsync(ct);
    public Task<AssociationRegistration?> RegistrationAsync(Guid id, CancellationToken ct) => db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(x => x.AssociationRegistrationId == id, ct);
    public Task<Tenant?> TenantAsync(Guid tenantId, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
    public Task<LegalVerificationCase?> CaseAsync(Guid id, bool tracking, CancellationToken ct) => (tracking ? db.AssociationVerifications : db.AssociationVerifications.AsNoTracking()).SingleOrDefaultAsync(x => x.VerificationId == id, ct);
    public Task<LegalVerificationCase?> OpenAsync(Guid tenantId, bool tracking, CancellationToken ct) => (tracking ? db.AssociationVerifications : db.AssociationVerifications.AsNoTracking()).SingleOrDefaultAsync(x => x.TenantId == tenantId && (x.Status == DRAFT || x.Status == SUBMITTED || x.Status == NEED_MORE_INFO), ct);
    public Task<LegalVerificationCase[]> CasesAsync(Guid tenantId, CancellationToken ct) => db.AssociationVerifications.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAt).Take(20).ToArrayAsync(ct);
    public Task<DateTimeOffset?> VerifiedAtAsync(Guid tenantId, CancellationToken ct) => AssociationLegalQueries.VerifiedAtAsync(db, tenantId, ct);
    public Task<bool> ApprovedAsync(Guid tenantId, CancellationToken ct) => db.AssociationVerifications.AnyAsync(x => x.TenantId == tenantId && x.Status == APPROVED, ct);
    public Task<LegalVerificationCase[]> ApprovedCasesAsync(Guid tenantId, CancellationToken ct) => db.AssociationVerifications.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == APPROVED).ToArrayAsync(ct);
    public Task<Guid[]> SelfSubmittedAsync(Guid[] cases, CancellationToken ct) => AssociationLegalQueries.SelfSubmitted(db).Where(x => cases.Contains(x.VerificationId)).Select(x => x.VerificationId).ToArrayAsync(ct);
    public Task<bool> AdministeredByAsync(Guid tenantId, Guid accountId, CancellationToken ct) => db.AssociationRegistrations.AnyAsync(x => x.ApprovedTenantId == tenantId && x.SubmittedByAccountId == accountId, ct);
    public Task<bool> TaxIdTakenAsync(string taxId, Guid exceptTenantId, CancellationToken ct)
    {
        var index = TenantConfiguration.Index(taxId);
        return db.Tenants.AnyAsync(x => EF.Property<string>(x, TenantConfiguration.TaxIdIndex) == index && x.TenantId != exceptTenantId, ct);
    }
    public Task<int> CountCurrentAsync(Guid verificationId, CancellationToken ct, string? documentType = null) =>
        db.AssociationVerificationDocuments.CountAsync(x => x.VerificationId == verificationId && x.RemovedAt == null &&
            (documentType == null || x.DocumentTypeCode == documentType), ct);
    public Task<AssociationVerificationDocument?> FindAsync(Guid documentId, Guid? verificationId, Guid? tenantId, bool tracking, CancellationToken ct)
    {
        var source = tracking ? db.AssociationVerificationDocuments : db.AssociationVerificationDocuments.AsNoTracking();
        return source.SingleOrDefaultAsync(d => d.DocumentId == documentId && (verificationId == null || d.VerificationId == verificationId) && (tenantId == null || db.AssociationVerifications.Any(v => v.VerificationId == d.VerificationId && v.TenantId == tenantId)), ct);
    }

    public Task<AssociationVerificationDocument[]> DocumentsAsync(Guid[] cases, CancellationToken ct, bool includeRemoved = false) => db.AssociationVerificationDocuments.AsNoTracking().Where(x => cases.Contains(x.VerificationId) && (includeRemoved || x.RemovedAt == null)).OrderBy(x => x.UploadedAt).ToArrayAsync(ct);
    public Task<AssociationVerificationHistory[]> HistoryAsync(Guid[] cases, CancellationToken ct) => db.AssociationVerificationHistory.AsNoTracking().Where(x => cases.Contains(x.VerificationId)).OrderBy(x => x.ChangedAt).ToArrayAsync(ct);
    public async Task<AssociationChangeFile[]> SubmittedChangesAsync(Guid tenantId, CancellationToken ct)
    {
        var changes = await (
            from a in db.TenantChangeAttachments.AsNoTracking()join r in db.TenantChangeRequests.AsNoTracking()on a.RequestId equals r.RequestId
            where r.TenantId == tenantId && r.SubmittedAt != null && a.CreatedAt <= r.SubmittedAt
            orderby a.CreatedAt descending
            select new
            {
                a,
                r.Status
            }

        ).Take(100).ToArrayAsync(ct);
        return changes.Select(x => new AssociationChangeFile(x.a, x.Status.ToString())).ToArray();
    }

    public async Task<(AssociationVerificationQueueRow[] Items, int Total)> QueueAsync(AssociationVerificationStatus[]? statuses, DateTimeOffset? dueBy, int page, int pageSize, CancellationToken ct, DateTimeOffset? submittedBefore = null)
    {
        var query = from v in db.AssociationVerifications.AsNoTracking()
                    join t in db.Tenants.AsNoTracking() on v.TenantId equals t.TenantId
                    select new { v, t.LegalName, t.Status };
        if (statuses is not null)
            query = query.Where(x => statuses.Contains(x.v.Status));
        if (dueBy is not null)
            query = query.Where(x => x.v.DueAt <= dueBy);
        // SubmittedAt is the latest submission, so a resubmission starts the wait again.
        if (submittedBefore is not null)
            query = query.Where(x => x.v.Status == AssociationVerificationStatus.SUBMITTED && x.v.SubmittedAt < submittedBefore);

        var self = AssociationLegalQueries.SelfSubmitted(db);
        var total = await query.CountAsync(ct);
        // Dossiers waiting for the platform come first, the longest wait on top; then the rest by latest activity.
        var ordered = query.OrderBy(x => x.v.Status == AssociationVerificationStatus.SUBMITTED ? 0 : 1)
            .ThenBy(x => x.v.Status == AssociationVerificationStatus.SUBMITTED ? x.v.SubmittedAt : null)
            .ThenByDescending(x => x.v.UpdatedAt);
        var items = await ordered.ThenBy(x => x.v.VerificationId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AssociationVerificationQueueRow(x.v, x.LegalName, x.Status,
                db.AssociationVerificationDocuments.Count(d => d.VerificationId == x.v.VerificationId && d.RemovedAt == null), self.Any(s => s.VerificationId == x.v.VerificationId)))
            .ToArrayAsync(ct);
        return (items, total);
    }

    public async Task InLockAsync(Guid tenantId, Func<Tenant?, Task> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var tenant = await db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE").Include(x => x.StatusHistory).SingleOrDefaultAsync(ct);
        await work(tenant);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException("The legal dossier changed concurrently; reload before saving.", exception);
        }
        catch (DbUpdateException exception)when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique && unique.ConstraintName == AssociationVerificationConfiguration.OpenIndex)
        {
            throw new ConflictException("The association already has an open legal dossier.", "LEGAL_VERIFICATION_ALREADY_OPEN");
        }

        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    public void AddCase(LegalVerificationCase item) => db.AssociationVerifications.Add(item);
    public Task FlushAsync(CancellationToken ct) => db.Database.CurrentTransaction is null
        ? throw new InvalidOperationException("A legal dossier lock is required before flushing.")
        : db.SaveChangesAsync(ct);
    public void AddDocument(AssociationVerificationDocument item) => db.AssociationVerificationDocuments.Add(item);
    public void RemoveDocument(AssociationVerificationDocument item) => db.AssociationVerificationDocuments.Remove(item);
    public void AddHistory(AssociationVerificationHistory item) => db.AssociationVerificationHistory.Add(item);
    public void AddOutbox(OutboxMessage item) => db.OutboxMessages.Add(item);
}
