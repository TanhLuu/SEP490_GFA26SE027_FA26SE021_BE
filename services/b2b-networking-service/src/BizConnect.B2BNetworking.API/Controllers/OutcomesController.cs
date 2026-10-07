using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Outcomes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record ReportOutcomeInput([Required] string OutcomeType, string? Summary = null);
public sealed record RespondToOutcomeInput([Required] string Status, string? Comment = null);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b")]
public sealed class OutcomesController(ISender sender) : ControllerBase
{
    [HttpPost("connections/{connectionId:guid}/outcomes")]
    public async Task<ActionResult<OutcomeView>> Report(Guid companyId, Guid connectionId, ReportOutcomeInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new ReportConnectionOutcomeCommand(companyId, connectionId, input.OutcomeType, input.Summary), ct));
    [HttpGet("connections/{connectionId:guid}/outcomes")]
    public Task<PagedResult<OutcomeView>> List(Guid companyId, Guid connectionId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetConnectionOutcomesQuery(companyId, connectionId, page, pageSize), ct);
    [HttpGet("outcomes/{outcomeId:guid}")]
    public Task<OutcomeView> Get(Guid companyId, Guid outcomeId, CancellationToken ct) => sender.Send(new GetConnectionOutcomeQuery(companyId, outcomeId), ct);
    [HttpPost("outcomes/{outcomeId:guid}/responses")]
    public async Task<ActionResult<OutcomeConfirmationView>> Respond(Guid companyId, Guid outcomeId, RespondToOutcomeInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new RespondToOutcomeCommand(companyId, outcomeId, input.Status, input.Comment), ct));
}

