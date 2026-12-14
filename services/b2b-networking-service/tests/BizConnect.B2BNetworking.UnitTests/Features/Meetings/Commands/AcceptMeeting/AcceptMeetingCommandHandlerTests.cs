using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.AcceptMeeting;

public sealed class AcceptMeetingCommandHandlerTests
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
    public async Task AcceptConfirmsMeeting()
    {
        var (meeting, _) = ProposedToB();

        var view = await new AcceptMeetingCommandHandler(_w.MeetingActions()).Handle(new AcceptMeetingCommand(_w.B, meeting.MeetingId, meeting.Version), default);

        Assert.Equal("CONFIRMED", view.Status);
        Assert.Single(_w.Meetings.History);
    }

    [Fact]
    public async Task StaleVersionCannotAcceptANewTime()
    {
        var (meeting, invitee) = ProposedToB();
        var version = meeting.Version++;
        var failure = await Assert.ThrowsAsync<RequestFailure>(() =>
            new AcceptMeetingCommandHandler(_w.MeetingActions()).Handle(new(_w.B, meeting.MeetingId, version), default));
        Assert.Equal("MEETING_VERSION_CONFLICT", failure.Code);
        Assert.Null(invitee.RespondedAt);
        Assert.Empty(_w.Meetings.History);
    }
}
