using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[ApiController]
[Authorize]
[Route("api/tenants/{tenantId:guid}/b2b/companies")]
public sealed class CompaniesController(ISender sender) : ControllerBase
{
    /// <summary>Search active companies within an eligible association membership.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CompanyView>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    [ProducesResponseType(typeof(ProblemDetails), 401)]
    [ProducesResponseType(typeof(ProblemDetails), 403)]
    public Task<PagedResult<CompanyView>> Search(Guid tenantId, [FromQuery] string? keyword,
        [FromQuery] Guid? industryId,
        CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new SearchCompaniesQuery(tenantId, keyword, industryId, page, pageSize), cancellationToken);

    /// <summary>Read a company directory profile permitted by the current tenant visibility rules.</summary>
    [HttpGet("{companyId:guid}")]
    [ProducesResponseType(typeof(CompanyView), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 401)]
    [ProducesResponseType(typeof(ProblemDetails), 403)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public Task<CompanyView> Get(Guid tenantId, Guid companyId, CancellationToken cancellationToken) =>
        sender.Send(new GetCompanyDirectoryProfileQuery(tenantId, companyId), cancellationToken);
}

