using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.SendBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetB2BInteractionHistory;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroductions;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application.Features.Networking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record BusinessIntroductionInput(Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, string? Message = null);
public sealed record ConnectionRequestInput(Guid TargetCompanyId, Guid TenantId, [Required] string SourceType,
    Guid? SourceRefId = null, string? Reason = null);
public sealed record ConnectionTransitionInput([Required, Range(0, long.MaxValue)] long? ExpectedVersion);

[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/introductions")]
public sealed class BusinessIntroductionsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<IntroductionView>> Send(Guid companyId, BusinessIntroductionInput input, CancellationToken ct)
    {
        var result = await sender.Send(new SendBusinessIntroductionCommand(companyId, input.TenantId, input.FromCompanyId,
            input.ToCompanyId, input.BusinessNeedId, input.Message), ct);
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
    public Task<PagedResult<ConnectionView>> List(Guid companyId, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default, string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false) =>
        sender.Send(new GetConnectionsQuery(companyId, status, page, pageSize, direction, keyword, tenantId, messaging), ct);
    [HttpGet("{id:guid}")]
    public Task<ConnectionDetailView> Get(Guid companyId, Guid id, int contextPage = 1, int contextPageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetConnectionQuery(companyId, id, contextPage, contextPageSize), ct);
    [HttpPost("{id:guid}/accept")]
    public Task<ConnectionView> Accept(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new AcceptConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
    [HttpPost("{id:guid}/decline")]
    public Task<ConnectionView> Decline(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new DeclineConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
    [HttpPost("{id:guid}/close")]
    public Task<ConnectionView> Close(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new CloseConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
    [HttpPost("{id:guid}/block")]
    public Task<ConnectionView> Block(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new BlockConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
    [HttpPost("{id:guid}/withdraw")]
    public Task<ConnectionView> Withdraw(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new WithdrawConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
    [HttpPost("{id:guid}/unblock")]
    public Task<ConnectionView> Unblock(Guid companyId, Guid id, ConnectionTransitionInput input, CancellationToken ct) =>
        sender.Send(new UnblockConnectionCommand(companyId, id, input.ExpectedVersion!.Value), ct);
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/interactions")]
public sealed class InteractionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InteractionView>> List(Guid companyId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetB2BInteractionHistoryQuery(companyId, page, pageSize), ct);
}
