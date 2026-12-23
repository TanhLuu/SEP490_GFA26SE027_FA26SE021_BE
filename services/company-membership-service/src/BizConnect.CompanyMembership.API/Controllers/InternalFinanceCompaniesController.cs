using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.SearchFinanceCompanies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

/// <summary>Billing asks which companies match a name, then filters its own invoices; never called by a browser.</summary>
[ApiController, Route("api/internal/billing/company-search")]
[Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalFinanceCompaniesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Guid>> Search([FromQuery] string search, CancellationToken ct) =>
        mediator.Send(new SearchFinanceCompaniesQuery(search), ct);
}
