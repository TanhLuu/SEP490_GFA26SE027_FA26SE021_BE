using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

/// <summary>SA directory of companies whose registration the platform approved.</summary>
[ApiController, Authorize, Route("api/admin/companies"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminCompaniesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<AdminCompanyPage> List(CancellationToken ct, [FromQuery] CompanyStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListVerifiedCompaniesQuery(status, search, page, pageSize), ct);
    [HttpGet("{companyId:guid}")] public Task<AdminCompanyDetail> Get(Guid companyId, CancellationToken ct) => mediator.Send(new GetVerifiedCompanyQuery(companyId), ct);
}
