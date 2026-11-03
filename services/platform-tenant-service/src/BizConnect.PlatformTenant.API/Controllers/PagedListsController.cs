using BizConnect.PlatformTenant.Application.Features.TenantAccess;

using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

using BizConnect.PlatformTenant.Application.Common;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;

using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
public sealed class PagedListsController(IMediator mediator, ICurrentAccount account, ITenantAccessAuthorizer authorizer) : ControllerBase
{
    [HttpGet("api/association-registrations/mine/page")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<PagedResponse<AssociationRegistrationListItemResponse>>> Mine(CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.SupportRequests.Queries.GetMySupportRequests.GetMySupportRequestsQuery(account.AccountId ?? throw new ForbiddenException("Account ID is required."), page, pageSize), ct));
    /// <summary>ACTIVE associations open to membership discovery (any signed-in account; public display data only).</summary>
    [HttpGet("api/associations")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<PagedResponse<AssociationDirectoryItemResponse>>> Associations(CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.TenantSites.Queries.GetAssociationDirectory.GetAssociationDirectoryQuery(search, page, pageSize), ct));
    /// <summary>Public visual colors only; does not grant tenant workspace access.</summary>
    [HttpGet("api/associations/{tenantId:guid}/colors")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<AssociationColorsResponse>> Colors(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSites.Queries.GetAssociationColors.GetAssociationColorsQuery(tenantId), ct));
    [HttpGet("api/tenants/{tenantId:guid}/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> TenantSupport(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return Ok(await mediator.Send(new CQRS.SupportRequests.Queries.GetTenantSupportRequests.GetTenantSupportRequestsQuery(tenantId, page, pageSize), ct));
    }

    [HttpGet("api/admin/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> AllSupport(CancellationToken ct, int page = 1, int pageSize = 20, [FromQuery] SupportRequestFilter? filter = null) => Ok(await mediator.Send(new CQRS.SupportRequests.Queries.GetAdminSupportRequests.GetAdminSupportRequestsQuery(null, page, pageSize, filter), ct));
}
