using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IAssociationRegistrationRepository
{
    Task<AssociationRegistration?> GetOwnedDetailsAsync(Guid registrationId, Guid accountId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AssociationRegistration>> GetMineAsync(Guid accountId, CancellationToken cancellationToken);
}
