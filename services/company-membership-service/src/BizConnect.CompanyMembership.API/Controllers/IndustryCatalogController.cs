using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/admin/industries")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndustryCatalogController(MediatR.ISender catalog) : ControllerBase
{
    [HttpGet]
    public Task<MembershipPage<Industry>> List(CancellationToken ct, [FromQuery] string? search = null, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList.IndustryListQuery(search, status, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<Industry> Get(Guid id, CancellationToken ct) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet.IndustryGetQuery(id), ct);
    [HttpPost]
    public async Task<ActionResult<Industry>> Create(IndustryCatalogInput input, CancellationToken ct)
    {
        var item = await catalog.Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave.IndustrySaveCommand(null, input), ct);
        return StatusCode(201, item);
    }

    [HttpPut("{id:guid}")]
    public Task<Industry> Update(Guid id, IndustryCatalogInput input, CancellationToken ct) => catalog.Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave.IndustrySaveCommand(id, input), ct);
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await catalog.Send(new BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete.IndustryDeleteCommand(id), ct);
        return NoContent();
    }
}
