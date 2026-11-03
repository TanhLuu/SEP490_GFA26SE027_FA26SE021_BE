namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public interface IAdministratorProvisioning
{
    Task<ProvisionedAdministrator> ProvisionAsync(Guid command, Guid tenant, Guid actor, string email, string name, CancellationToken ct);
}
