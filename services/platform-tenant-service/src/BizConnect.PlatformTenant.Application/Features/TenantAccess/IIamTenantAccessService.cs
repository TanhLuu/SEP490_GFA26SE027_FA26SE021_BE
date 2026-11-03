using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantAccess;
public interface IIamTenantAccessService
{
    Task ExecuteAsync(AssociationAdminAccessCommand command, string action, CancellationToken ct) => action switch
    {
        "PREPARE" => PrepareAssociationAdminAccessAsync(command.CommandId, command.AccountId, command.TenantId, ct),
        "ACTIVATE" => ActivateAssociationAdminAccessAsync(command.CommandId, command.AccountId, command.TenantId, ct),
        _ => throw new NotSupportedException("Lifecycle revocation requires the authoritative IAM transport.")};
    Task PrepareAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken cancellationToken);
    Task ActivateAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken cancellationToken);
}
