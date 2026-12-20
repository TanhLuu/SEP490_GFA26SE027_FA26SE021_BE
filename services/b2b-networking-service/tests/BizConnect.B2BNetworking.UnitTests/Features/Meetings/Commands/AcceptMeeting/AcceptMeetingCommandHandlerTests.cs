using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.AcceptMeeting;

/// <summary>
/// Only the invited participant may accept a pending proposal before the meeting starts. Acceptance records the
/// own response and confirms the meeting once both companies accepted; repeats, stale versions, closed
/// connections and terminal meetings are rejected without side effects.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AcceptMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private (Meeting Meeting, MeetingParticipant Invitee) ProposedToB(ConnectionStatus connectionStatus = ConnectionStatus.CONNECTED)
    {
        var connection = _w.Connection(connectionStatus);
        var creator = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, creator, "Họp giao thương", null, "ONLINE", null,
            "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, creator, TestData.T0));
        _w.ActAs(_w.B);
        var invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, _w.Actor.AccountId!.Value);
        _w.Meetings.Participants.Add(invitee);
        return (meeting, invitee);
    }

    private Task<MeetingView> Accept(Meeting meeting, Guid? company = null, long? version = null) =>
        new AcceptMeetingCommandHandler(_w.MeetingActions())
            .Handle(new AcceptMeetingCommand(company ?? _w.B, meeting.MeetingId, version ?? meeting.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task InviteeAcceptsAndMeetingIsConfirmed()
    {
        var (meeting, invitee) = ProposedToB();

        var view = await Accept(meeting);

        Assert.Equal(("CONFIRMED", 1L), (view.Status, view.Version));
        Assert.Equal((MeetingResponseStatus.ACCEPTED, (DateTimeOffset?)TestData.T0), (invitee.ResponseStatus, invitee.RespondedAt));
        var history = Assert.Single(_w.Meetings.History);
        Assert.Equal("CONFIRMED", history.EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingConfirmed.v1", _w.Outbox.Types);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task InviteeCanAcceptJustBeforeStartBoundary()
    {
        var (meeting, _) = ProposedToB();
        _w.Clock.UtcNow = meeting.StartsAt.AddSeconds(-1);

        var view = await Accept(meeting);

        Assert.Equal("CONFIRMED", view.Status);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task ResponseWindowEndsAtStartTime()
    {
        var (meeting, invitee) = ProposedToB();
        _w.Clock.UtcNow = meeting.StartsAt;

        await Expect.Failure(() => Accept(meeting), "MEETING_RESPONSE_WINDOW_ENDED", 409);

        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
        Assert.Equal((MeetingResponseStatus.PENDING, (DateTimeOffset?)null), (invitee.ResponseStatus, invitee.RespondedAt));
        Assert.Empty(_w.Meetings.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var (meeting, invitee) = ProposedToB();
        var stale = meeting.Version;
        meeting.Version++;

        await Expect.Failure(() => Accept(meeting, version: stale), "MEETING_VERSION_CONFLICT", 409);

        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
        Assert.Equal((MeetingResponseStatus.PENDING, (DateTimeOffset?)null), (invitee.ResponseStatus, invitee.RespondedAt));
        Assert.Empty(_w.Meetings.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedConnectionPreventsAcceptance()
    {
        var (meeting, invitee) = ProposedToB(ConnectionStatus.CLOSED);

        await Expect.Failure(() => Accept(meeting), "MEETING_CONNECTED_CONNECTION_REQUIRED", 409);

        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
        Assert.Equal(MeetingResponseStatus.PENDING, invitee.ResponseStatus);
    }
}
