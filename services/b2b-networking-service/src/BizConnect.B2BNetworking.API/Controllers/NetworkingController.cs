using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record IntroductionInput(Guid FromCompanyId, Guid ToCompanyId, Guid? BusinessNeedId = null,
    Guid? TradeOpportunityId = null, string? Message = null);
public sealed record BusinessIntroductionInput(Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, Guid? TradeOpportunityId = null, string? Message = null);
public sealed record ConnectionRequestInput(Guid TargetCompanyId, Guid TenantId, [Required] string SourceType,
    Guid? SourceRefId = null, string? Reason = null);
public sealed record ConnectionTransitionInput([Required, Range(0, long.MaxValue)] long? ExpectedVersion, string? Reason = null);

[ApiController, Authorize, Route("api/tenants/{tenantId:guid}/b2b/introductions")]
public sealed class AssociationIntroductionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<IntroductionView>> List(Guid tenantId, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetSentIntroductionsQuery(tenantId, status, page, pageSize), ct);

    [HttpPost]
    public async Task<ActionResult<IntroductionView>> Send(Guid tenantId, IntroductionInput input, CancellationToken ct)
    {
        var result = await sender.Send(new SendAssociationIntroductionCommand(tenantId, input.FromCompanyId, input.ToCompanyId,
            input.BusinessNeedId, input.TradeOpportunityId, input.Message), ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/introductions")]
public sealed class BusinessIntroductionsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<IntroductionView>> Send(Guid companyId, BusinessIntroductionInput input, CancellationToken ct)
    {
        var result = await sender.Send(new SendBusinessIntroductionCommand(companyId, input.TenantId, input.FromCompanyId,
            input.ToCompanyId, input.BusinessNeedId, input.TradeOpportunityId, input.Message), ct);
        return CreatedAtAction(nameof(Get), new { companyId, id = result.IntroductionId }, result);
    }
    [HttpGet]
    public Task<PagedResult<IntroductionView>> List(Guid companyId, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetIntroductionsQuery(companyId, status, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<IntroductionView> Get(Guid companyId, Guid id, CancellationToken ct) => sender.Send(new GetIntroductionQuery(companyId, id), ct);
    [HttpPost("{id:guid}/accept")]
    public Task<IntroductionView> Accept(Guid companyId, Guid id, CancellationToken ct) => sender.Send(new AcceptBusinessIntroductionCommand(companyId, id), ct);
    [HttpPost("{id:guid}/decline")]
    public Task<IntroductionView> Decline(Guid companyId, Guid id, CancellationToken ct) => sender.Send(new DeclineBusinessIntroductionCommand(companyId, id), ct);
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/connections")]
public sealed class ConnectionsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public Task<ConnectionView> CreateRequest(Guid companyId, ConnectionRequestInput input, CancellationToken ct) =>
        sender.Send(new RequestConnectionCommand(companyId, input.TargetCompanyId, input.TenantId, input.SourceType, input.SourceRefId, input.Reason), ct);
    [HttpGet]
    public Task<PagedResult<ConnectionView>> List(Guid companyId, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetConnectionsQuery(companyId, status, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<ConnectionDetailView> Get(Guid companyId, Guid id, int contextPage = 1, int contextPageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetConnectionQuery(companyId, id, contextPage, contextPageSize), ct);
    [HttpGet("{id:guid}/history")]
    public Task<PagedResult<ConnectionHistoryView>> History(Guid companyId, Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetConnectionHistoryQuery(companyId, id, page, pageSize), ct);
    [HttpPost("{id:guid}/accept")]
    public Task<ConnectionView> Accept(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new AcceptConnectionCommand(companyId, id, input.ExpectedVersion!.Value, input.Reason), ct);
    [HttpPost("{id:guid}/decline")]
    public Task<ConnectionView> Decline(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new DeclineConnectionCommand(companyId, id, input.ExpectedVersion!.Value, input.Reason), ct);
    [HttpPost("{id:guid}/close")]
    public Task<ConnectionView> Close(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new CloseConnectionCommand(companyId, id, input.ExpectedVersion!.Value, input.Reason), ct);
    [HttpPost("{id:guid}/block")]
    public Task<ConnectionView> Block(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new BlockConnectionCommand(companyId, id, input.ExpectedVersion!.Value, input.Reason), ct);
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/interactions")]
public sealed class InteractionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InteractionView>> List(Guid companyId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetB2BInteractionHistoryQuery(companyId, page, pageSize), ct);
}
