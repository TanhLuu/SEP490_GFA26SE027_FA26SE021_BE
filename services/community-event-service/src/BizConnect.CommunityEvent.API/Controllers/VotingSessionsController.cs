using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.OpenVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CloseVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.TakeVoterList;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CastVote;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSessions;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetAvailableVotingSessions;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetPublishedVotingResults;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/voting-sessions")]
public sealed class VotingSessionsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(VotingDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<VotingDto>> Create(Guid tenantId, VotingWriteRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateVotingSessionCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, sessionId = result.VotingSessionId }, result);
    }

    [HttpGet]
    public Task<PageResult<VotingSummary>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null) => sender.Send(new GetVotingSessionsQuery(tenantId, new PageRequest(page, pageSize), status), ct);
    [HttpGet("{sessionId:guid}")]
    public Task<VotingDto> Get(Guid tenantId, Guid sessionId, CancellationToken ct) => sender.Send(new GetVotingSessionQuery(tenantId, sessionId), ct);
    [HttpPut("{sessionId:guid}")]
    public Task<VotingDto> Update(Guid tenantId, Guid sessionId, VotingWriteRequest request, CancellationToken ct) => sender.Send(new UpdateVotingSessionCommand(tenantId, sessionId, request), ct);
    [HttpPost("{sessionId:guid}/open")]
    public Task<VotingDto> Open(Guid tenantId, Guid sessionId, VotingEligibilityRequest request, CancellationToken ct) => sender.Send(new OpenVotingSessionCommand(tenantId, sessionId, request), ct);
    [HttpPost("{sessionId:guid}/close")]
    public Task<VotingDto> Close(Guid tenantId, Guid sessionId, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] Application.Common.LifecycleReasonRequest? request, CancellationToken ct) => sender.Send(new CloseVotingSessionCommand(tenantId, sessionId, request?.Reason), ct);
    [HttpPost("{sessionId:guid}/cancel")]
    public Task<VotingDto> Cancel(Guid tenantId, Guid sessionId, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] Application.Common.LifecycleReasonRequest? request, CancellationToken ct) => sender.Send(new CancelVotingSessionCommand(tenantId, sessionId, request?.Reason), ct);
    /// <summary>Takes the voter list of a started session now (idempotent once taken); 409 VOTING_VOTER_LIST_NOT_DUE otherwise.</summary>
    [HttpPost("{sessionId:guid}/voter-list")]
    public Task<VotingDto> TakeVoterList(Guid tenantId, Guid sessionId, CancellationToken ct) => sender.Send(new TakeVoterListCommand(tenantId, sessionId), ct);
    [HttpGet("{sessionId:guid}/results")]
    public Task<VotingResults> Results(Guid tenantId, Guid sessionId, CancellationToken ct) => sender.Send(new GetVotingResultsQuery(tenantId, sessionId), ct);
    [HttpGet("{sessionId:guid}/participants")]
    public async Task<IActionResult> Participants(Guid tenantId, Guid sessionId, CancellationToken ct, int page = 1, int pageSize = 20, bool? hasVoted = null)
    {
        return Ok(await sender.Send(new BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants.GetVotingParticipantsQuery(tenantId, sessionId, new PageRequest(page, pageSize), hasVoted), ct));
    }

    [HttpGet("available")]
    public Task<PageResult<VotingSummary>> Available(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? view = null) => sender.Send(new GetAvailableVotingSessionsQuery(tenantId, new PageRequest(page, pageSize), view), ct);
    [HttpGet("{sessionId:guid}/participation")]
    public Task<VotingParticipationDto> Participation(Guid tenantId, Guid sessionId, CancellationToken ct) => sender.Send(new GetVotingParticipationQuery(tenantId, sessionId), ct);
    [HttpPost("{sessionId:guid}/votes")]
    public Task<VoteReceipt> Cast(Guid tenantId, Guid sessionId, CastVoteRequest request, CancellationToken ct) => sender.Send(new CastVoteCommand(tenantId, sessionId, request), ct);
    [HttpGet("{sessionId:guid}/published-results")]
    public Task<VotingResults> Published(Guid tenantId, Guid sessionId, CancellationToken ct) => sender.Send(new GetPublishedVotingResultsQuery(tenantId, sessionId), ct);
}
