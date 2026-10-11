using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class AssociationRegistrationRepository(PlatformTenantDbContext dbContext) : IAssociationRegistrationRepository
{
    public Task<AssociationRegistration?> GetOwnedDetailsAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: false).SingleOrDefaultAsync(
            registration =>
                registration.AssociationRegistrationId == registrationId
                && registration.SubmittedByAccountId == accountId,
            cancellationToken);

    public async Task<IReadOnlyList<AssociationRegistration>> GetMineAsync(
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var registrations = await SummaryQuery()
            .Where(registration => registration.SubmittedByAccountId == accountId)
            .ToListAsync(cancellationToken);
        return registrations
            .OrderByDescending(registration => registration.CreatedAt)
            .ToArray();
    }

    private IQueryable<AssociationRegistration> DetailsQuery(bool tracking)
    {
        var query = dbContext.AssociationRegistrations
            .Include(registration => registration.RequestedPlanVersion)
                .ThenInclude(version => version!.Plan)
            .Include(registration => registration.Documents)
            .Include(registration => registration.InformationRequests)
            .Include(registration => registration.History)
            .AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }

    private IQueryable<AssociationRegistration> SummaryQuery() =>
        dbContext.AssociationRegistrations
            .AsNoTracking()
            .Include(registration => registration.RequestedPlanVersion)
                .ThenInclude(version => version!.Plan);
}
