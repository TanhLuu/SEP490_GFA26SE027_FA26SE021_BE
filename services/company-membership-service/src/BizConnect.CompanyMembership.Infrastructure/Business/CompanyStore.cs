using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class CompanyStore(CompanyMembershipDbContext db) : ICompanyStore
{
    public async Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct) =>
        await db.AssociationKnowledgeDocuments.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => new KnowledgeDocumentView(x.DocumentId, x.TenantId, x.Title, x.OriginalFileName,
                x.DetectedFileType, x.CharacterCount, x.PageCount, x.SourceVersion, x.Status, x.FailureCode,
                x.UploadedBy, x.CreatedAt, x.UpdatedAt, x.Version, x.OriginalFileContent != null)).ToArrayAsync(ct);
    public Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class =>
        db.Set<T>().LongCountAsync(predicate, ct);
    public async Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct)
    {
        // Database-scoped serialization, never a process-local lock. READ COMMITTED gives
        // duplicate consumers a fresh snapshot AFTER the first transaction commits.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var lockKey = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(key.ToByteArray());
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw new BusinessException(409, "CONCURRENCY_CONFLICT"); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres) { throw Map(postgres); }
        catch (PostgresException postgres) { throw Map(postgres); }
    }
    public async Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct)
    {
        var row = await db.Memberships.FromSqlInterpolated($"SELECT * FROM \"Membership\" WHERE membership_id = {id} AND tenant_id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(ct);
        // Provisioning may have read the row before the HTTP call in this same request scope.
        // Refresh tracked values under the row lock rather than using stale identity-map data.
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    }
    public async Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct)
    {
        var row = await db.MembershipPackageSubscriptions.FromSqlInterpolated($"SELECT * FROM \"MembershipPackageSubscription\" WHERE subscription_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    }
    public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
    {
        // Invitations have no version column. Lock the scoped row inside the existing transaction
        // for ALL mutations so accept/cancel/decline cannot overwrite each other's terminal states.
        var query = tenantId is { } tenant
            ? db.MembershipInvitations.FromSqlInterpolated($"SELECT * FROM \"MembershipInvitation\" WHERE invitation_id = {id} AND tenant_id = {tenant} FOR UPDATE")
            : companyId is { } company
                ? db.MembershipInvitations.FromSqlInterpolated($"SELECT * FROM \"MembershipInvitation\" WHERE invitation_id = {id} AND company_id = {company} FOR UPDATE")
                : throw new InvalidOperationException("Invitation mutation requires an authorized scope.");
        return query.SingleOrDefaultAsync(ct);
    }
    public async Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.MembershipInvitations.AsNoTracking().AsQueryable();
        if (tenantId is not null) query = query.Where(x => x.TenantId == tenantId);
        if (companyId is not null) query = query.Where(x => x.CompanyId == companyId);
        if (tenantId is null && companyId is null) throw new InvalidOperationException("Invitation listing requires an authorized scope.");
        if (status == MembershipInvitationStatus.EXPIRED)
            query = query.Where(x => x.Status == MembershipInvitationStatus.EXPIRED || x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt <= now);
        else if (status == MembershipInvitationStatus.PENDING)
            query = query.Where(x => x.Status == MembershipInvitationStatus.PENDING && (x.ExpiresAt == null || x.ExpiresAt > now));
        else if (status is not null) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.InvitationId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
    public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => db.Set<T>().SingleOrDefaultAsync(predicate, ct);
    public async Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => await db.Set<T>().AsNoTracking().Where(predicate).ToArrayAsync(ct);
    public async Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
    {
        Rules.Page(page, size);
        var query = db.Set<T>().AsNoTracking().Where(predicate);
        return new(await query.OrderBy(order).Skip((page - 1) * size).Take(size).ToArrayAsync(ct), page, size, await query.CountAsync(ct));
    }
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => db.Remove(entity);
    public void Touch(IVersionedEntity entity) => db.Entry(entity).Property(nameof(IVersionedEntity.Version)).IsModified = true;
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
    public async Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        // Repeatable read also keeps public projections in one visibility snapshot.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        try
        {
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw new BusinessException(409, "CONCURRENCY_CONFLICT"); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres)
        { throw Map(postgres); }
        // Npgsql's default execution strategy wraps transient serialization/deadlock failures.
        // Return a conflict; never automatically replay an approval/business transaction.
        catch (InvalidOperationException exception) when
            ((exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected }) ||
             (exception.InnerException is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected } }))
        { throw new BusinessException(409, "CONCURRENCY_CONFLICT"); }
        catch (PostgresException postgres) { throw Map(postgres); }
    }
    private static BusinessException Map(PostgresException error) => error.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == BusinessRegistrationConfiguration.ApplicantAccountIndex => new(409, "REGISTRATION_ALREADY_EXISTS"),
        PostgresErrorCodes.UniqueViolation => new(409, "UNIQUE_CONFLICT"),
        PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => new(409, "CONCURRENCY_CONFLICT"),
        PostgresErrorCodes.ForeignKeyViolation => new(409, "REFERENCE_CONFLICT"),
        PostgresErrorCodes.CheckViolation or PostgresErrorCodes.StringDataRightTruncation => new(400, "INVALID_REQUEST"),
        _ => new(503, "DATABASE_UNAVAILABLE")
    };
    public async Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var query = db.BusinessRegistrations.AsNoTracking().AsQueryable();
        if (status is not null) query = query.Where(x => x.Status == status);
        else query = query.Where(x => x.Status == BusinessRegistrationStatus.SUBMITTED
            || x.Status == BusinessRegistrationStatus.UNDER_REVIEW
            || x.Status == BusinessRegistrationStatus.NEED_MORE_INFO);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId &&
                (c.TaxId.Contains(search) || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        var total = await query.CountAsync(ct);
        var items = await (from registration in query
                           join company in db.Companies.AsNoTracking() on registration.CompanyId equals company.CompanyId
                           orderby registration.CreatedAt descending, registration.RegistrationId
                           select new RegistrationItem(registration.RegistrationId, registration.CompanyId, company.LegalName,
                               company.DisplayName, registration.Status, registration.SubmittedAt, registration.CreatedAt))
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }
    public async Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        Rules.Require(status is null || (Enum.IsDefined(status.Value) && status != CompanyStatus.PENDING_VERIFICATION), 400, "INVALID_STATUS");
        var query = db.Companies.AsNoTracking().Where(x => x.VerifiedAt != null);
        if (status is not null) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(c => EF.Functions.ILike(c.TaxId, pattern, "\\") || EF.Functions.ILike(c.LegalName, pattern, "\\")
                || EF.Functions.ILike(c.DisplayName, pattern, "\\"));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.VerifiedAt).ThenBy(x => x.CompanyId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new AdminCompanyItem(c.CompanyId, c.TaxId, c.LegalName, c.DisplayName, c.Status, c.VerifiedAt, c.CreatedAt,
                db.Memberships.Count(m => m.CompanyId == c.CompanyId && m.Status == MembershipStatus.ACTIVE)))
            .ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }
    public async Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct)
    {
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var query = from r in db.BusinessRegistrations.AsNoTracking()
                    join c in db.Companies.AsNoTracking() on r.CompanyId equals c.CompanyId
                    where r.ApplicantAccountId == applicantAccountId
                    select new { r, c };
        if (status is not null) query = query.Where(x => x.r.Status == status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.r.CreatedAt).ThenBy(x => x.r.RegistrationId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new MyRegistrationItem(x.r.RegistrationId, x.r.CompanyId, x.r.Status, x.c.TaxId, x.c.LegalName, x.c.DisplayName,
                x.r.DecisionReason, x.r.SubmittedAt, x.r.ReviewedAt, x.r.CreatedAt, x.r.UpdatedAt, x.r.Version)).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }
    public async Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Industries.AsNoTracking().Where(x => x.Status == ActiveStatus.ACTIVE);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.ToLower().Contains(search.ToLower()) || x.Code.ToLower().Contains(search.ToLower()));
        return await query.OrderBy(x => x.Code).ThenBy(x => x.IndustryId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
    }
    public async Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status is not null) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        return new(await query.OrderBy(x => x.Code).ThenBy(x => x.PackageId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
    public async Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MembershipApplications.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status is not null) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId &&
                (c.TaxId.Contains(search) || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
}
