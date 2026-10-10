using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Infrastructure.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/internal/platform-tenant/access"), RequestSizeLimit(8192)]
[Authorize(AuthenticationSchemes = PlatformServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformTenantAccessController(PlatformTenantAccessProcessor processor, AssociationAdministratorProvisioner accounts) : ControllerBase
{
    [HttpPost("administrator")]
    public Task<ProvisionAdministratorResult> Provision(ProvisionAdministratorCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != command.TenantId)
            throw new BizConnect.IAM.Application.Common.IamException("SERVICE_TENANT_SCOPE_MISMATCH", BizConnect.IAM.Application.Common.ErrorKind.Forbidden);
        return accounts.CreateAsync(command, ct);
    }

    [HttpPost]
    public Task<PlatformTenantAccessResult> Execute(PlatformTenantAccessCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != command.TenantId)
            throw new BizConnect.IAM.Application.Common.IamException("SERVICE_TENANT_SCOPE_MISMATCH", BizConnect.IAM.Application.Common.ErrorKind.Forbidden);
        return processor.HandleAsync(command, ct);
    }
}
