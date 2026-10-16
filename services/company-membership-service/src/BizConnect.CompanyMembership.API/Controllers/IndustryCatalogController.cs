using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/admin/industries")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndustryCatalogController(IndustryCatalogService catalog) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<Industry>> List(CancellationToken ct, [FromQuery] string? search = null,
        [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => catalog.ListAsync(search, status, page, pageSize, ct);
    [HttpGet("{id:guid}")] public Task<Industry> Get(Guid id, CancellationToken ct) => catalog.GetAsync(id, ct);
    [HttpPost] public async Task<ActionResult<Industry>> Create(IndustryCatalogInput input, CancellationToken ct)
    { var item = await catalog.SaveAsync(null, input, ct); return StatusCode(201, item); }
    [HttpPut("{id:guid}")] public Task<Industry> Update(Guid id, IndustryCatalogInput input, CancellationToken ct) => catalog.SaveAsync(id, input, ct);
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    { await catalog.DeleteAsync(id, ct); return NoContent(); }
}
