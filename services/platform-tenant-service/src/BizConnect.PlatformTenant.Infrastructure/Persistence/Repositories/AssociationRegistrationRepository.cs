using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class AssociationRegistrationRepository(PlatformTenantDbContext dbContext) : IAssociationRegistrationRepository
{
    public Task<IReadOnlyDictionary<Guid, AssociationActivationResponse>> GetActivationStatesAsync(
        Guid accountId, IReadOnlyCollection<Guid> registrationIds, CancellationToken cancellationToken) =>
        ReadActivationStatesAsync(dbContext, accountId, registrationIds, cancellationToken);

    internal static async Task<IReadOnlyDictionary<Guid, AssociationActivationResponse>> ReadActivationStatesAsync(
        PlatformTenantDbContext db, Guid accountId, IReadOnlyCollection<Guid> registrationIds, CancellationToken ct)
    {
        if (registrationIds.Count == 0) return new Dictionary<Guid, AssociationActivationResponse>();
        // Recheck ownership here as well as in the registration query. No active AA grant is
        // needed to see one's own onboarding progress; this never grants operational access.
        var rows = await (
            from registration in db.AssociationRegistrations.AsNoTracking()
            join tenant in db.Tenants.AsNoTracking() on registration.ApprovedTenantId equals (Guid?)tenant.TenantId
            where registration.SubmittedByAccountId == accountId
                && registrationIds.Contains(registration.AssociationRegistrationId)
            select new
            {
                registration.AssociationRegistrationId,
                tenant.TenantId,
                TenantStatus = tenant.Status
            }).ToArrayAsync(ct);
        var tenantIds = rows.Select(row => row.TenantId).ToArray();
        var subscriptions = await db.TenantSubscriptions.AsNoTracking()
            .Where(subscription => tenantIds.Contains(subscription.TenantId)
                && subscription.Operation == SubscriptionOperation.INITIAL)
            .Select(subscription => new { subscription.TenantId, subscription.SubscriptionId,
                subscription.CreatedAt, subscription.Status }).ToArrayAsync(ct);
        var initialStatuses = subscriptions.GroupBy(subscription => subscription.TenantId)
            .ToDictionary(group => group.Key, group => (TenantSubscriptionStatus?)group
                .OrderByDescending(subscription => subscription.CreatedAt)
                .ThenBy(subscription => subscription.SubscriptionId).First().Status);
        return rows.ToDictionary(row => row.AssociationRegistrationId,
            row => new AssociationActivationResponse(row.TenantId, row.TenantStatus,
                initialStatuses.GetValueOrDefault(row.TenantId)));
    }

    public Task<AssociationRegistration?> GetOwnedDetailsAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: false).SingleOrDefaultAsync(
            registration =>
                registration.AssociationRegistrationId == registrationId
                && registration.SubmittedByAccountId == accountId,
            cancellationToken);

    private IQueryable<AssociationRegistration> DetailsQuery(bool tracking)
    {
        var query = dbContext.AssociationRegistrations
            .Include(registration => registration.RequestedPlanVersion)
                .ThenInclude(version => version!.Plan)
            .Include(registration => registration.History)
            .AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
}
