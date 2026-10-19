using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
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
        string displayName,
        string? shortName,
        string? description,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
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
        profile.Update(
            displayName,
            shortName,
            description,
            contactEmail,
            contactPhone,
            addressText,
            updatedAt);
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
        DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginWriteAsync(tenantId, cancellationToken);
        var tenant = await GetTenantAsync(tenantId, tracking: true, requireActive: true, cancellationToken);
        var branding = tenant.Branding;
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

        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return branding;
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
