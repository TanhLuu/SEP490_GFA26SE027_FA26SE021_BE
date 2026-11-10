using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdmins;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.IAM.API.Controllers;
[ApiController, Route("api/internal/company/association-admins"), ApiExplorerSettings(IgnoreApi = true), RequestSizeLimit(16384)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyAssociationAdminsController(ISender mediator) : ControllerBase
{
    public sealed record Input(Guid TenantId);
    [HttpPost]
    public async Task<IActionResult> Lookup(Input input, CancellationToken ct)
    {
        if (input.TenantId == Guid.Empty || !Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != input.TenantId)
            return Forbid(CompanyServiceAuthentication.SchemeName);
        return Ok(new { accountIds = await mediator.Send(new GetAssociationAdminsQuery(input.TenantId), ct) });
    }
}
