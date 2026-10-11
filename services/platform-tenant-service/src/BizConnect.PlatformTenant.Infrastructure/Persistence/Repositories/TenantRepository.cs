using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository(PlatformTenantDbContext dbContext) : ITenantRepository
{
    public async Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = TenantSummaryQuery();
        if (status.HasValue)
        {
            query = query.Where(tenant => tenant.Status == status.Value);
        }

        Tenant[] pageItems;
        int totalCount;
        if (dbContext.Database.IsNpgsql())
        {
            totalCount = await query.CountAsync(cancellationToken);
            pageItems = await query
                .OrderByDescending(tenant => tenant.CreatedAt)
                .ThenBy(tenant => tenant.TenantCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToArrayAsync(cancellationToken);
        }
        else
        {
            var all = await query.ToArrayAsync(cancellationToken);
            totalCount = all.Length;
            pageItems = all
                .OrderByDescending(tenant => tenant.CreatedAt)
                .ThenBy(tenant => tenant.TenantCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToArray();
        }

        var sourceRegistrationIds = await GetSourceRegistrationIdsAsync(
            pageItems.Select(tenant => tenant.TenantId).ToArray(),
            cancellationToken);
        return (
            pageItems.Select(tenant => new TenantReadResult(
                tenant,
                sourceRegistrationIds.GetValueOrDefault(tenant.TenantId))).ToArray(),
            totalCount);
    }

    public async Task<TenantReadResult?> GetDetailsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var tenant = await TenantDetailsQuery(dbContext, tracking: false).SingleOrDefaultAsync(
            item => item.TenantId == tenantId,
            cancellationToken);
        if (tenant is null)
        {
            return null;
        }

        var sourceRegistrationId = await dbContext.AssociationRegistrations
            .AsNoTracking()
            .Where(registration => registration.ApprovedTenantId == tenantId)
            .Select(registration => (Guid?)registration.AssociationRegistrationId)
            .SingleOrDefaultAsync(cancellationToken);
        return new TenantReadResult(tenant, sourceRegistrationId);
    }

    private async Task<Dictionary<Guid, Guid>> GetSourceRegistrationIdsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken cancellationToken)
    {
        if (tenantIds.Count == 0)
        {
            return [];
        }

        return await dbContext.AssociationRegistrations
            .AsNoTracking()
            .Where(registration =>
                registration.ApprovedTenantId.HasValue
                && tenantIds.Contains(registration.ApprovedTenantId.Value))
            .ToDictionaryAsync(
                registration => registration.ApprovedTenantId!.Value,
                registration => registration.AssociationRegistrationId,
                cancellationToken);
    }

    private IQueryable<Tenant> TenantSummaryQuery() =>
        dbContext.Tenants
            .AsNoTracking()
            .Include(tenant => tenant.Subscriptions.Where(subscription =>
                subscription.Status == TenantSubscriptionStatus.ACTIVE
                || (subscription.Operation == SubscriptionOperation.INITIAL
                    && subscription.Status == TenantSubscriptionStatus.PENDING_PAYMENT)));

    private static IQueryable<Tenant> TenantDetailsQuery(PlatformTenantDbContext dbContext, bool tracking)
    {
        var query = dbContext.Tenants
            .Include(tenant => tenant.Profile)
            .Include(tenant => tenant.Branding)
            .Include(tenant => tenant.Subscriptions)
            .Include(tenant => tenant.StatusHistory)
            .AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
}
