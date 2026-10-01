using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/support-requests")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantSupportRequestsController(ISupportService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> Create(Guid tenantId, CreateSupportRequest request, CancellationToken cancellationToken)
    {
        var response = await service.CreateAsync(tenantId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { tenantId, requestId = response.SupportRequestId }, response);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupportRequestResponse>>> GetAll(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.GetTenantRequestsAsync(tenantId, cancellationToken));

    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid tenantId, Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.GetTenantRequestAsync(tenantId, requestId, cancellationToken));

    [HttpPost("{requestId:guid}/cancel")]
    public async Task<ActionResult<SupportRequestResponse>> Cancel(Guid tenantId, Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.CancelAsync(tenantId, requestId, cancellationToken));
}
