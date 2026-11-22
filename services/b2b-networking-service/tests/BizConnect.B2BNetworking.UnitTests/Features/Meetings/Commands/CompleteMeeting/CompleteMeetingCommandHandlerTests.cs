using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CompleteMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CompleteMeeting;

public sealed class CompleteMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    /// <summary>Meeting tomorrow between A's owner (the caller) and B's owner, already confirmed when <paramref name="confirmed"/>.</summary>
    private Meeting Tomorrow(bool confirmed = true)
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var owner = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, owner, "Họp giao thương", null, "ONLINE", null, "https://meet.com/xyz",
            TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        if (confirmed) meeting.Status = MeetingStatus.CONFIRMED;
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, owner, TestData.T0));
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, Guid.NewGuid()));
        return meeting;
    }

    private Task<MeetingView> Complete(Meeting meeting) =>
        new CompleteMeetingCommandHandler(_w.MeetingActions()).Handle(new(_w.A, meeting.MeetingId, meeting.Version), default);

    [Fact]
    public async Task ParticipantCompletesAfterStart()
    {
        var meeting = Tomorrow();
        _w.Clock.UtcNow = meeting.StartsAt.AddMinutes(30);

        Assert.Equal("COMPLETED", (await Complete(meeting)).Status);
        Assert.Single(_w.Meetings.History);
    }

    [Fact]
    public Task MeetingNotStartedCannotComplete() => Expect.Failure(() => Complete(Tomorrow()), "MEETING_COMPLETION_NOT_ALLOWED");

    [Fact]
    public Task UnconfirmedMeetingCannotComplete()
    {
        var meeting = Tomorrow(confirmed: false);
        _w.Clock.UtcNow = meeting.StartsAt.AddMinutes(30);
        return Expect.Failure(() => Complete(meeting), "MEETING_COMPLETION_NOT_ALLOWED");
    }
}
