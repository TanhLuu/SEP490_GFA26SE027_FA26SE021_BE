using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.RescheduleMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.RescheduleMeeting;

/// <summary>
/// A participant may reschedule an active meeting on a connected pair before it starts; changed time resets
/// the other participants' consent, while identical time, version conflicts, terminal states and missing
/// participant identity are rejected without changing the confirmed meeting.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RescheduleMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private MeetingParticipant _invitee = null!;

    private Meeting Confirmed(ConnectionStatus connectionStatus = ConnectionStatus.CONNECTED)
    {
        var connection = _w.Connection(connectionStatus);
        var owner = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, owner, "Họp giao thương", null, "ONLINE", null,
            "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        meeting.Status = MeetingStatus.CONFIRMED;
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, owner, TestData.T0));
        _invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, Guid.NewGuid(), TestData.T0);
        _w.Meetings.Participants.Add(_invitee);
        return meeting;
    }

    private Task<MeetingView> Reschedule(Meeting meeting, DateTimeOffset start, DateTimeOffset? end = null,
        long? version = null, Guid? company = null) =>
        new RescheduleMeetingCommandHandler(_w.Meetings, _w.Work, _w.Actor, _w.Clock, _w.MeetingActions())
            .Handle(new(company ?? _w.A, meeting.MeetingId, version ?? meeting.Version, start, end ?? start.AddHours(1)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task NewTimeNeedsAcceptanceAgain()
    {
        var meeting = Confirmed();
        var start = TestData.T0.AddDays(2);

        var view = await Reschedule(meeting, start);

        Assert.Equal(("PROPOSED", start, start.AddHours(1), 1L), (view.Status, view.StartsAt, view.EndsAt, view.Version));
        var proposer = _w.Meetings.Participants.Single(p => p.CompanyId == _w.A);
        Assert.Equal((MeetingResponseStatus.ACCEPTED, (DateTimeOffset?)TestData.T0), (proposer.ResponseStatus, proposer.RespondedAt));
        Assert.Equal((MeetingResponseStatus.PENDING, (DateTimeOffset?)null), (_invitee.ResponseStatus, _invitee.RespondedAt));
        Assert.Equal("RESCHEDULED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingRescheduled.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task IdenticalTimeIsRejectedAndConfirmationIsPreserved()
    {
        var meeting = Confirmed();

        await Expect.Failure(() => Reschedule(meeting, meeting.StartsAt, meeting.EndsAt), "MEETING_TIME_UNCHANGED", 409);

        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.Equal(MeetingResponseStatus.ACCEPTED, _invitee.ResponseStatus);
        Assert.Empty(_w.Meetings.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MeetingThatAlreadyStartedCannotBeRescheduled()
    {
        var meeting = Confirmed();
        _w.Clock.UtcNow = meeting.StartsAt;

        await Expect.Failure(() => Reschedule(meeting, meeting.StartsAt.AddDays(1)), "MEETING_ALREADY_STARTED", 409);

        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.Equal(MeetingResponseStatus.ACCEPTED, _invitee.ResponseStatus);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedConnectionPreventsReschedule()
    {
        var meeting = Confirmed(ConnectionStatus.CLOSED);

        await Expect.Failure(() => Reschedule(meeting, TestData.T0.AddDays(2)), "MEETING_CONNECTED_CONNECTION_REQUIRED", 409);

        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.Empty(_w.Meetings.History);
    }
}
