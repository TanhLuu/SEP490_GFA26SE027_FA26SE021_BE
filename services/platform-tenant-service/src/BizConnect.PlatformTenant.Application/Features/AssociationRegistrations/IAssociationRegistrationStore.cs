using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public interface IAssociationRegistrationStore
{
    Task<AssociationRegistration?> GetOwnedDetailsAsync(Guid registrationId, Guid accountId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, AssociationActivationResponse>> GetActivationStatesAsync(Guid accountId, IReadOnlyCollection<Guid> registrationIds, CancellationToken cancellationToken);
}
