using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompaniesController(CompanyProfileService service) : ControllerBase
{
    [HttpGet] public Task<OwnerProfile> Get(Guid companyId, CancellationToken ct) => service.GetAsync(companyId, ct);
    [HttpPut] public Task<Company> Update(Guid companyId, ProfileInput input, CancellationToken ct) => service.UpdateAsync(companyId, input, ct);
    [AllowAnonymous, HttpGet("public-profile")] public Task<PublicProfile> Public(Guid companyId, CancellationToken ct) => service.PublicAsync(companyId, ct);
    [HttpGet("contacts")] public async Task<IReadOnlyList<CompanyContact>> Contacts(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).Contacts;
    [HttpPost("contacts")] public async Task<ActionResult<CompanyContact>> CreateContact(Guid companyId, ContactInput input, CancellationToken ct)
    { var row = await service.ContactAsync(companyId, null, input, ct); return CreatedAtAction(nameof(Contacts), new { companyId }, row); }
    [HttpPut("contacts/{id:guid}")] public Task<CompanyContact> UpdateContact(Guid companyId, Guid id, ContactInput input, CancellationToken ct) => service.ContactAsync(companyId, id, input, ct);
    [HttpDelete("contacts/{id:guid}")] public async Task<IActionResult> DeleteContact(Guid companyId, Guid id, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.DeleteContactAsync(companyId, id, input, ct); return NoContent(); }
    [HttpGet("representatives")] public async Task<IReadOnlyList<CompanyRepresentative>> Representatives(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).Representatives;
    [HttpPost("representatives")] public async Task<ActionResult<CompanyRepresentative>> CreateRepresentative(Guid companyId, RepresentativeInput input, CancellationToken ct)
    { var row = await service.RepresentativeAsync(companyId, null, input, ct); return CreatedAtAction(nameof(Representatives), new { companyId }, row); }
    [HttpPut("representatives/{id:guid}")] public Task<CompanyRepresentative> UpdateRepresentative(Guid companyId, Guid id, RepresentativeInput input, CancellationToken ct) => service.RepresentativeAsync(companyId, id, input, ct);
    [HttpDelete("representatives/{id:guid}")] public async Task<IActionResult> DeleteRepresentative(Guid companyId, Guid id, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.DeleteRepresentativeAsync(companyId, id, input, ct); return NoContent(); }
    [HttpGet("products-services")] public async Task<IReadOnlyList<ProductService>> ProductsServices(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).ProductsServices;
    [HttpPost("products-services")] public async Task<ActionResult<ProductService>> CreateProduct(Guid companyId, ProductInput input, CancellationToken ct)
    { var row = await service.ProductAsync(companyId, null, input, ct); return CreatedAtAction(nameof(ProductsServices), new { companyId }, row); }
    [HttpPut("products-services/{id:guid}")] public Task<ProductService> UpdateProduct(Guid companyId, Guid id, ProductInput input, CancellationToken ct) => service.ProductAsync(companyId, id, input, ct);
    [HttpPost("products-services/{id:guid}/archive")] public Task<ProductService> ArchiveProduct(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) => service.ArchiveProductAsync(companyId, id, input, ct);
    [HttpGet("capabilities")] public async Task<IReadOnlyList<CompanyCapability>> Capabilities(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).Capabilities;
    [HttpPost("capabilities")] public async Task<ActionResult<CompanyCapability>> CreateCapability(Guid companyId, CapabilityInput input, CancellationToken ct)
    { var row = await service.CapabilityAsync(companyId, null, input, ct); return CreatedAtAction(nameof(Capabilities), new { companyId }, row); }
    [HttpPut("capabilities/{id:guid}")] public Task<CompanyCapability> UpdateCapability(Guid companyId, Guid id, CapabilityInput input, CancellationToken ct) => service.CapabilityAsync(companyId, id, input, ct);
    [HttpPost("capabilities/{id:guid}/archive")] public Task<CompanyCapability> ArchiveCapability(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) => service.ArchiveCapabilityAsync(companyId, id, input, ct);
    [HttpGet("markets")] public async Task<IReadOnlyList<CompanyMarket>> Markets(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).Markets;
    [HttpPost("markets")] public async Task<ActionResult<CompanyMarket>> CreateMarket(Guid companyId, MarketInput input, CancellationToken ct)
    { var row = await service.MarketAsync(companyId, null, input, ct); return CreatedAtAction(nameof(Markets), new { companyId }, row); }
    [HttpPut("markets/{id:guid}")] public Task<CompanyMarket> UpdateMarket(Guid companyId, Guid id, MarketInput input, CancellationToken ct) => service.MarketAsync(companyId, id, input, ct);
    [HttpDelete("markets/{id:guid}")] public async Task<IActionResult> DeleteMarket(Guid companyId, Guid id, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.DeleteMarketAsync(companyId, id, input, ct); return NoContent(); }
    [HttpGet("industries")] public async Task<IReadOnlyList<IndustryView>> Industries(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).Industries;
    [HttpPut("industries/{industryId:guid}")] public Task<CompanyIndustry> AssignIndustry(Guid companyId, Guid industryId, IndustryInput input, CancellationToken ct) => service.IndustryAsync(companyId, industryId, input, ct);
    [HttpDelete("industries/{industryId:guid}")] public async Task<IActionResult> UnassignIndustry(Guid companyId, Guid industryId, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.UnassignIndustryAsync(companyId, industryId, input, ct); return NoContent(); }
    [HttpGet("visibility-policies")] public async Task<IReadOnlyList<CompanyVisibilityPolicy>> VisibilityPolicies(Guid companyId, CancellationToken ct) => (await service.GetAsync(companyId, ct)).VisibilityPolicies;
    [HttpPut("visibility-policies/{resourceType}")] public Task<CompanyVisibilityPolicy> Visibility(Guid companyId, VisibilityResourceType resourceType, VisibilityInput input, CancellationToken ct) => service.VisibilityAsync(companyId, resourceType, input, ct);
    [HttpDelete("visibility-policies/{resourceType}")] public async Task<IActionResult> DeleteVisibility(Guid companyId, VisibilityResourceType resourceType, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.DeleteVisibilityAsync(companyId, resourceType, input, ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/industries"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndustriesController(CompanyProfileService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<Industry>> List(CancellationToken ct, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.IndustriesAsync(search, page, pageSize, ct);
}
