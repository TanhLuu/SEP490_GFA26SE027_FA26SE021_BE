using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands;

public sealed class MeetingCommandTests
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

    // FN-040-02 Accept, decline or propose a reschedule
    [Fact, UnitCase("FN-040-02", "UTCID03", "N", Pre = "Meeting tomorrow proposed by A; B invited", Input = "B accepts", Return = "Meeting CONFIRMED; history recorded")]
    public async Task FN040_02_UTCID03_AcceptConfirmsMeeting()
    {
        var (meeting, _) = ProposedToB();

        var view = await new AcceptMeetingCommandHandler(_w.MeetingActions()).Handle(new AcceptMeetingCommand(_w.B, meeting.MeetingId), default);

        Assert.Equal("CONFIRMED", view.Status);
        Assert.Single(_w.Meetings.History);
    }

    [Fact, UnitCase("FN-040-02", "UTCID04", "B", Pre = "Meeting proposed by A; B invited; the start time has come", Input = "B accepts",
        Return = "Still PROPOSED", Exception = "RequestFailure 409 MEETING_RESPONSE_WINDOW_ENDED")]
    public async Task FN040_02_UTCID04_AcceptingAtStartTimeIsRefused()
    {
        var (meeting, _) = ProposedToB();
        meeting.StartsAt = _w.Clock.UtcNow;

        var failure = await Assert.ThrowsAsync<RequestFailure>(() =>
            new AcceptMeetingCommandHandler(_w.MeetingActions()).Handle(new AcceptMeetingCommand(_w.B, meeting.MeetingId), default));

        Assert.Equal("MEETING_RESPONSE_WINDOW_ENDED", failure.Code);
        Assert.Equal("PROPOSED", MeetingView.From(meeting).Status);
    }

    // FN-040-03 Cancel or complete a meeting
    [Fact, UnitCase("FN-040-03", "UTCID01", "N", Pre = "Meeting PROPOSED (version 0)", Input = "cancel", Return = "CANCELLED; MeetingCancelled event")]
    public async Task FN040_03_UTCID01_CancelsMeeting()
    {
        var (meeting, _) = ProposedToB();

        var view = await new CancelMeetingCommandHandler(_w.MeetingActions()).Handle(new CancelMeetingCommand(_w.B, meeting.MeetingId, 0), default);

        Assert.Equal("CANCELLED", view.Status);
        Assert.NotEmpty(_w.Outbox.Messages);
    }

    [Fact, UnitCase("FN-040-02", "UTCID06", "A", Pre = "Meeting proposed by A; B invited", Input = "A accepts its own proposal", Return = "Still PROPOSED",
        Exception = "RequestFailure MEETING_RESPONSE_CONFLICT")]
    public Task FN040_02_UTCID06_ProposerCannotAcceptOwnProposal()
    {
        var proposer = _w.Actor;
        var (meeting, _) = ProposedToB();
        _w.Actor = proposer;
        return Expect.Failure(() => new AcceptMeetingCommandHandler(_w.MeetingActions()).Handle(new AcceptMeetingCommand(_w.A, meeting.MeetingId), default), "MEETING_RESPONSE_CONFLICT");
    }
}
