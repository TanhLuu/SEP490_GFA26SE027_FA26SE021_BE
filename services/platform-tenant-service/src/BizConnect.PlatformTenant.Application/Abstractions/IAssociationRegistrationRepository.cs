using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IAssociationRegistrationRepository
{
    Task<AssociationRegistration?> GetOwnedDetailsAsync(Guid registrationId, Guid accountId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, AssociationActivationResponse>> GetActivationStatesAsync(
        Guid accountId, IReadOnlyCollection<Guid> registrationIds, CancellationToken cancellationToken);
}
