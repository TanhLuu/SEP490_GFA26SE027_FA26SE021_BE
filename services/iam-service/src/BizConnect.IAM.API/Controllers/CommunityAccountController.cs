using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Community.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.IAM.API.Controllers;
[ApiController, Route("api/internal/community/tenants/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityAccountController(IMediator mediator) : ControllerBase
{
    [HttpPost("account-targets/validate"), RequestSizeLimit(32768)]
    public async Task<ActionResult<AccountTargetBatch>> Batch(Guid tenantId, IReadOnlyList<Guid> accounts, CancellationToken ct)
    { if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D")) return Forbid(CommunityLookupAuthentication.SchemeName); return Ok(await mediator.Send(new GetAccountTargetBatchQuery(tenantId, accounts), ct)); }
    [HttpGet("accounts/{accountId:guid}")]
    public async Task<ActionResult<AccountTargetContext>> Get(Guid tenantId, Guid accountId, CancellationToken ct)
    { if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D")) return Forbid(CommunityLookupAuthentication.SchemeName); return Ok(await mediator.Send(new GetAccountTargetContextQuery(tenantId, accountId), ct)); }
}
