using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CloseBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.UpdateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record BusinessNeedTradeInput(decimal? Price = null, string PriceBasis = "TOTAL",
    decimal? Quantity = null, Guid? UnitId = null, string? Location = null,
    DateTimeOffset? RequiredFrom = null, DateTimeOffset? RequiredUntil = null,
    string? Specification = null, decimal? MinOrderQuantity = null, decimal? PackContentQuantity = null, Guid? PackContentUnitId = null)
{
    public BusinessNeedTradeDetails ToDetails() => new(Price, PriceBasis, Quantity, UnitId, Location, RequiredFrom, RequiredUntil,
        Specification, MinOrderQuantity, PackContentQuantity, PackContentUnitId);
}

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record BusinessNeedInput(
    [Required] string Title, [Required] string Description, [Required] string NeedType,
    IReadOnlyCollection<Guid>? AssociationScopeTenantIds = null, BusinessNeedTradeInput? Trade = null, DateTimeOffset? ExpiresAt = null,
    Guid? ProductCategoryId = null)
{
    public BusinessNeedDetails ToDetails() => new(Title, Description, NeedType, Trade?.ToDetails(), ProductCategoryId);
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateBusinessNeedInput(
    [Required] string Title, [Required] string Description, [Required] string NeedType,
    [Required, Range(0, long.MaxValue)] long? ExpectedVersion,
    IReadOnlyCollection<Guid>? AssociationScopeTenantIds = null, BusinessNeedTradeInput? Trade = null, Guid? ProductCategoryId = null)
{
    private DateTimeOffset? expiresAt;
    [System.Text.Json.Serialization.JsonIgnore] public bool HasExpiresAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get => expiresAt; init { expiresAt = value; HasExpiresAt = true; } }
    public BusinessNeedDetails ToDetails() => new(Title, Description, NeedType, Trade?.ToDetails(), ProductCategoryId);
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record BusinessNeedExpiryInput([Required, Range(0, long.MaxValue)] long? ExpectedVersion, DateTimeOffset? ExpiresAt = null);
public sealed record BusinessNeedVersionInput([Required, Range(0, long.MaxValue)] long? ExpectedVersion);

[ApiController]
[Authorize]
[Route("api/companies/{companyId:guid}/b2b/needs")]
[ProducesResponseType(typeof(ProblemDetails), 400)]
[ProducesResponseType(typeof(ProblemDetails), 401)]
[ProducesResponseType(typeof(ProblemDetails), 403)]
[ProducesResponseType(typeof(ProblemDetails), 404)]
[ProducesResponseType(typeof(ProblemDetails), 409)]
public sealed class BusinessNeedsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(BusinessNeedView), 201)]
    public async Task<ActionResult<BusinessNeedView>> Create(Guid companyId, BusinessNeedInput input, CancellationToken ct)
    {
        var need = await sender.Send(new CreateBusinessNeedCommand(companyId, input.ToDetails(), input.AssociationScopeTenantIds ?? [], input.ExpiresAt), ct);
        return CreatedAtAction(nameof(Get), new { companyId, businessNeedId = need.BusinessNeedId }, need);
    }
    [HttpPut("{businessNeedId:guid}")]
    [ProducesResponseType(typeof(BusinessNeedView), 200)]
    public Task<BusinessNeedView> Update(Guid companyId, Guid businessNeedId, UpdateBusinessNeedInput input, CancellationToken ct) =>
        sender.Send(new UpdateBusinessNeedCommand(companyId, businessNeedId, input.ToDetails(), input.AssociationScopeTenantIds ?? [], input.ExpectedVersion!.Value, input.ExpiresAt, input.HasExpiresAt), ct);
    [HttpPut("{businessNeedId:guid}/display-expiry")]
    public Task<BusinessNeedView> ChangeExpiry(Guid companyId, Guid businessNeedId, BusinessNeedExpiryInput input, CancellationToken ct) =>
        sender.Send(new ChangeBusinessNeedExpiryCommand(companyId, businessNeedId, input.ExpectedVersion!.Value, input.ExpiresAt), ct);
    [HttpPost("{businessNeedId:guid}/activate")]
    public Task<BusinessNeedView> Activate(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new ActivateBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    [HttpPost("{businessNeedId:guid}/pause")]
    public Task<BusinessNeedView> Pause(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new PauseBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    [HttpPost("{businessNeedId:guid}/close")]
    public Task<BusinessNeedView> Close(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new CloseBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    /// <summary>Deletes a draft; a published post is closed instead.</summary>
    [HttpDelete("{businessNeedId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid companyId, Guid businessNeedId, [FromQuery] long expectedVersion, CancellationToken ct)
    {
        await sender.Send(new DeleteBusinessNeedCommand(companyId, businessNeedId, expectedVersion), ct);
        return NoContent();
    }
    [HttpGet]
    public Task<PagedResult<BusinessNeedView>> GetMine(Guid companyId, [FromQuery] string? status, [FromQuery] string? needType,
        [FromQuery] string? keyword, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] Guid? productCategoryId = null) =>
        sender.Send(new GetMyBusinessNeedsQuery(companyId, status, needType, keyword, page, pageSize, productCategoryId), ct);
    [HttpGet("{businessNeedId:guid}")]
    public Task<BusinessNeedView> Get(Guid companyId, Guid businessNeedId, CancellationToken ct) =>
        sender.Send(new GetBusinessNeedQuery(businessNeedId, OwnerCompanyId: companyId), ct);
}

[ApiController]
[Authorize]
[Route("api/tenants/{tenantId:guid}/b2b/needs")]
public sealed class BusinessNeedDiscoveryController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BusinessNeedView>> Search(Guid tenantId, [FromQuery] string? keyword, [FromQuery] string? needType,
        [FromQuery] Guid? companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] Guid? productCategoryId = null) =>
        sender.Send(new SearchBusinessNeedsQuery(tenantId, keyword, needType, companyId, page, pageSize, productCategoryId), ct);
    [HttpGet("{businessNeedId:guid}")]
    public Task<BusinessNeedView> Get(Guid tenantId, Guid businessNeedId, CancellationToken ct) =>
        sender.Send(new GetBusinessNeedQuery(businessNeedId, TenantId: tenantId), ct);
}
