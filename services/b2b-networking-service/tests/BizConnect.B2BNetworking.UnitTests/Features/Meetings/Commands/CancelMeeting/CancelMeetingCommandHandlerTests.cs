using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CancelMeeting;

/// <summary>
/// Closing a meeting before it starts cancels the proposal. Rejecting a pending invitation is recorded as a
/// decline and refunds the proposer's allowance; withdrawing own proposal or cancelling an accepted meeting keeps
/// the allowance used. Started and terminal meetings cannot be cancelled.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private (Meeting Meeting, MeetingParticipant Invitee) ProposedToB(Guid? tenant = null)
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var creator = _w.Actor.AccountId!.Value;
        var meeting = MeetingRules.Create(connection.ConnectionId, creator, "Họp giao thương", null, "ONLINE", null,
            "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        meeting.TenantId = tenant;
        _w.Meetings.Meetings.Add(meeting);
        _w.Meetings.Participants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, _w.A, creator, TestData.T0));
        _w.ActAs(_w.B);
        var invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _w.B, _w.Actor.AccountId!.Value);
        _w.Meetings.Participants.Add(invitee);
        return (meeting, invitee);
    }

    private Task<MeetingView> Cancel(Meeting meeting, Guid? company = null, long? version = null) =>
        new CancelMeetingCommandHandler(_w.MeetingActions())
            .Handle(new CancelMeetingCommand(company ?? _w.Actor.CompanyId!.Value, meeting.MeetingId, version ?? meeting.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DecliningPendingProposalRefundsProposerAllowance()
    {
        var tenant = Guid.NewGuid();
        var (meeting, _) = ProposedToB(tenant);

        var view = await Cancel(meeting);

        Assert.Equal(("CANCELLED", 1L), (view.Status, view.Version));
        var history = Assert.Single(_w.Meetings.History);
        Assert.Equal("DECLINED", history.EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingDeclined.v1", _w.Outbox.Types);
        var released = Assert.Single(_w.Benefits.Released);
        Assert.Equal((tenant, _w.A, "B2B_MEETING_REQUEST", $"meeting-declined:{meeting.MeetingId:N}", meeting.MeetingId.ToString("N")),
            (released.TenantId, released.CompanyId, released.BenefitCode, released.IdempotencyKey, released.SourceReference));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ProposerWithdrawingOwnProposalKeepsAllowanceUsed()
    {
        var proposer = _w.Actor;
        var (meeting, _) = ProposedToB(Guid.NewGuid());
        _w.Actor = proposer;

        var view = await Cancel(meeting);

        Assert.Equal("CANCELLED", view.Status);
        Assert.Equal("CANCELLED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingCancelled.v1", _w.Outbox.Types);
        Assert.Empty(_w.Benefits.Released);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task CancellingAcceptedMeetingKeepsAllowanceUsed()
    {
        var (meeting, invitee) = ProposedToB(Guid.NewGuid());
        invitee.Respond(invitee.AccountId, true, TestData.T0);
        meeting.Status = MeetingStatus.CONFIRMED;

        await Cancel(meeting);

        Assert.Equal("CANCELLED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Empty(_w.Benefits.Released);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MeetingThatAlreadyStartedCannotBeCancelled()
    {
        var (meeting, _) = ProposedToB(Guid.NewGuid());
        _w.Clock.UtcNow = meeting.StartsAt;

        await Expect.Failure(() => Cancel(meeting), "MEETING_ALREADY_STARTED", 409);

        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
        Assert.Empty(_w.Meetings.History);
        Assert.Empty(_w.Outbox.Messages);
        Assert.Empty(_w.Benefits.Released);
    }
}
