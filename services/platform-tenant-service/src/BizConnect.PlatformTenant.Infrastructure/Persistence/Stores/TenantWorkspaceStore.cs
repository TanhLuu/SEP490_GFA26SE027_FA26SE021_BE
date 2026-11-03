
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class TenantWorkspaceStore(PlatformTenantDbContext dbContext) : ITenantWorkspaceStore
{
    public Task<Tenant?> ReadAsync(Guid id, bool tracking, CancellationToken ct)
    {
        var query = dbContext.Tenants.Include(t => t.Profile).Include(t => t.Branding).AsSplitQuery();
        if (!tracking)
            query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(t => t.TenantId == id, ct);
    }

    public Task<TenantBranding?> PublicBrandingAsync(string subdomain, CancellationToken ct) => dbContext.TenantBranding.AsNoTracking().Include(x => x.Tenant).SingleOrDefaultAsync(x => x.Tenant.Subdomain == subdomain && x.Tenant.Status == TenantStatus.ACTIVE, ct);
    public async Task<T> InLockAsync<T>(Guid id, Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);
        if (dbContext.Database.IsNpgsql())
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT tenant_id FROM tenants WHERE tenant_id = {id} FOR UPDATE", ct);
        var result = await work();
        await tx.CommitAsync(ct);
        return result;
    }

    public void Add(object entity) => dbContext.Add(entity);
    public async Task SaveAsync(CancellationToken cancellationToken)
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
