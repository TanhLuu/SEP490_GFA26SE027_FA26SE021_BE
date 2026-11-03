using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>Super Admin view of an association's data storage in each service that keeps it in its own schema.</summary>
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/storage")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantStorageController(MediatR.IMediator mediator) : ControllerBase
{
    /// <summary>Reads each service's state; nothing is created.</summary>
    [HttpGet]
    public Task<Application.Features.TenantStorage.TenantStorageResponse> Get(Guid tenantId, CancellationToken ct) => mediator.Send(new Application.Features.TenantStorage.Queries.GetStorageStatus.GetStorageStatusQuery(tenantId), ct);
    /// <summary>Retries making the storage ready in every enabled service (idempotent), then reports each state. An
    /// association whose payment is verified is activated by the integration worker once every service is ready.</summary>
    [HttpPost("ensure")]
    public Task<Application.Features.TenantStorage.TenantStorageResponse> Ensure(Guid tenantId, CancellationToken ct) => mediator.Send(new Application.Features.TenantStorage.Commands.EnsureStorage.EnsureStorageCommand(tenantId), ct);
}
