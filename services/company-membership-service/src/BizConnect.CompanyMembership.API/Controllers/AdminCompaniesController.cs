using BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.LookupTaxRegistry;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.API.Controllers;
/// <summary>SA directory of companies whose registration the platform approved.</summary>
[ApiController, Authorize, Route("api/admin/companies"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminCompaniesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<AdminCompanyPage> List(CancellationToken ct, [FromQuery] CompanyStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListVerifiedCompaniesQuery(status, search, page, pageSize), ct);
    /// <summary>Read-only, bounded name lookup; never loads company profiles or association memberships.</summary>
    [HttpGet("names")]
    public Task<IReadOnlyList<CompanyName>> Names([FromQuery] Guid[] companyIds, CancellationToken ct) => mediator.Send(new GetCompanyNamesQuery(companyIds), ct);
    /// <summary>The tax authority's public record for a tax ID, to compare with what a company declared. Advisory only.</summary>
    [HttpGet("tax-registry/{taxId}")]
    public Task<TaxRegistryLookup> TaxRegistry(string taxId, CancellationToken ct) => mediator.Send(new LookupTaxRegistryQuery(taxId), ct);
    [HttpGet("{companyId:guid}")]
    public Task<AdminCompanyDetail> Get(Guid companyId, CancellationToken ct) => mediator.Send(new GetVerifiedCompanyQuery(companyId), ct);
    /// <summary>Stops the company's business activity; the owner can still sign in and read the reason.</summary>
    [HttpPost("{companyId:guid}/suspend")]
    public Task<CompanyView> Suspend(Guid companyId, CompanyStatusInput input, CancellationToken ct) => mediator.Send(new ChangeCompanyStatusCommand(companyId, false, input), ct);
    /// <summary>Resumes activity and starts packages paid during the suspension; accounts and memberships are untouched.</summary>
    [HttpPost("{companyId:guid}/restore")]
    public Task<CompanyView> Restore(Guid companyId, CompanyStatusInput input, CancellationToken ct) => mediator.Send(new ChangeCompanyStatusCommand(companyId, true, input), ct);
}
