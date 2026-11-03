using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AddMeetingParticipant;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CompleteMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.DeclineMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.RescheduleMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetConnectionParticipants;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetingHistory;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record CreateMeetingInput([Required, MaxLength(250)] string Title, string? Description, [Required] string MeetingType,
    string? LocationText, string? MeetingUrl, DateTimeOffset StartsAt, DateTimeOffset EndsAt, [Required] IReadOnlyList<ParticipantIdentity> InvitedParticipants, Guid? TenantId = null);
public sealed record RescheduleMeetingInput([Required] long? ExpectedVersion, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
public sealed record MeetingVersionInput([Required] long? ExpectedVersion);
public sealed record AddMeetingParticipantInput(Guid CompanyId, Guid AccountId);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b")]
public sealed class MeetingsController(ISender sender) : ControllerBase
{
    [HttpGet("connections/{connectionId:guid}/participants")]
    public Task<IReadOnlyList<CompanyRepresentative>> Participants(Guid companyId, Guid connectionId, CancellationToken ct) =>
        sender.Send(new GetConnectionParticipantsQuery(companyId, connectionId), ct);
    [HttpPost("connections/{connectionId:guid}/meetings")]
    public async Task<ActionResult<MeetingView>> Create(Guid companyId, Guid connectionId, CreateMeetingInput input, CancellationToken ct)
    {
        var result = await sender.Send(new CreateMeetingCommand(companyId, connectionId, input.Title, input.Description,
            input.MeetingType, input.LocationText, input.MeetingUrl, input.StartsAt, input.EndsAt, input.InvitedParticipants, input.TenantId), ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
    [HttpGet("meetings")]
    public Task<PagedResult<MeetingView>> List(Guid companyId, string? status = null, DateTimeOffset? from = null,
        DateTimeOffset? to = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetMeetingsQuery(companyId, status, from, to, page, pageSize), ct);
    [HttpGet("meetings/{meetingId:guid}")]
    public Task<MeetingDetailView> Get(Guid companyId, Guid meetingId, CancellationToken ct) =>
        sender.Send(new GetMeetingQuery(companyId, meetingId), ct);
    [HttpGet("meetings/{meetingId:guid}/history")]
    public Task<PagedResult<MeetingHistoryView>> History(Guid companyId, Guid meetingId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetMeetingHistoryQuery(companyId, meetingId, page, pageSize), ct);
    [HttpPost("meetings/{meetingId:guid}/accept")]
    public Task<MeetingView> Accept(Guid companyId, Guid meetingId, CancellationToken ct) => sender.Send(new AcceptMeetingCommand(companyId, meetingId), ct);
    [HttpPost("meetings/{meetingId:guid}/decline")]
    public Task<MeetingView> Decline(Guid companyId, Guid meetingId, CancellationToken ct) => sender.Send(new DeclineMeetingCommand(companyId, meetingId), ct);
    [HttpPost("meetings/{meetingId:guid}/reschedule")]
    public Task<MeetingView> Reschedule(Guid companyId, Guid meetingId, RescheduleMeetingInput input, CancellationToken ct) =>
        sender.Send(new RescheduleMeetingCommand(companyId, meetingId, input.ExpectedVersion!.Value, input.StartsAt, input.EndsAt), ct);
    [HttpPost("meetings/{meetingId:guid}/cancel")]
    public Task<MeetingView> Cancel(Guid companyId, Guid meetingId, MeetingVersionInput input, CancellationToken ct) =>
        sender.Send(new CancelMeetingCommand(companyId, meetingId, input.ExpectedVersion!.Value), ct);
    [HttpPost("meetings/{meetingId:guid}/complete")]
    public Task<MeetingView> Complete(Guid companyId, Guid meetingId, MeetingVersionInput input, CancellationToken ct) =>
        sender.Send(new CompleteMeetingCommand(companyId, meetingId, input.ExpectedVersion!.Value), ct);
    [HttpPost("meetings/{meetingId:guid}/participants")]
    public Task<MeetingView> AddParticipant(Guid companyId, Guid meetingId, AddMeetingParticipantInput input, CancellationToken ct) =>
        sender.Send(new AddMeetingParticipantCommand(companyId, meetingId, input.CompanyId, input.AccountId), ct);
}

