using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdministratorState;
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
        RequireTenant(command.TenantId);
        return mediator.Send(command, ct);
    }

    /// <summary>Whether the administrator can sign in and holds the grant; read before restoring or reopening.</summary>
    [HttpGet("administrator")]
    public Task<AssociationAdministratorState> State(Guid tenantId, Guid accountId, CancellationToken ct)
    {
        RequireTenant(tenantId);
        return mediator.Send(new GetAssociationAdministratorStateQuery(tenantId, accountId), ct);
    }

    /// <summary>Ends the reservation of an association whose setup was cancelled and gives its administrator's email back.</summary>
    [HttpPost("administrator/release")]
    public Task<PlatformTenantAccessResult> Release(ReleaseAdministratorRequest request, CancellationToken ct)
    {
        RequireTenant(request.TenantId);
        return mediator.Send(new PlatformTenantAccessCommand(request.CommandId, request.AccountId, request.TenantId, request.LifecycleVersion, "RELEASE"), ct);
    }

    private void RequireTenant(Guid requested)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != requested)
            throw new BizConnect.IAM.Application.Common.IamException("SERVICE_TENANT_SCOPE_MISMATCH", BizConnect.IAM.Application.Common.ErrorKind.Forbidden);
    }
}

public sealed record ReleaseAdministratorRequest(Guid CommandId, Guid AccountId, Guid TenantId, long LifecycleVersion);
