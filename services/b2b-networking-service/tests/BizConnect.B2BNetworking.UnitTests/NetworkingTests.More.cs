using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

/// <summary>Additional FN-036…042 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class NetworkingTests
{
    private static string Rule(Action action) => Assert.Throws<NetworkingRuleViolation>(action).Message;

    // FN-036-01
    [Fact, UnitCase("FN-036-01", "UTCID05", "N", Pre = "AI recommends a company no longer an eligible member", Input = "fresh context without that company",
        Return = "Empty list (stale candidate dropped)")]
    public void FN036_01_UTCID05_DroppedCandidate()
    {
        var tenant = Guid.NewGuid();
        var fresh = Context(tenant) with { Candidates = [] };
        Assert.Empty(MatchingResponseValidation.Validate(Context(tenant), fresh,
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 0.7, ScoreKind: "EMBEDDING_COSINE", MatchedPostId: PartnerPost, MatchedPostVersion: 2))).Items);
    }

    // FN-036-02
    [Fact, UnitCase("FN-036-02", "UTCID04", "A", Pre = "AI result", Input = "EMBEDDING_COSINE score 1.2 (above 1)",
        Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_02_UTCID04_CosineAboveOne()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal(502, Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 1.2, ScoreKind: "EMBEDDING_COSINE")))).Status);
    }

    [Fact, UnitCase("FN-036-02", "UTCID05", "A", Pre = "AI result", Input = "result for another tenant",
        Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_02_UTCID05_WrongTenant()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal("AI_MATCHING_INVALID_RESPONSE", Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(Guid.NewGuid(), new AiCompanyRecommendation(Partner, 1, 0.5)))).Code);
    }

    [Fact, UnitCase("FN-036-02", "UTCID06", "A", Pre = "AI result", Input = "score kind 'RANDOM'",
        Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_02_UTCID06_UnknownScoreKind()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal(502, Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(Context(tenant), Context(tenant),
            Result(tenant, new AiCompanyRecommendation(Partner, 1, 0.5, ScoreKind: "RANDOM")))).Status);
    }

    // FN-037-01
    [Fact, UnitCase("FN-037-01", "UTCID04", "A", Pre = "Introducer", Input = "introducer type 'ROBOT'",
        Return = "No introduction", Exception = "NetworkingRuleViolation INVALID_INTRODUCTION")]
    public void FN037_01_UTCID04_UnknownIntroducerType()
        => Assert.Equal("INVALID_INTRODUCTION", Rule(() => BusinessIntroductionRules.Send("ROBOT", Guid.NewGuid(), _a, _b, null, null, T0)));

    [Fact, UnitCase("FN-037-01", "UTCID05", "N", Pre = "Introducer", Input = "message='   ' (blank)",
        Return = "Introduction SENT without message")]
    public void FN037_01_UTCID05_BlankMessage()
        => Assert.Null(BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "   ", T0).Message);

    // FN-037-02
    [Fact, UnitCase("FN-037-02", "UTCID04", "N", Pre = "Introduction SENT to B", Input = "B declines",
        Return = "Status DECLINED")]
    public void FN037_02_UTCID04_Decline()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0);
        intro.Respond(_b, accept: false);
        Assert.Equal(IntroductionStatus.DECLINED, intro.Status);
    }

    [Fact, UnitCase("FN-037-02", "UTCID05", "A", Pre = "Introduction SENT to B", Input = "an unrelated company C responds",
        Return = "Status SENT", Exception = "NetworkingRuleViolation INTRODUCTION_RECIPIENT_REQUIRED")]
    public void FN037_02_UTCID05_ThirdParty()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _a, _b, null, "x", T0);
        Assert.Equal("INTRODUCTION_RECIPIENT_REQUIRED", Rule(() => intro.Respond(Guid.NewGuid(), true)));
        Assert.Equal(IntroductionStatus.SENT, intro.Status);
    }

    // FN-038-01
    [Fact, UnitCase("FN-038-01", "UTCID05", "A", Pre = "PENDING request from A", Input = "B tries to withdraw it",
        Return = "Status PENDING", Exception = "NetworkingRuleViolation CONNECTION_REQUESTER_REQUIRED")]
    public void FN038_01_UTCID05_RecipientWithdraws()
        => Assert.Equal("CONNECTION_REQUESTER_REQUIRED", Rule(() => ConnectionRules.Request(_a, _b, T0).Transition(_b, ConnectionStatus.CANCELLED, 0, T0)));

    [Fact, UnitCase("FN-038-01", "UTCID06", "A", Pre = "Connection source DIRECT", Input = "Context(tenant, 'DIRECT', reference=need id)",
        Return = "Refused", Exception = "NetworkingRuleViolation INVALID_CONNECTION_CONTEXT")]
    public void FN038_01_UTCID06_DirectWithReference()
        => Assert.Equal("INVALID_CONNECTION_CONTEXT", Rule(() => NetworkingPolicy.Context(Guid.NewGuid(), "DIRECT", Guid.NewGuid())));

    // FN-038-02
    [Fact, UnitCase("FN-038-02", "UTCID05", "A", Pre = "Request already CONNECTED", Input = "B accepts again",
        Return = "Status CONNECTED", Exception = "NetworkingRuleViolation CONNECTION_STATE_CONFLICT")]
    public void FN038_02_UTCID05_AcceptTwice()
        => Assert.Equal("CONNECTION_STATE_CONFLICT", Rule(() => Connected().Transition(_b, ConnectionStatus.CONNECTED, 1, T0)));

    [Fact, UnitCase("FN-038-02", "UTCID06", "A", Pre = "PENDING request A -> B", Input = "company C accepts",
        Return = "Status PENDING", Exception = "NetworkingRuleViolation CONNECTION_PARTICIPANT_REQUIRED")]
    public void FN038_02_UTCID06_Outsider()
        => Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Rule(() => ConnectionRules.Request(_a, _b, T0).Transition(Guid.NewGuid(), ConnectionStatus.CONNECTED, 0, T0)));

    // FN-038-03
    [Fact, UnitCase("FN-038-03", "UTCID04", "A", Pre = "Connection still CONNECTED", Input = "A resends a request",
        Return = "Status CONNECTED", Exception = "NetworkingRuleViolation CONNECTION_REOPEN_POLICY_REQUIRED")]
    public void FN038_03_UTCID04_ResendWhileConnected()
        => Assert.Equal("CONNECTION_REOPEN_POLICY_REQUIRED", Rule(() => Connected().RequestAgain(_a, T0.AddDays(30), TimeSpan.FromDays(7))));

    [Fact, UnitCase("FN-038-03", "UTCID05", "A", Pre = "Connection PENDING", Input = "A closes it",
        Return = "Status PENDING", Exception = "NetworkingRuleViolation CONNECTION_STATE_CONFLICT")]
    public void FN038_03_UTCID05_ClosePending()
        => Assert.Equal("CONNECTION_STATE_CONFLICT", Rule(() => ConnectionRules.Request(_a, _b, T0).Transition(_a, ConnectionStatus.CLOSED, 0, T0)));

    [Fact, UnitCase("FN-038-03", "UTCID06", "N", Pre = "Connection ended (CLOSED) at T0", Input = "A resends at T0+8d (cooldown 7d)",
        Return = "PENDING again; ClosedAt cleared")]
    public void FN038_03_UTCID06_ResendAfterClose()
    {
        var c = Connected();
        c.Transition(_a, ConnectionStatus.CLOSED, 1, T0);
        c.RequestAgain(_a, T0.AddDays(8), TimeSpan.FromDays(7));
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Null(c.ClosedAt);
    }

    [Fact, UnitCase("FN-038-03", "UTCID07", "A", Pre = "Connection DECLINED", Input = "company C resends",
        Return = "Status DECLINED", Exception = "NetworkingRuleViolation CONNECTION_PARTICIPANT_REQUIRED")]
    public void FN038_03_UTCID07_OutsiderResends()
        => Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Rule(() => Declined().RequestAgain(Guid.NewGuid(), T0.AddDays(30), TimeSpan.FromDays(7))));

    // FN-038-04
    [Fact, UnitCase("FN-038-04", "UTCID04", "N", Pre = "PENDING request A -> B", Input = "B blocks A",
        Return = "BLOCKED by B; ClosedAt set")]
    public void FN038_04_UTCID04_BlockPending()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.BLOCKED, 0, T0);
        Assert.Equal(_b, c.BlockedByCompanyId);
        Assert.NotNull(c.ClosedAt);
    }

    [Fact, UnitCase("FN-038-04", "UTCID05", "A", Pre = "Connection DECLINED", Input = "A blocks B",
        Return = "Status DECLINED", Exception = "NetworkingRuleViolation CONNECTION_STATE_CONFLICT")]
    public void FN038_04_UTCID05_BlockDeclined()
        => Assert.Equal("CONNECTION_STATE_CONFLICT", Rule(() => Declined().Transition(_a, ConnectionStatus.BLOCKED, 1, T0)));

    [Fact, UnitCase("FN-038-04", "UTCID06", "B", Pre = "A blocked B (version 1)", Input = "A unblocks with version 0",
        Return = "Still BLOCKED", Exception = "NetworkingRuleViolation CONNECTION_VERSION_CONFLICT")]
    public void FN038_04_UTCID06_UnblockStale()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_a, ConnectionStatus.BLOCKED, 0, T0);
        Assert.Equal("CONNECTION_VERSION_CONFLICT", Rule(() => c.Unblock(_a, 0, T0)));
    }

    [Fact, UnitCase("FN-038-04", "UTCID07", "A", Pre = "A blocked B", Input = "company C unblocks",
        Return = "Still BLOCKED", Exception = "NetworkingRuleViolation CONNECTION_PARTICIPANT_REQUIRED")]
    public void FN038_04_UTCID07_OutsiderUnblocks()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_a, ConnectionStatus.BLOCKED, 0, T0);
        Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Rule(() => c.Unblock(Guid.NewGuid(), 1, T0)));
    }

    // FN-039-01
    [Fact, UnitCase("FN-039-01", "UTCID04", "N", Pre = "Conversation CLOSED; connection CONNECTED again", Input = "Reopen(connection)",
        Return = "Conversation ACTIVE")]
    public void FN039_01_UTCID04_Reopen()
    {
        var c = Connected();
        var conversation = ConversationRules.Open(c, _a, T0);
        conversation.Close();
        conversation.Reopen(c);
        Assert.Equal(ConversationStatus.ACTIVE, conversation.Status);
    }

    [Fact, UnitCase("FN-039-01", "UTCID05", "A", Pre = "Conversation CLOSED; connection CLOSED", Input = "Reopen(connection)",
        Return = "Still CLOSED", Exception = "MessagingRuleViolation CONNECTION_NOT_CONNECTED")]
    public void FN039_01_UTCID05_ReopenClosedConnection()
    {
        var c = Connected();
        var conversation = ConversationRules.Open(c, _a, T0);
        conversation.Close();
        c.Transition(_a, ConnectionStatus.CLOSED, 1, T0);
        Assert.Equal("CONNECTION_NOT_CONNECTED", Assert.Throws<MessagingRuleViolation>(() => conversation.Reopen(c)).Message);
    }

    [Fact, UnitCase("FN-039-01", "UTCID06", "A", Pre = "Conversation of connection A-B", Input = "Reopen with a different connection",
        Return = "Still CLOSED", Exception = "MessagingRuleViolation CONNECTION_NOT_CONNECTED")]
    public void FN039_01_UTCID06_ReopenOtherConnection()
    {
        var conversation = ConversationRules.Open(Connected(), _a, T0);
        conversation.Close();
        Assert.Throws<MessagingRuleViolation>(() => conversation.Reopen(Connected()));
        Assert.Equal(ConversationStatus.CLOSED, conversation.Status);
    }

    [Fact, UnitCase("FN-039-01", "UTCID07", "N", Pre = "A and B CONNECTED", Input = "B opens conversation",
        Return = "Conversation stores both companies (order independent)")]
    public void FN039_01_UTCID07_OpenByEitherSide()
    {
        var c = Connected();
        var conversation = ConversationRules.Open(c, _b, T0);
        Assert.Equal(c.CompanyAId, conversation.CompanyAId);
        Assert.Equal(c.CompanyBId, conversation.CompanyBId);
    }

    // FN-040-02
    [Fact, UnitCase("FN-040-02", "UTCID04", "A", Pre = "Invitee already accepted", Input = "invitee declines afterwards",
        Return = "Still ACCEPTED", Exception = "MeetingRuleViolation MEETING_RESPONSE_CONFLICT")]
    public void FN040_02_UTCID04_RespondTwice()
    {
        var p = MeetingParticipantRules.Invite(Guid.NewGuid(), _b, Guid.NewGuid());
        p.Respond(p.AccountId, true, T0);
        Assert.Equal("MEETING_RESPONSE_CONFLICT", Assert.Throws<MeetingRuleViolation>(() => p.Respond(p.AccountId, false, T0)).Message);
    }

    [Fact, UnitCase("FN-040-02", "UTCID05", "N", Pre = "Invitee declines", Input = "ConfirmIfReady",
        Return = "false; meeting stays PROPOSED")]
    public void FN040_02_UTCID05_DeclineKeepsProposed()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, Guid.NewGuid(), T0);
        var p2 = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        p2.Respond(p2.AccountId, false, T0);
        Assert.False(meeting.ConfirmIfReady([p1, p2], CompanyPairRules.Create(_a, _b)));
        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
    }

    [Fact, UnitCase("FN-040-02", "UTCID06", "A", Pre = "Account not a participant", Input = "reschedule",
        Return = "Time unchanged", Exception = "MeetingRuleViolation MEETING_OWN_PARTICIPANT_REQUIRED")]
    public void FN040_02_UTCID06_RescheduleByOutsider()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, Guid.NewGuid(), T0);
        Assert.Equal("MEETING_OWN_PARTICIPANT_REQUIRED", Assert.Throws<MeetingRuleViolation>(() =>
            meeting.Reschedule(Guid.NewGuid(), 0, T0.AddDays(2), T0.AddDays(2).AddHours(1), T0, [p1])).Message);
    }

    [Fact, UnitCase("FN-040-02", "UTCID07", "B", Pre = "Meeting version 0", Input = "reschedule with version 3",
        Return = "Time unchanged", Exception = "MeetingRuleViolation MEETING_VERSION_CONFLICT")]
    public void FN040_02_UTCID07_RescheduleStale()
    {
        var creator = Guid.NewGuid();
        var meeting = NewMeeting(creator);
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, creator, T0);
        Assert.Equal("MEETING_VERSION_CONFLICT", Assert.Throws<MeetingRuleViolation>(() =>
            meeting.Reschedule(creator, 3, T0.AddDays(2), T0.AddDays(2).AddHours(1), T0, [p1])).Message);
    }

    [Fact, UnitCase("FN-040-02", "UTCID08", "N", Pre = "Invitee B accepted the old time", Input = "creator reschedules",
        Return = "B's response reset to PENDING; creator ACCEPTED")]
    public void FN040_02_UTCID08_RescheduleResetsResponses()
    {
        var creator = Guid.NewGuid();
        var meeting = NewMeeting(creator);
        var p1 = MeetingParticipantRules.Invite(meeting.MeetingId, _a, creator, T0);
        var p2 = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        p2.Respond(p2.AccountId, true, T0);
        meeting.Reschedule(creator, 0, T0.AddDays(2), T0.AddDays(2).AddHours(1), T0, [p1, p2]);
        Assert.Equal(MeetingResponseStatus.PENDING, p2.ResponseStatus);
        Assert.Equal(MeetingResponseStatus.ACCEPTED, p1.ResponseStatus);
    }

    // FN-040-03
    [Fact, UnitCase("FN-040-03", "UTCID04", "A", Pre = "Meeting already CANCELLED", Input = "Cancel(version 1)",
        Return = "Status CANCELLED", Exception = "MeetingRuleViolation MEETING_TERMINAL")]
    public void FN040_03_UTCID04_CancelTwice()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        meeting.Cancel(0);
        Assert.Equal("MEETING_TERMINAL", Assert.Throws<MeetingRuleViolation>(() => meeting.Cancel(1)).Message);
    }
}
