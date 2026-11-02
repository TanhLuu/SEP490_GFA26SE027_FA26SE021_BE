using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class TenantActivationStore(PlatformTenantDbContext dbContext) : ITenantActivationStore, IActivationSessionStore
{
    public Task<InboxMessage?> InboxAsync(Guid id, bool tracking, CancellationToken ct)
    {
        var query = dbContext.InboxMessages.AsQueryable();
        if (!tracking)
            query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(m => m.EventId == id, ct);
    }

    public async Task<Tenant?> TenantAsync(Guid id, bool locked, CancellationToken cancellationToken)
    {
        if (!locked)
            return await dbContext.Tenants.AsNoTracking().Include(t => t.Subscriptions).SingleOrDefaultAsync(t => t.TenantId == id, cancellationToken);
        IQueryable<Tenant> query = dbContext.Tenants;
        if (dbContext.Database.IsNpgsql())
        {
            query = dbContext.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {id} FOR UPDATE");
        }

        return await query.Include(tenant => tenant.Profile).Include(tenant => tenant.Subscriptions).ThenInclude(subscription => subscription.PlanVersion).Include(tenant => tenant.StatusHistory).AsSplitQuery().SingleOrDefaultAsync(tenant => tenant.TenantId == id, cancellationToken);
    }

    public Task<Guid?> SubscriptionOwnerAsync(Guid id, CancellationToken ct) => dbContext.TenantSubscriptions.Where(s => s.SubscriptionId == id).Select(s => (Guid? )s.TenantId).SingleOrDefaultAsync(ct);
    public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => AssociationLegalQueries.ApprovedAsync(dbContext, id, ct);
    public Task<bool> PreparationCompletedAsync(Guid id, CancellationToken ct) => dbContext.OutboxMessages.AnyAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested && m.AggregateId == id && m.Status == OutboxMessageStatus.PUBLISHED, ct);
    public Task<Guid?> AdministratorAsync(Guid id, CancellationToken ct) => dbContext.AssociationRegistrations.Where(r => r.ApprovedTenantId == id).Select(r => (Guid? )r.SubmittedByAccountId).SingleOrDefaultAsync(ct);
    public void Add(object entity) => dbContext.Add(entity);
    public async Task SaveAsync(CancellationToken ct) => await dbContext.SaveChangesAsync(ct);
    public void Clear() => dbContext.ChangeTracker.Clear();
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, Func<Exception, Task<T>> concurrency, Func<Exception, Task<T>> update)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await work();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException e)
        {
            await tx.RollbackAsync(CancellationToken.None);
            return await concurrency(e);
        }
        catch (DbUpdateException e)
        {
            await tx.RollbackAsync(CancellationToken.None);
            return await update(e);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
