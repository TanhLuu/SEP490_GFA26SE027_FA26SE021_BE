using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record BusinessNeedInput(
    [Required] string Title, [Required] string Description, [Required] string NeedType,
    DateTimeOffset? ValidFrom = null, DateTimeOffset? ValidUntil = null, IReadOnlyCollection<Guid>? AssociationScopeTenantIds = null)
{
    public BusinessNeedDetails ToDetails() => new(Title, Description, NeedType, ValidFrom, ValidUntil);
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateBusinessNeedInput(
    [Required] string Title, [Required] string Description, [Required] string NeedType,
    [Required, Range(0, long.MaxValue)] long? ExpectedVersion,
    DateTimeOffset? ValidFrom = null, DateTimeOffset? ValidUntil = null, IReadOnlyCollection<Guid>? AssociationScopeTenantIds = null)
{
    public BusinessNeedDetails ToDetails() => new(Title, Description, NeedType, ValidFrom, ValidUntil);
}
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
        var need = await sender.Send(new CreateBusinessNeedCommand(companyId, input.ToDetails(), input.AssociationScopeTenantIds ?? []), ct);
        return CreatedAtAction(nameof(Get), new { companyId, businessNeedId = need.BusinessNeedId }, need);
    }
    [HttpPut("{businessNeedId:guid}")]
    [ProducesResponseType(typeof(BusinessNeedView), 200)]
    public Task<BusinessNeedView> Update(Guid companyId, Guid businessNeedId, UpdateBusinessNeedInput input, CancellationToken ct) =>
        sender.Send(new UpdateBusinessNeedCommand(companyId, businessNeedId, input.ToDetails(), input.AssociationScopeTenantIds ?? [], input.ExpectedVersion!.Value), ct);
    [HttpPost("{businessNeedId:guid}/activate")]
    public Task<BusinessNeedView> Activate(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new ActivateBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    [HttpPost("{businessNeedId:guid}/pause")]
    public Task<BusinessNeedView> Pause(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new PauseBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    [HttpPost("{businessNeedId:guid}/close")]
    public Task<BusinessNeedView> Close(Guid companyId, Guid businessNeedId, BusinessNeedVersionInput input, CancellationToken ct) =>
        sender.Send(new CloseBusinessNeedCommand(companyId, businessNeedId, input.ExpectedVersion!.Value), ct);
    [HttpGet]
    public Task<PagedResult<BusinessNeedView>> GetMine(Guid companyId, [FromQuery] string? status, [FromQuery] string? needType,
        [FromQuery] string? keyword, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetMyBusinessNeedsQuery(companyId, status, needType, keyword, page, pageSize), ct);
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
        [FromQuery] Guid? companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new SearchBusinessNeedsQuery(tenantId, keyword, needType, companyId, page, pageSize), ct);
    [HttpGet("{businessNeedId:guid}")]
    public Task<BusinessNeedView> Get(Guid tenantId, Guid businessNeedId, CancellationToken ct) =>
        sender.Send(new GetBusinessNeedQuery(businessNeedId, TenantId: tenantId), ct);
}
