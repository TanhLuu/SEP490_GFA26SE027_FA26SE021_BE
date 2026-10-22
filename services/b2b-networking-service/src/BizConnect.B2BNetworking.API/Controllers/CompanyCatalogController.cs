using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Catalog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogItemInput([Required] string Kind, [Required, StringLength(160)] string Name,
    [StringLength(4000)] string? Description = null, decimal? Price = null, Guid? UnitId = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogItemUpdate([Required] string Kind, [Required, StringLength(160)] string Name,
    [Required] string Status, [Required, Range(1, long.MaxValue)] long? ExpectedVersion,
    [StringLength(4000)] string? Description = null, decimal? Price = null, Guid? UnitId = null);

[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/catalog"), RequestSizeLimit(32768)]
public sealed class CompanyCatalogController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CatalogItemView>> List(Guid companyId, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => sender.Send(new GetMyCatalogQuery(companyId, page, pageSize), ct);
    [HttpPost]
    public async Task<ActionResult<CatalogItemView>> Create(Guid companyId, CatalogItemInput input, CancellationToken ct)
    {
        var item = await sender.Send(new CreateCatalogItemCommand(companyId, new(input.Kind, input.Name, input.Description, input.Price, input.UnitId)), ct);
        return CreatedAtAction(nameof(List), new { companyId }, item);
    }
    [HttpPut("{catalogItemId:guid}")]
    public Task<CatalogItemView> Update(Guid companyId, Guid catalogItemId, CatalogItemUpdate input, CancellationToken ct) =>
        sender.Send(new UpdateCatalogItemCommand(companyId, catalogItemId,
            new(input.Kind, input.Name, input.Description, input.Price, input.UnitId), input.Status, input.ExpectedVersion!.Value), ct);
}

[ApiController, Authorize, Route("api/tenants/{tenantId:guid}/b2b/companies/{companyId:guid}/catalog")]
public sealed class AssociationCompanyCatalogController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CatalogItemView>> List(Guid tenantId, Guid companyId, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => sender.Send(new GetAssociationCatalogQuery(tenantId, companyId, page, pageSize), ct);
}
