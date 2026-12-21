using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CompleteMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CompleteMeeting;

/// <summary>
/// A participant account of either meeting company may complete a confirmed meeting only at or after its end
/// time. Proposed, cancelled, non-participant, stale, unknown-company or early completions leave state unchanged.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CompleteMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Meeting Seed(MeetingStatus status = MeetingStatus.CONFIRMED)
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var owner = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, owner, "Họp giao thương", null, "ONLINE", null,
            "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        meeting.Status = status;
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, owner, TestData.T0));
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, Guid.NewGuid(), TestData.T0));
        return meeting;
    }

    private Task<MeetingView> Complete(Meeting meeting, Guid? company = null, long? version = null) =>
        new CompleteMeetingCommandHandler(_w.MeetingActions())
            .Handle(new CompleteMeetingCommand(company ?? _w.A, meeting.MeetingId, version ?? meeting.Version), default);

    [Trait("Type", "B")]
    [Fact]
    public async Task ParticipantCompletesAtEndBoundary()
    {
        var meeting = Seed();
        _w.Clock.UtcNow = meeting.EndsAt;

        var view = await Complete(meeting);

        Assert.Equal(("COMPLETED", 1L), (view.Status, view.Version));
        var history = Assert.Single(_w.Meetings.History);
        Assert.Equal("COMPLETED", history.EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingCompleted.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CannotCompleteBeforeEndTime()
    {
        var meeting = Seed();
        _w.Clock.UtcNow = meeting.EndsAt.AddSeconds(-1);

        await Expect.Failure(() => Complete(meeting), "MEETING_COMPLETION_NOT_ALLOWED", 409);

        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.Empty(_w.Meetings.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AccountOutsideParticipantsCannotComplete()
    {
        var meeting = Seed();
        _w.Clock.UtcNow = meeting.EndsAt;
        _w.Actor = new TestActor { AccountId = Guid.NewGuid(), CompanyId = _w.A };

        await Expect.Failure(() => Complete(meeting), "MEETING_OWN_PARTICIPANT_REQUIRED", 403);

        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
        Assert.Empty(_w.Meetings.History);
    }
}
