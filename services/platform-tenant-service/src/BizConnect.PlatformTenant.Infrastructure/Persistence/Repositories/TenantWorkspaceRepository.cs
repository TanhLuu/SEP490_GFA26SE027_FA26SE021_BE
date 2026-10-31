using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantWorkspaceRepository(PlatformTenantDbContext dbContext, ITenantOperationalGate gate, TimeProvider clock)
    : ITenantWorkspaceRepository
{
    public async Task<TenantProfile?> GetProfileAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var tenant = await GetTenantAsync(tenantId, tracking: false, requireActive: false, cancellationToken);
        return tenant.Profile;
    }

    public async Task<TenantProfile> UpdateProfileAsync(
        Guid tenantId,
        string? description,
        Guid actorId,
        DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginWriteAsync(tenantId, cancellationToken);
        var tenant = await GetTenantAsync(tenantId, tracking: true, requireActive: true, cancellationToken);
        var profile = tenant.Profile
            ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
        if (expectedUpdatedAt is null || profile.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime())
            throw new ConflictException("Tenant profile changed; reload before saving.");
        // Identity and contact values change only through a platform-approved change request.
        var before = profile.Description;
        profile.UpdateDescription(description, updatedAt);
        Record(tenantId, "DESCRIPTION", before, profile.Description, actorId, updatedAt);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return profile;
    }

    public async Task<TenantBranding?> GetBrandingAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var tenant = await GetTenantAsync(tenantId, tracking: false, requireActive: false, cancellationToken);
        return tenant.Branding;
    }

    public async Task<TenantBranding> UpsertBrandingAsync(
        Guid tenantId,
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        Guid actorId,
        DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginWriteAsync(tenantId, cancellationToken);
        var tenant = await GetTenantAsync(tenantId, tracking: true, requireActive: true, cancellationToken);
        var branding = tenant.Branding;
        var before = (branding?.LogoObjectKey, branding?.FaviconObjectKey, branding?.PrimaryColor, branding?.SecondaryColor);
        // Legacy clients may still send keys (including null); only the image commands change them.
        logoObjectKey = before.Item1;
        faviconObjectKey = before.Item2;
        if (expectedUpdatedAt is null || (branding is null ? expectedUpdatedAt != DateTimeOffset.MinValue : branding.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime()))
            throw new ConflictException("Tenant branding changed; reload before saving.");
        if (branding is null)
        {
            branding = TenantBranding.Create(
                tenantId,
                logoObjectKey,
                faviconObjectKey,
                primaryColor,
                secondaryColor,
                updatedAt);
            dbContext.TenantBranding.Add(branding);
        }
        else
        {
            branding.Update(
                logoObjectKey,
                faviconObjectKey,
                primaryColor,
                secondaryColor,
                updatedAt);
        }

        // Branding is free to change but every change is recorded.
        Record(tenantId, "LOGO", before.Item1, branding.LogoObjectKey, actorId, updatedAt);
        Record(tenantId, "FAVICON", before.Item2, branding.FaviconObjectKey, actorId, updatedAt);
        Record(tenantId, "PRIMARY_COLOR", before.Item3, branding.PrimaryColor, actorId, updatedAt);
        Record(tenantId, "SECONDARY_COLOR", before.Item4, branding.SecondaryColor, actorId, updatedAt);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return branding;
    }

    public Task<TenantBranding?> GetPublicBrandingAsync(string subdomain, CancellationToken cancellationToken) =>
        dbContext.TenantBranding.AsNoTracking().Include(x => x.Tenant)
            .SingleOrDefaultAsync(x => x.Tenant.Subdomain == subdomain && x.Tenant.Status == TenantStatus.ACTIVE, cancellationToken);

    public async Task<(TenantBranding Branding, string? PreviousKey)> SetBrandingImageAsync(
        Guid tenantId, bool favicon, string? key, string? contentType, string? checksum, int? size,
        Guid actorId, DateTimeOffset now, DateTimeOffset? expectedUpdatedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await BeginWriteAsync(tenantId, cancellationToken);
        var tenant = await GetTenantAsync(tenantId, tracking: true, requireActive: true, cancellationToken);
        var branding = tenant.Branding;
        if (expectedUpdatedAt is null || (branding is null ? expectedUpdatedAt != DateTimeOffset.MinValue
            : branding.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime()))
            throw new ConflictException("Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu.", "BRANDING_VERSION_CONFLICT");
        if (branding is null)
        {
            branding = TenantBranding.Create(tenantId, null, null, null, null, now);
            dbContext.TenantBranding.Add(branding);
        }
        var previous = favicon ? branding.FaviconObjectKey : branding.LogoObjectKey;
        branding.SetImage(favicon, key, contentType, checksum, size, now);
        Record(tenantId, favicon ? "FAVICON" : "LOGO", previous, key, actorId, now);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (branding, previous);
    }

    private void Record(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue) return;
        dbContext.TenantProfileChanges.Add(new TenantProfileChange { ChangeId = Guid.NewGuid(), TenantId = tenantId, Field = field,
            OldValue = oldValue, NewValue = newValue, Source = TenantProfileChangeSource.TENANT_EDIT, ChangedByAccountId = actorId, ChangedAt = at });
    }

    private async Task<Tenant> GetTenantAsync(
        Guid tenantId,
        bool tracking,
        bool requireActive,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Tenants
            .Include(tenant => tenant.Profile)
            .Include(tenant => tenant.Branding)
            .AsSplitQuery();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        var tenant = await query.SingleOrDefaultAsync(
            item => item.TenantId == tenantId,
            cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        if (requireActive && tenant.Status != TenantStatus.ACTIVE)
        {
            throw new ConflictException(
                $"Tenant must be ACTIVE for workspace operations; current status is {tenant.Status}.");
        }

        return tenant;
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginWriteAsync(Guid id, CancellationToken ct)
    {
        var tx = await dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            if (dbContext.Database.IsNpgsql())
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT tenant_id FROM tenants WHERE tenant_id = {id} FOR UPDATE", ct);
            await gate.EnsureAsync(id, clock.GetUtcNow(), ct);
            return tx;
        }
        catch { await tx.DisposeAsync(); throw; }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DomainValidationException)
        {
            throw;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException("Tenant workspace data changed concurrently.", exception);
        }
        catch (DbUpdateException exception)
        {
            throw new ConflictException("Tenant workspace data conflicts with current data.", exception);
        }
    }
}
