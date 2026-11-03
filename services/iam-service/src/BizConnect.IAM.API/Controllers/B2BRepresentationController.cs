using BizConnect.IAM.Application.Features.B2B.Queries.GetB2BRepresentatives;
using BizConnect.IAM.Application.Features.B2B.Queries.GetCompanyRepresentation;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.B2B;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.IAM.API.Controllers;
[ApiController, Route("api/internal/b2b/companies/{companyId:guid}/accounts/{accountId:guid}/representation")]
[Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class B2BRepresentationController(IMediator mediator) : ControllerBase
{
    [HttpGet("/api/internal/b2b/companies/{companyId:guid}/representatives")]
    public async Task<ActionResult<IReadOnlyList<CompanyRepresentative>>> Representatives(Guid companyId, CancellationToken ct)
    {
        if (User.FindFirst("company_id")?.Value != companyId.ToString("D")) return Forbid(B2BLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetB2BRepresentativesQuery(companyId), ct));
    }
    [HttpGet]
    public async Task<ActionResult<CompanyRepresentation>> Get(Guid companyId, Guid accountId, CancellationToken ct)
    {
        if (User.FindFirst("company_id")?.Value != companyId.ToString("D")) return Forbid(B2BLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetCompanyRepresentationQuery(companyId, accountId), ct));
    }
}
