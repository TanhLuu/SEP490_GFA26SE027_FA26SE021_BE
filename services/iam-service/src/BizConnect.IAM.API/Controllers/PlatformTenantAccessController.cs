using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/internal/platform-tenant/access"), RequestSizeLimit(8192)]
[Authorize(AuthenticationSchemes = PlatformServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformTenantAccessController(MediatR.ISender mediator) : ControllerBase
{
    [HttpPost("administrator")]
    public Task<ProvisionAdministratorResult> Provision(ProvisionAdministratorCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != command.TenantId)
            throw new BizConnect.IAM.Application.Common.IamException("SERVICE_TENANT_SCOPE_MISMATCH", BizConnect.IAM.Application.Common.ErrorKind.Forbidden);
        return mediator.Send(command, ct);
    }

    [HttpPost]
    public Task<PlatformTenantAccessResult> Execute(PlatformTenantAccessCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != command.TenantId)
            throw new BizConnect.IAM.Application.Common.IamException("SERVICE_TENANT_SCOPE_MISMATCH", BizConnect.IAM.Application.Common.ErrorKind.Forbidden);
        return mediator.Send(command, ct);
    }
}
