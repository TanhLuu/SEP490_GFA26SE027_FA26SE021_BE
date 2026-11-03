using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Domain;

public sealed class MeetingRulesTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    private static string Violation(Action action) => Assert.Throws<MeetingRuleViolation>(action).Message;
    private static Meeting NewMeeting(Guid creator) =>
        MeetingRules.Create(Guid.NewGuid(), creator, "Họp giao thương", null, "ONLINE", null, "https://meet.com/xyz", T0.AddDays(1), T0.AddDays(1).AddHours(1), T0);

    // FN-040-01 Propose a meeting and participants
    [Fact, UnitCase("FN-040-01", "UTCID01", "N", Pre = "Connected companies", Input = "ONLINE with link / OFFLINE with address, tomorrow", Return = "Both accepted")]
    public void FN040_01_UTCID01_OnlineAndOfflineMeetings()
    {
        Assert.Equal(MeetingType.ONLINE, MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0.AddDays(1), T0.AddDays(1).AddHours(1), T0));
        Assert.Equal(MeetingType.OFFLINE, MeetingScheduleRules.Schedule("OFFLINE", "Tầng 5, 12 Duy Tân, Hà Nội", null, T0.AddDays(1), T0.AddDays(1).AddHours(1), T0));
    }

    [Fact, UnitCase("FN-040-01", "UTCID02", "A", Pre = "Connected companies", Input = "end before start", Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_SCHEDULE")]
    public void FN040_01_UTCID02_EndBeforeStart() =>
        Assert.Equal("INVALID_MEETING_SCHEDULE", Violation(() => MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0.AddHours(2), T0.AddHours(1), T0)));

    [Fact, UnitCase("FN-040-01", "UTCID03", "A", Pre = "Connected companies", Input = "ONLINE without link", Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_URL")]
    public void FN040_01_UTCID03_OnlineNeedsLink() =>
        Assert.Equal("INVALID_MEETING_URL", Violation(() => MeetingScheduleRules.Schedule("ONLINE", null, null, T0.AddHours(1), T0.AddHours(2), T0)));

    [Fact, UnitCase("FN-040-01", "UTCID04", "B", Pre = "Start must be in the future", Input = "start = now", Return = "No meeting", Exception = "MeetingRuleViolation INVALID_MEETING_SCHEDULE")]
    public void FN040_01_UTCID04_StartNowIsTooLate() =>
        Assert.Equal("INVALID_MEETING_SCHEDULE", Violation(() => MeetingScheduleRules.Schedule("ONLINE", null, "https://meet.google.com/abc", T0, T0.AddHours(1), T0)));

    // FN-040-02 Accept, decline or propose a reschedule
    [Fact, UnitCase("FN-040-02", "UTCID01", "N", Pre = "Creator from A, invitee from B", Input = "B accepts", Return = "Meeting CONFIRMED")]
    public void FN040_02_UTCID01_ConfirmedWhenBothSidesAccept()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        var creator = MeetingParticipantRules.Invite(meeting.MeetingId, _a, Guid.NewGuid(), T0);
        var invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        invitee.Respond(invitee.AccountId, true, T0);

        Assert.True(meeting.ConfirmIfReady([creator, invitee], CompanyPairRules.Create(_a, _b)));
        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
    }

    [Fact, UnitCase("FN-040-02", "UTCID02", "A", Pre = "Invitation of account X", Input = "account Y answers for X", Return = "Unchanged",
        Exception = "MeetingRuleViolation MEETING_OWN_RESPONSE_REQUIRED")]
    public void FN040_02_UTCID02_OnlyInviteeAnswers() =>
        Assert.Equal("MEETING_OWN_RESPONSE_REQUIRED", Violation(() => MeetingParticipantRules.Invite(Guid.NewGuid(), _b, Guid.NewGuid()).Respond(Guid.NewGuid(), true, T0)));

    [Fact, UnitCase("FN-040-02", "UTCID03", "N", Pre = "Invitee accepted the old time", Input = "creator moves the meeting to T0+2d",
        Return = "New time; back to PROPOSED; invitee must answer again")]
    public void FN040_02_UTCID03_RescheduleAsksAgain()
    {
        var creatorAccount = Guid.NewGuid();
        var meeting = NewMeeting(creatorAccount);
        var creator = MeetingParticipantRules.Invite(meeting.MeetingId, _a, creatorAccount, T0);
        var invitee = MeetingParticipantRules.Invite(meeting.MeetingId, _b, Guid.NewGuid());
        invitee.Respond(invitee.AccountId, true, T0);

        meeting.Reschedule(creatorAccount, 0, T0.AddDays(2), T0.AddDays(2).AddHours(1), T0, [creator, invitee]);

        Assert.Equal(T0.AddDays(2), meeting.StartsAt);
        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
        Assert.Equal(MeetingResponseStatus.PENDING, invitee.ResponseStatus);
    }

    // FN-040-03 Cancel or complete a meeting
    [Fact, UnitCase("FN-040-03", "UTCID01", "N", Pre = "Meeting PROPOSED", Input = "cancel", Return = "CANCELLED")]
    public void FN040_03_UTCID01_Cancel()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        meeting.Cancel(0);

        Assert.Equal(MeetingStatus.CANCELLED, meeting.Status);
    }

    [Fact, UnitCase("FN-040-03", "UTCID02", "A", Pre = "Meeting starts tomorrow", Input = "mark completed now", Return = "Unchanged",
        Exception = "MeetingRuleViolation MEETING_COMPLETION_NOT_ALLOWED")]
    public void FN040_03_UTCID02_CannotCompleteBeforeStart() =>
        Assert.Equal("MEETING_COMPLETION_NOT_ALLOWED", Violation(() => NewMeeting(Guid.NewGuid()).Complete(0, T0)));

    [Fact, UnitCase("FN-040-03", "UTCID03", "A", Pre = "Meeting CANCELLED", Input = "cancel again", Return = "Unchanged", Exception = "MeetingRuleViolation")]
    public void FN040_03_UTCID03_CancelOnlyOnce()
    {
        var meeting = NewMeeting(Guid.NewGuid());
        meeting.Cancel(0);

        Assert.Throws<MeetingRuleViolation>(() => meeting.Cancel(1));
    }
}
