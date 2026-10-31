using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantChangeRequestRepository(PlatformTenantDbContext db, ITenantOperationalGate gate, TimeProvider clock)
    : ITenantChangeRequestRepository
{
    public async Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct)
    {
        var query = db.TenantChangeRequests.AsNoTracking();
        if (tenantId is not null) query = query.Where(x => x.TenantId == tenantId);
        if (status is not null) query = query.Where(x => x.Status == status);
        return await query.OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.RequestId).Take(100).ToArrayAsync(ct);
    }

    public Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct) =>
        db.TenantChangeRequests.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId, ct);

    public async Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct) =>
        (await db.TenantChangeAttachments.AsNoTracking().Where(x => x.RequestId == request.RequestId).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.AttachmentId, x.FileName, x.ContentType, x.Size, x.CreatedAt, x.DocumentTypeCode, x.DocumentTypeName }).ToArrayAsync(ct))
        .Select(x => new TenantChangeAttachmentInfo(x.AttachmentId, x.FileName, x.ContentType, x.Size, x.CreatedAt,
            request.SubmittedAt is { } submitted && x.CreatedAt <= submitted, x.DocumentTypeCode, x.DocumentTypeName)).ToArray();

    public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct) =>
        db.TenantChangeAttachments.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId && x.AttachmentId == attachmentId, ct);

    public async Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct) =>
        await db.TenantProfileChanges.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.ChangedAt).ThenBy(x => x.ChangeId).Take(200).ToArrayAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) =>
        await db.TenantProfiles.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).ToDictionaryAsync(x => x.TenantId, x => x.DisplayName, ct);

    public async Task<TenantCurrentValues> CurrentAsync(Guid tenantId, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().Include(x => x.Profile).SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var profile = tenant.Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
        return new(tenant.LegalName, profile.DisplayName, profile.ShortName, profile.ContactEmail, profile.ContactPhone, profile.AddressText,
            tenant.Status.ToString());
    }

    public async Task<T> WriteAsync<T>(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<T>> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT tenant_id FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE", ct);
        if (requireOperational) await gate.EnsureAsync(tenantId, clock.GetUtcNow(), ct);
        var tenant = await db.Tenants.Include(x => x.Profile).SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var result = await work(new Unit(db, tenant, tenant.Profile ?? throw new NotFoundException("Tenant profile was not found.")));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DomainValidationException) { throw; }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException("The change request changed concurrently.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique
            && unique.ConstraintName == TenantChangeRequestConfiguration.OpenRequestIndex)
        {
            throw new ConflictException("The association already has an open change request.", "CHANGE_REQUEST_ALREADY_OPEN");
        }
        catch (DbUpdateException exception)
        {
            throw new ConflictException("The change request conflicts with current data.", exception);
        }
        await transaction.CommitAsync(ct);
        return result;
    }

    private sealed class Unit(PlatformTenantDbContext db, Tenant tenant, TenantProfile profile) : ITenantChangeUnit
    {
        public Tenant Tenant => tenant;
        public TenantProfile Profile => profile;
        public Task<TenantChangeRequest?> RequestAsync(Guid requestId) =>
            db.TenantChangeRequests.SingleOrDefaultAsync(x => x.RequestId == requestId);
        public Task<bool> HasOpenRequestAsync() => db.TenantChangeRequests.AnyAsync(x => x.TenantId == tenant.TenantId
            && (x.Status == TenantChangeRequestStatus.AWAITING_TENANT || x.Status == TenantChangeRequestStatus.SUBMITTED));
        public Task<int> AttachmentCountAsync(Guid requestId) => db.TenantChangeAttachments.CountAsync(x => x.RequestId == requestId);
        public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId) =>
            db.TenantChangeAttachments.SingleOrDefaultAsync(x => x.RequestId == requestId && x.AttachmentId == attachmentId);
        public void Add(object entity) => db.Add(entity);
        public void Remove(object entity) => db.Remove(entity);
    }
}
