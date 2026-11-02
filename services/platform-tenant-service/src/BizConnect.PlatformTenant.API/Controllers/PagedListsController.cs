using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
public sealed class PagedListsController(IMediator mediator, ICurrentAccount account, ITenantAccessAuthorizer authorizer) : ControllerBase
{
    [HttpGet("api/association-registrations/mine/page")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<PagedResponse<AssociationRegistrationListItemResponse>>> Mine(CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.PagedLists.Queries.Mine.MineQuery(account.AccountId ?? throw new ForbiddenException("Account ID is required."), page, pageSize), ct));
    /// <summary>ACTIVE associations open to membership discovery (any signed-in account; public display data only).</summary>
    [HttpGet("api/associations")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<PagedResponse<AssociationDirectoryItemResponse>>> Associations(CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.PagedLists.Queries.AssociationDirectory.AssociationDirectoryQuery(search, page, pageSize), ct));
    /// <summary>Public visual colors only; does not grant tenant workspace access.</summary>
    [HttpGet("api/associations/{tenantId:guid}/colors")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<AssociationColorsResponse>> Colors(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.PagedLists.Queries.AssociationColors.AssociationColorsQuery(tenantId), ct));
    [HttpGet("api/tenants/{tenantId:guid}/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> TenantSupport(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return Ok(await mediator.Send(new CQRS.PagedLists.Queries.TenantSupport.TenantSupportQuery(tenantId, page, pageSize), ct));
    }

    [HttpGet("api/admin/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> AllSupport(CancellationToken ct, int page = 1, int pageSize = 20, [FromQuery] SupportRequestFilter? filter = null) => Ok(await mediator.Send(new CQRS.PagedLists.Queries.AllSupport.AllSupportQuery(null, page, pageSize, filter), ct));
}
