namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

public interface IAssociationRegistrationService
{
    Task<AssociationRegistrationResponse> GetMineByIdAsync(Guid registrationId, CancellationToken cancellationToken);
}
