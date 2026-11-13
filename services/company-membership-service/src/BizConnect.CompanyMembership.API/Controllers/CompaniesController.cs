using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyLogo;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyLogo;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.API.Controllers;
public sealed class CompanyLogoForm
{
    [System.ComponentModel.DataAnnotations.Required]
    public IFormFile File { get; init; } = null!;
}

[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompaniesController(IMediator mediator) : ControllerBase
{
    private const long LogoUploadBytes = 2 * 1024 * 1024 + 65536;
    [HttpGet]
    public Task<OwnerProfile> Get(Guid companyId, CancellationToken ct) => mediator.Send(new GetCompanyProfileQuery(companyId), ct);
    [HttpPut]
    public Task<CompanyView> Update(Guid companyId, ProfileInput input, CancellationToken ct) => mediator.Send(new UpdateCompanyProfileCommand(companyId, input), ct);
    [HttpPut("public-profile-settings")]
    public Task<CompanyView> PublicSettings(Guid companyId, PublicProfileSettingsInput input, CancellationToken ct) => mediator.Send(new UpdatePublicProfileSettingsCommand(companyId, input), ct);
    /// <summary>Uploads the company logo (PNG/JPEG up to 2 MB) and replaces the previous one.</summary>
    [HttpPut("logo"), RequestSizeLimit(LogoUploadBytes), RequestFormLimits(MultipartBodyLengthLimit = LogoUploadBytes)]
    public async Task<CompanyView> UploadLogo(Guid companyId, [FromForm] CompanyLogoForm form, CancellationToken ct)
    {
        await using var content = form.File.OpenReadStream();
        return await mediator.Send(new UpdateCompanyLogoCommand(companyId, form.File.ContentType, content), ct);
    }

    [HttpDelete("logo")]
    public Task<CompanyView> RemoveLogo(Guid companyId, CancellationToken ct) => mediator.Send(new UpdateCompanyLogoCommand(companyId, null, null), ct);

    /// <summary>The logo image, shown wherever the company appears; 404 when it has none.</summary>
    [AllowAnonymous, HttpGet("logo"), ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Logo(Guid companyId, CancellationToken ct)
    {
        var logo = await mediator.Send(new GetCompanyLogoQuery(companyId), ct);
        return logo is null ? NotFound() : File(logo.Bytes, logo.ContentType);
    }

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
