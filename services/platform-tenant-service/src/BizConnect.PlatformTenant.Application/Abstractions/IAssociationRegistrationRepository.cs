using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IAssociationRegistrationRepository
{
    Task AddAsync(
        AssociationRegistration registration,
        CancellationToken cancellationToken);

    Task<AssociationRegistration?> GetOwnedForUpdateAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken);

    Task<AssociationRegistration?> GetForUpdateAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<AssociationRegistration?> GetOwnedDetailsAsync(
        Guid registrationId,
        Guid accountId,
        CancellationToken cancellationToken);

    Task<AssociationRegistration?> GetDetailsAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssociationRegistration>> GetMineAsync(
        Guid accountId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<AssociationRegistration> Items, int TotalCount)> GetPageAsync(
        AssociationRegistrationStatus? status,
        DateTimeOffset? submittedFrom,
        DateTimeOffset? submittedTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<PlanVersion?> GetPlanVersionWithPlanAsync(
        Guid planVersionId,
        CancellationToken cancellationToken);

    void RemoveDocument(AssociationRegistrationDocument document);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
