namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

public interface IAssociationRegistrationService
{
    Task<IReadOnlyList<AssociationRegistrationListItemResponse>> GetMineAsync(CancellationToken cancellationToken);
    Task<AssociationRegistrationResponse> GetMineByIdAsync(Guid registrationId, CancellationToken cancellationToken);
}
