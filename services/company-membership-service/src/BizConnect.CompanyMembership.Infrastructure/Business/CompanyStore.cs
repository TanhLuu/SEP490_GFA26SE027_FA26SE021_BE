using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

/// <summary>Data access for company-membership. With per-association schemas (Isolated storage) it also resolves which
/// association a request touches when the route names none (company-wide business routes, service work):
/// a lookup by key finds the owning schema and keeps it for the rest of the request, lists span every READY schema,
/// and writes always run in the owner's schema. Once a request belongs to an association it stays there (other
/// associations' rows are not visible to it), and new rows for a different association are refused.</summary>
public sealed class CompanyStore(CompanyMembershipDbContext db, TenantFanOut? fanOut = null) : ICompanyStore
{
    private Guid? _owner;

    private static bool Association(Type type) => !CompanyMembershipDbContext.SharedEntities.Contains(type);
    private static bool Association<T>() => Association(typeof(T));
    /// <summary>Isolated storage and no association scope yet: association tables are unreachable until one is chosen.</summary>
    private bool Unscoped => fanOut is { Isolated: true } && TenantData.Current.TenantId is null;

    private void Own(Guid tenant)
    {
        if (_owner is { } owner && owner != tenant) throw new InvalidOperationException("A request cannot span associations.");
        _owner = tenant;
    }

    private async Task<T> InOwner<T>(Func<Task<T>> operation)
    {
        if (!Unscoped || _owner is not { } owner) return await operation();
        using (TenantData.ForTenant(owner)) return await operation();
    }

    private async Task<T> InTenant<T>(Guid tenant, Func<Task<T>> operation)
    {
        if (!Unscoped) return await operation();
        Own(tenant);
        using (TenantData.ForTenant(tenant)) return await operation();
    }

    private Task<IReadOnlyList<Guid>> TenantsAsync(CancellationToken ct) =>
        (fanOut ?? throw new InvalidOperationException("Association storage is not configured.")).ReadyTenantsAsync(ct);

    // PostgreSQL orders uuid by its canonical bytes, which is the ordinal order of the canonical text.
    private static string Key(Guid value) => value.ToString("D");

    public async Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct) => await InTenant(tenant, async () =>
        (IReadOnlyList<KnowledgeDocumentView>)await db.AssociationKnowledgeDocuments.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => new KnowledgeDocumentView(x.DocumentId, x.TenantId, x.Title, x.OriginalFileName,
                x.DetectedFileType, x.CharacterCount, x.PageCount, x.SourceVersion, x.Status, x.FailureCode,
                x.UploadedBy, x.CreatedAt, x.UpdatedAt, x.Version, x.OriginalFileContent != null)).ToArrayAsync(ct));
    public async Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        if (!Association<T>() || !Unscoped || _owner is not null) return await InOwner(() => db.Set<T>().LongCountAsync(predicate, ct));
        long total = 0;
        foreach (var tenant in await TenantsAsync(ct))
            using (TenantData.ForTenant(tenant)) total += await db.Set<T>().LongCountAsync(predicate, ct);
        return total;
    }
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
    public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => InTenant(tenantId, async () =>
    {
        var row = await db.Memberships.FromSqlInterpolated($"SELECT * FROM \"Membership\" WHERE membership_id = {id} AND tenant_id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(ct);
        // Provisioning may have read the row before the HTTP call in this same request scope.
        // Refresh tracked values under the row lock rather than using stale identity-map data.
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    });
    public async Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct)
    {
        if (!await LocateAsync<MembershipPackageSubscription>(x => x.SubscriptionId == id, ct)) return null;
        return await InOwner(async () =>
        {
            var row = await db.MembershipPackageSubscriptions.FromSqlInterpolated($"SELECT * FROM \"MembershipPackageSubscription\" WHERE subscription_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (row is not null) await db.Entry(row).ReloadAsync(ct);
            return row;
        });
    }
    public async Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
    {
        if (tenantId is { } scoped) return await InTenant(scoped, () => LockInvitationCoreAsync(id, tenantId, companyId, ct));
        if (!await LocateAsync<MembershipInvitation>(x => x.InvitationId == id, ct)) return null;
        return await InOwner(() => LockInvitationCoreAsync(id, tenantId, companyId, ct));
    }
    private Task<MembershipInvitation?> LockInvitationCoreAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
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
        if (tenantId is { } scoped) return await InTenant(scoped, () => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct));
        if (!Unscoped || _owner is not null) return await InOwner(() => InvitationsCoreAsync(tenantId, companyId, status, page, pageSize, now, ct));
        // One company's invitations from every association, merged in the listing order before paging.
        var items = new List<MembershipInvitation>();
        var total = 0;
        foreach (var tenant in await TenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
            {
                var part = await InvitationsCoreAsync(tenantId, companyId, status, 1, page * pageSize, now, ct);
                items.AddRange(part.Items);
                total += part.Total;
            }
        return new(items.OrderByDescending(x => x.CreatedAt).ThenBy(x => Key(x.InvitationId), StringComparer.Ordinal)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize, total);
    }
    private async Task<MembershipPage<MembershipInvitation>> InvitationsCoreAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status,
        int page, int pageSize, DateTimeOffset now, CancellationToken ct)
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
    /// <summary>Finds the association schema holding a matching row and keeps it as this request's owner.</summary>
    private async Task<bool> LocateAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        if (!Unscoped || _owner is not null) return true;
        foreach (var tenant in await TenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
                if (await db.Set<T>().AnyAsync(predicate, ct)) { Own(tenant); return true; }
        return false;
    }

    public async Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        if (Association<T>() && !await LocateAsync(predicate, ct)) return null;
        return await InOwner(() => db.Set<T>().SingleOrDefaultAsync(predicate, ct));
    }
    public async Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        if (!Association<T>() || !Unscoped || _owner is not null)
            return await InOwner(async () => (IReadOnlyList<T>)await db.Set<T>().AsNoTracking().Where(predicate).ToArrayAsync(ct));
        var rows = new List<T>();
        foreach (var tenant in await TenantsAsync(ct))
            using (TenantData.ForTenant(tenant)) rows.AddRange(await db.Set<T>().AsNoTracking().Where(predicate).ToArrayAsync(ct));
        return rows;
    }
    public async Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
    {
        Rules.Page(page, size);
        if (!Association<T>() || !Unscoped || _owner is not null) return await InOwner(async () =>
        {
            var query = db.Set<T>().AsNoTracking().Where(predicate);
            return new MembershipPage<T>(await query.OrderBy(order).Skip((page - 1) * size).Take(size).ToArrayAsync(ct), page, size, await query.CountAsync(ct));
        });
        // The first page * size rows of every association contain the requested page of the merged order.
        var key = order.Compile();
        var rows = new List<T>();
        var total = 0;
        foreach (var tenant in await TenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
            {
                var query = db.Set<T>().AsNoTracking().Where(predicate);
                rows.AddRange(await query.OrderBy(order).Take(page * size).ToArrayAsync(ct));
                total += await query.CountAsync(ct);
            }
        return new(rows.OrderBy(x => Key(key(x)), StringComparer.Ordinal).Skip((page - 1) * size).Take(size).ToArray(), page, size, total);
    }
    public void Add<T>(T entity) where T : class => db.Add(entity);
    public void Remove<T>(T entity) where T : class => db.Remove(entity);
    public void Touch(IVersionedEntity entity) => db.Entry(entity).Property(nameof(IVersionedEntity.Version)).IsModified = true;
    public async Task SaveAsync(CancellationToken ct)
    {
        ResolveWriteOwner();
        await InOwner(() => db.SaveChangesAsync(ct));
    }

    /// <summary>Pending association writes run in their association's schema: the one already resolved, or the tenant of
    /// the new rows. Writes that would land in two associations are refused rather than split.</summary>
    private void ResolveWriteOwner()
    {
        if (!Unscoped) return;
        var pending = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            && Association(e.Metadata.ClrType)).ToArray();
        if (pending.Length == 0) return;
        foreach (var entry in pending.Where(e => e.State == EntityState.Added))
            if (entry.Metadata.FindProperty("TenantId") is not null && entry.Property("TenantId").CurrentValue is Guid tenant && tenant != Guid.Empty)
                Own(tenant);
        if (_owner is null) throw new InvalidOperationException("Association writes require a resolved association.");
    }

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
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == CompanyVerificationCaseConfiguration.OpenCaseIndex => new(409, "VERIFICATION_CASE_ALREADY_OPEN"),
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
        {
            var taxIndex = CompanyPersonalData.Index(search.Trim());
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId &&
                (EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        }
        var total = await query.CountAsync(ct);
        var items = await (from registration in query
                           join company in db.Companies.AsNoTracking() on registration.CompanyId equals company.CompanyId
                           orderby registration.CreatedAt descending, registration.RegistrationId
                           select new RegistrationItem(registration.RegistrationId, registration.CompanyId, company.LegalName,
                               company.DisplayName, registration.Status, registration.SubmittedAt, registration.CreatedAt))
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items, page, pageSize, total);
    }
    public Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct)
    {
        var index = CompanyPersonalData.Index(taxId);
        return db.Companies.AnyAsync(c => EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == index
            && (exceptCompanyId == null || c.CompanyId != exceptCompanyId), ct);
    }

    public async Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue,
        string? search, DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false)
    {
        Rules.Require(kind is null || Enum.IsDefined(kind.Value), 400, "INVALID_KIND");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var open = CompanyVerificationRules.Open;
        var query = from item in db.CompanyVerificationCases.AsNoTracking()
                    join company in db.Companies.AsNoTracking() on item.CompanyId equals company.CompanyId
                    select new { item, company };
        if (kind is not null) query = query.Where(x => x.item.Kind == kind);
        if (companyId is not null) query = query.Where(x => x.item.CompanyId == companyId);
        // Without a status the queue shows open cases; one company's view shows its whole case history.
        if (status is not null) query = query.Where(x => x.item.Status == status);
        else if (companyId is null) query = query.Where(x => open.Contains(x.item.Status));
        if (overdue) query = query.Where(x => x.item.Status == VerificationCaseStatus.AWAITING_OWNER && x.item.DueAt != null && x.item.DueAt <= now);
        if (review)
        {
            var awaitingReview = CompanyVerificationRules.AwaitingReview;
            query = query.Where(x => awaitingReview.Contains(x.item.Status));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Tax ids are encrypted: an exact 10-digit search uses the blind index, names use a case-insensitive match.
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var index = CompanyPersonalData.Index(search);
            query = query.Where(x => EF.Functions.ILike(x.company.DisplayName, pattern, "\\") || EF.Functions.ILike(x.company.LegalName, pattern, "\\")
                || EF.Property<string>(x.company, CompanyPersonalData.TaxIdIndex) == index);
        }
        var total = await query.CountAsync(ct);
        // Cases waiting for a decision come first (oldest submission first), then the rest by latest activity.
        var rows = await query
            .OrderBy(x => x.item.Status == VerificationCaseStatus.SUBMITTED || x.item.Status == VerificationCaseStatus.UNDER_REVIEW ? 0 : 1)
            .ThenBy(x => x.item.Status == VerificationCaseStatus.SUBMITTED || x.item.Status == VerificationCaseStatus.UNDER_REVIEW ? x.item.SubmittedAt : null)
            .ThenByDescending(x => x.item.UpdatedAt).ThenBy(x => x.item.CaseId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new { x.item, x.company.DisplayName, x.company.LegalName }).ToArrayAsync(ct);
        return new(rows.Select(x => new VerificationCaseItem(x.item.CaseId, x.item.CompanyId, x.DisplayName, x.LegalName, x.item.Kind, x.item.Status,
            x.item.Severity, x.item.DueAt, CompanyVerificationRules.Overdue(x.item, now), x.item.SubmittedAt, x.item.CreatedAt, x.item.UpdatedAt,
            CompanyVerificationRules.ProposedFields(x.item))).ToArray(), page, pageSize, total);
    }

    public async Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        Rules.Require(status is null || (Enum.IsDefined(status.Value) && status != CompanyStatus.PENDING_VERIFICATION), 400, "INVALID_STATUS");
        var query = db.Companies.AsNoTracking().Where(x => x.VerifiedAt != null);
        if (status is not null) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var taxIndex = CompanyPersonalData.Index(search.Trim());
            query = query.Where(c => EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || EF.Functions.ILike(c.LegalName, pattern, "\\")
                || EF.Functions.ILike(c.DisplayName, pattern, "\\"));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.VerifiedAt).ThenBy(x => x.CompanyId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new AdminCompanyItem(c.CompanyId, c.TaxId, c.LegalName, c.DisplayName, c.Status, c.VerifiedAt, c.CreatedAt, 0))
            .ToArrayAsync(ct);
        // Active memberships live with each association; count them where they are.
        var ids = items.Select(x => x.CompanyId).ToArray();
        var counts = new Dictionary<Guid, int>();
        async Task CountActiveAsync()
        {
            foreach (var row in await db.Memberships.AsNoTracking().Where(m => ids.Contains(m.CompanyId) && m.Status == MembershipStatus.ACTIVE)
                         .GroupBy(m => m.CompanyId).Select(g => new { g.Key, Count = g.Count() }).ToArrayAsync(ct))
                counts[row.Key] = counts.GetValueOrDefault(row.Key) + row.Count;
        }
        if (Unscoped)
            foreach (var tenant in await TenantsAsync(ct))
                using (TenantData.ForTenant(tenant)) await CountActiveAsync();
        else await CountActiveAsync();
        return new(items.Select(x => x with { ActiveMemberships = counts.GetValueOrDefault(x.CompanyId) }).ToArray(), page, pageSize, total);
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
    public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) =>
        InTenant(tenantId, () => PackagesCoreAsync(tenantId, status, page, pageSize, ct));
    private async Task<MembershipPage<MembershipPackage>> PackagesCoreAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status is not null) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        return new(await query.OrderBy(x => x.Code).ThenBy(x => x.PackageId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
    public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
        InTenant(tenantId, () => ApplicationsCoreAsync(tenantId, status, search, page, pageSize, ct));
    private async Task<MembershipPage<MembershipApplication>> ApplicationsCoreAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MembershipApplications.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (status is not null) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var taxIndex = CompanyPersonalData.Index(search.Trim());
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == x.CompanyId &&
                (EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || c.LegalName.Contains(search) || c.DisplayName.Contains(search))));
        }
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct), page, pageSize, total);
    }
}
