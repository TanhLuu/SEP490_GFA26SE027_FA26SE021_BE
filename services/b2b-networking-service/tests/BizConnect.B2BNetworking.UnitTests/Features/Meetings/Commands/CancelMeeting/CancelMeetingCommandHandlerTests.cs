using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CancelMeeting;

public sealed class CancelMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    /// <summary>Meeting tomorrow proposed by A's owner, with B's owner invited; the caller becomes B's owner.</summary>
    private (Meeting Meeting, MeetingParticipant Invitee) ProposedToB()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var creator = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, creator, "Họp giao thương", null, "ONLINE", null, "https://meet.com/xyz",
            TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, creator, TestData.T0));
        var invitee = _w.ActAs(_w.B);
        var participant = MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, invitee.AccountId!.Value);
        _w.Meetings.Participants.Add(participant);
        return (meeting, participant);
    }

    [Fact]
    public async Task CancelsMeeting()
    {
        var (meeting, _) = ProposedToB();

        var view = await new CancelMeetingCommandHandler(_w.MeetingActions()).Handle(new CancelMeetingCommand(_w.B, meeting.MeetingId, 0), default);

        Assert.Equal("CANCELLED", view.Status);
        Assert.NotEmpty(_w.Outbox.Messages);
    }

    [Fact]
    public async Task DecliningAProposalGivesTheProposerItsMeetingAllowanceBack()
    {
        var (meeting, _) = ProposedToB();
        var tenant = Guid.NewGuid();
        meeting.TenantId = tenant;

        var view = await new CancelMeetingCommandHandler(_w.MeetingActions()).Handle(new CancelMeetingCommand(_w.B, meeting.MeetingId, 0), default);

        Assert.Equal("CANCELLED", view.Status);
        Assert.Equal("DECLINED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingDeclined.v1", _w.Outbox.Types);
        var released = Assert.Single(_w.Benefits.Released);
        Assert.Equal((tenant, _w.A, "B2B_MEETING_REQUEST", meeting.MeetingId.ToString("N")),
            (released.TenantId, released.CompanyId, released.BenefitCode, released.SourceReference));
    }

    [Fact]
    public async Task CancellingAfterAcceptingKeepsTheAllowanceUsed()
    {
        var (meeting, invitee) = ProposedToB();
        meeting.TenantId = Guid.NewGuid();
        invitee.Respond(invitee.AccountId, true, TestData.T0);
        meeting.Status = MeetingStatus.CONFIRMED;

        await new CancelMeetingCommandHandler(_w.MeetingActions()).Handle(new CancelMeetingCommand(_w.B, meeting.MeetingId, 0), default);

        Assert.Equal("CANCELLED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Empty(_w.Benefits.Released);
    }

    [Fact]
    public async Task WithdrawingOwnProposalKeepsTheAllowanceUsed()
    {
        var proposer = _w.Actor;
        var (meeting, _) = ProposedToB();
        meeting.TenantId = Guid.NewGuid();
        _w.Actor = proposer;

        await new CancelMeetingCommandHandler(_w.MeetingActions()).Handle(new CancelMeetingCommand(_w.A, meeting.MeetingId, 0), default);

        Assert.Equal("CANCELLED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Empty(_w.Benefits.Released);
    }
}
