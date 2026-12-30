using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetAssociationCompanyNames;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;
/// <summary>Company names for an association's invoice list and received support requests; also open to staff who may read either list.</summary>
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/company-names"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationCompanyNamesController(IMediator mediator) : ControllerBase
{
    /// <summary>Read-only, bounded name lookup (at most 100 ids); never loads profiles or memberships.</summary>
    [HttpGet]
    public Task<IReadOnlyList<CompanyName>> Names(Guid tenantId, [FromQuery] Guid[] companyIds, CancellationToken ct) =>
        mediator.Send(new GetAssociationCompanyNamesQuery(tenantId, companyIds), ct);
}
