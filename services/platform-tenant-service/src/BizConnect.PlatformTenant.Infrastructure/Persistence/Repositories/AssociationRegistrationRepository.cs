using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class AssociationRegistrationRepository(PlatformTenantDbContext dbContext)
    : IAssociationRegistrationRepository
{
    public Task AddAsync(
        AssociationRegistration registration,
        CancellationToken cancellationToken)
    {
        dbContext.AssociationRegistrations.Add(registration);
        return Task.CompletedTask;
    }

    public Task<AssociationRegistration?> GetOwnedForUpdateAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: true).SingleOrDefaultAsync(
            registration =>
                registration.AssociationRegistrationId == registrationId
                && registration.SubmittedByAccountId == accountId,
            cancellationToken);

    public Task<AssociationRegistration?> GetForUpdateAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: true).SingleOrDefaultAsync(
            registration => registration.AssociationRegistrationId == registrationId,
            cancellationToken);

    public Task<AssociationRegistration?> GetOwnedDetailsAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: false).SingleOrDefaultAsync(
            registration =>
                registration.AssociationRegistrationId == registrationId
                && registration.SubmittedByAccountId == accountId,
            cancellationToken);

    public Task<AssociationRegistration?> GetDetailsAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        DetailsQuery(tracking: false).SingleOrDefaultAsync(
            registration => registration.AssociationRegistrationId == registrationId,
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

    public async Task<(IReadOnlyList<AssociationRegistration> Items, int TotalCount)> GetPageAsync(
        AssociationRegistrationStatus? status,
        DateTimeOffset? submittedFrom,
        DateTimeOffset? submittedTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = SummaryQuery();
        if (status.HasValue)
        {
            query = query.Where(registration => registration.Status == status.Value);
        }

        if (dbContext.Database.IsNpgsql())
        {
            if (submittedFrom.HasValue)
            {
                query = query.Where(registration =>
                    registration.SubmittedAt.HasValue
                    && registration.SubmittedAt.Value >= submittedFrom.Value);
            }

            if (submittedTo.HasValue)
            {
                query = query.Where(registration =>
                    registration.SubmittedAt.HasValue
                    && registration.SubmittedAt.Value <= submittedTo.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var pageItems = await query
                .OrderByDescending(registration => registration.SubmittedAt)
                .ThenByDescending(registration => registration.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);
            return (pageItems, totalCount);
        }

        // SQLite cannot translate DateTimeOffset ordering/comparison; keep relational
        // test coverage by applying only this provider's page filter in memory.
        var registrations = await query.ToListAsync(cancellationToken);
        var filtered = registrations
            .Where(registration => !submittedFrom.HasValue
                || (registration.SubmittedAt.HasValue
                    && registration.SubmittedAt.Value >= submittedFrom.Value))
            .Where(registration => !submittedTo.HasValue
                || (registration.SubmittedAt.HasValue
                    && registration.SubmittedAt.Value <= submittedTo.Value))
            .OrderByDescending(registration => registration.SubmittedAt)
            .ThenByDescending(registration => registration.CreatedAt)
            .ToArray();
        return (
            filtered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
            filtered.Length);
    }

    public Task<PlanVersion?> GetPlanVersionWithPlanAsync(
        Guid planVersionId,
        CancellationToken cancellationToken) =>
        dbContext.PlanVersions
            .AsNoTracking()
            .Include(version => version.Plan)
            .SingleOrDefaultAsync(
                version => version.PlanVersionId == planVersionId,
                cancellationToken);

    public void RemoveDocument(AssociationRegistrationDocument document)
    {
        dbContext.AssociationRegistrationDocuments.Remove(document);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException(
                "The registration changed concurrently. Reload it and retry the operation.",
                exception);
        }
        catch (DbUpdateException exception)
        {
            throw new ConflictException(
                "The registration conflicts with current workflow data.",
                exception);
        }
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
