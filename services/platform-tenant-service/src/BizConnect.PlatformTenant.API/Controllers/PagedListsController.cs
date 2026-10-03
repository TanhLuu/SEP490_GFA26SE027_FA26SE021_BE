using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
public sealed class PagedListsController(IPlatformListQueries queries, ICurrentAccount account,
    ITenantAccessAuthorizer authorizer) : ControllerBase
{
    [HttpGet("api/association-registrations/mine/page")]
    [Authorize(Policy = AuthorizationPolicies.Authenticated)]
    public async Task<ActionResult<PagedResponse<AssociationRegistrationListItemResponse>>> Mine(CancellationToken ct, int page = 1, int pageSize = 20) =>
        Ok(await queries.GetMyRegistrationsAsync(account.AccountId ?? throw new ForbiddenException("Account ID is required."), page, pageSize, ct));

    [HttpGet("api/tenants/{tenantId:guid}/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> TenantSupport(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20)
    {
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return Ok(await queries.GetSupportRequestsAsync(tenantId, page, pageSize, ct));
    }

    [HttpGet("api/admin/support-requests/page")]
    [Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
    public async Task<ActionResult<PagedResponse<SupportRequestListItemResponse>>> AllSupport(CancellationToken ct, int page = 1, int pageSize = 20) =>
        Ok(await queries.GetSupportRequestsAsync(null, page, pageSize, ct));
}
