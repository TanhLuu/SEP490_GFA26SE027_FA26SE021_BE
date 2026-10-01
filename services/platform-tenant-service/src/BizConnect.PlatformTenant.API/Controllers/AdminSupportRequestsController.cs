using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/support-requests")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSupportRequestsController(ISupportService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupportRequestResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await service.GetAllAsync(cancellationToken));

    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.GetByIdAsync(requestId, cancellationToken));

    [HttpPost("{requestId:guid}/start")]
    public async Task<ActionResult<SupportRequestResponse>> Start(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.StartAsync(requestId, cancellationToken));

    [HttpPost("{requestId:guid}/resolve")]
    public async Task<ActionResult<SupportRequestResponse>> Resolve(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.ResolveAsync(requestId, cancellationToken));

    [HttpPost("{requestId:guid}/close")]
    public async Task<ActionResult<SupportRequestResponse>> Close(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await service.CloseAsync(requestId, cancellationToken));

    [HttpPost("{requestId:guid}/access-grants")]
    [ProducesResponseType(typeof(SupportAccessGrantResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportAccessGrantResponse>> GrantAccess(Guid requestId, CreateSupportAccessGrantRequest request, CancellationToken cancellationToken)
    {
        var response = await service.GrantAccessAsync(requestId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { requestId }, response);
    }

    [HttpPost("{requestId:guid}/access-grants/{grantId:guid}/revoke")]
    public async Task<ActionResult<SupportAccessGrantResponse>> RevokeAccess(Guid requestId, Guid grantId, CancellationToken cancellationToken) =>
        Ok(await service.RevokeAccessAsync(requestId, grantId, cancellationToken));
}
