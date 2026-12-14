using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.RescheduleMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.RescheduleMeeting;

public sealed class RescheduleMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private MeetingParticipant _invitee = null!;

    /// <summary>Confirmed meeting tomorrow proposed by A's owner (the caller), B's owner accepted.</summary>
    private Meeting Confirmed()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var owner = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, owner, "Họp giao thương", null, "ONLINE", null, "https://meet.com/xyz",
            TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        meeting.Status = MeetingStatus.CONFIRMED;
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, owner, TestData.T0));
        _invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, Guid.NewGuid(), TestData.T0);
        _w.Meetings.Participants.Add(_invitee);
        return meeting;
    }

    private Task<MeetingView> Reschedule(Meeting meeting, DateTimeOffset start, Guid? company = null) =>
        new RescheduleMeetingCommandHandler(_w.Meetings, _w.Work, _w.Actor, _w.Clock, _w.MeetingActions())
            .Handle(new(company ?? _w.A, meeting.MeetingId, meeting.Version, start, start.AddHours(1)), default);

    [Fact]
    public async Task NewTimeNeedsAcceptanceAgain()
    {
        var meeting = Confirmed();
        var start = TestData.T0.AddDays(2);

        var view = await Reschedule(meeting, start);

        Assert.Equal(("PROPOSED", start), (view.Status, view.StartsAt));
        Assert.Null(_invitee.RespondedAt);
        Assert.Equal("RESCHEDULED", Assert.Single(_w.Meetings.History).EventType);
    }

    [Fact]
    public Task PastTimeIsRejected() => Assert.ThrowsAsync<Application.Common.RequestFailure>(() => Reschedule(Confirmed(), TestData.T0.AddDays(-1)));

    [Theory]
    [InlineData(false, "MEETING_TIME_UNCHANGED")]
    [InlineData(true, "MEETING_ALREADY_STARTED")]
    public async Task InvalidChangePreservesConfirmation(bool started, string code)
    {
        var meeting = Confirmed();
        if (started) _w.Clock.UtcNow = meeting.StartsAt;
        var failure = await Assert.ThrowsAsync<Application.Common.RequestFailure>(() => Reschedule(meeting,
            started ? meeting.StartsAt.AddDays(1) : meeting.StartsAt));
        Assert.Equal(code, failure.Code);
        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.NotNull(_invitee.RespondedAt);
    }
}
