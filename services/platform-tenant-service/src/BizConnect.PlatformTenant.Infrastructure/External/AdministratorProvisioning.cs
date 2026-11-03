using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class AdministratorProvisioning(PlatformMachineClient iam, IHttpClientFactory httpClients) : IAdministratorProvisioning
{
    public async Task<ProvisionedAdministrator> ProvisionAsync(Guid command, Guid tenant, Guid actor, string email, string name, CancellationToken ct)
    {
        using var http = httpClients.CreateClient("IamAdministratorProvisioning");
        var result = await iam.ProvisionAdministratorAsync(command, tenant, actor, email, name, http, ct);
        return new(result.AccountId, result.EmailAccepted);
    }
}
