using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompaniesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<OwnerProfile> Get(Guid companyId, CancellationToken ct) => mediator.Send(new GetCompanyProfileQuery(companyId), ct);
    [HttpPut]
    public Task<CompanyView> Update(Guid companyId, ProfileInput input, CancellationToken ct) => mediator.Send(new UpdateCompanyProfileCommand(companyId, input), ct);
    [HttpPut("public-profile-settings")]
    public Task<CompanyView> PublicSettings(Guid companyId, PublicProfileSettingsInput input, CancellationToken ct) => mediator.Send(new UpdatePublicProfileSettingsCommand(companyId, input), ct);
    [AllowAnonymous, HttpGet("public-profile")]
    public Task<PublicProfile> Public(Guid companyId, CancellationToken ct) => mediator.Send(new GetPublicCompanyProfileQuery(companyId), ct);
    [HttpGet("industries")]
    public async Task<IReadOnlyList<IndustryView>> Industries(Guid companyId, CancellationToken ct) => (await mediator.Send(new GetCompanyProfileQuery(companyId), ct)).Industries;
    [HttpPut("industries/{industryId:guid}")]
    public Task<CompanyIndustryView> AssignIndustry(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) => mediator.Send(new AssignCompanyIndustryCommand(companyId, industryId, input), ct);
    [HttpDelete("industries/{industryId:guid}")]
    public async Task<IActionResult> UnassignIndustry(Guid companyId, Guid industryId, [FromBody] VersionCommand input, CancellationToken ct)
    {
        await mediator.Send(new UnassignCompanyIndustryCommand(companyId, industryId, input), ct);
        return NoContent();
    }
}

[ApiController, Authorize, Route("api/industries"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndustriesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<IndustryCatalogView>> List(CancellationToken ct, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListIndustriesQuery(search, page, pageSize), ct);
}
