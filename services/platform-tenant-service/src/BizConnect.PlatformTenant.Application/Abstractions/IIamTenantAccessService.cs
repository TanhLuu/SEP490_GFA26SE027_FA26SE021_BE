namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IIamTenantAccessService
{
    Task PrepareAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken);

    Task ActivateAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken);
}
