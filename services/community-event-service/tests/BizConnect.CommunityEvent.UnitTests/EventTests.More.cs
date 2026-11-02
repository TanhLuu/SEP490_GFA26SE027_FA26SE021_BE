using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;
/// <summary>Additional FN-048/051 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class EventTests
{
    // FN-048-01
    [Fact, UnitCase("FN-048-01", "UTCID09", "B", Pre = "Registration opens T0-1h", Input = "register at T0-2h (before opening)", Return = "No registration", Exception = "EventStateException: Registration is closed.")]
    public void FN048_01_UTCID09_BeforeOpening() => Assert.Throws<EventStateException>(() => EventRules.EnsureRegistrationOpen(Build.OpenEvent(), T0.AddHours(-2)));
    [Fact, UnitCase("FN-048-01", "UTCID10", "N", Pre = "MEMBERS_ONLY event OPEN", Input = "register with membership M1", Return = "CONFIRMED; MembershipId = M1")]
    public void FN048_01_UTCID10_MembersOnlyWithMembership()
    {
        var membership = Guid.NewGuid();
        Assert.Equal(membership, Register(Build.OpenEvent(visibility: ContentVisibility.MEMBERS_ONLY), membership: membership).MembershipId);
    }

    [Fact, UnitCase("FN-048-01", "UTCID11", "B", Pre = "Paid event; registration closes T0+1h", Input = "register at T0+50m", Return = "Hold expires at T0+1h (capped by registration close, not +15m)")]
    public void FN048_01_UTCID11_HoldCappedByClose()
    {
        var evt = Build.OpenEvent(paid: true);
        Assert.Equal(T0.AddHours(1), EventRegistrationRules.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, 0, T0.AddMinutes(50)).HoldExpiresAt);
    }

    [Fact, UnitCase("FN-048-01", "UTCID12", "A", Pre = "Business owner whose company is suspended", Input = "EventAccess.ResolveAsync(T1)", Return = "No access", Exception = "ForbiddenException")]
    public async Task FN048_01_UTCID12_CompanyNotUsable()
    {
        var actor = TestActor.Owner(_tenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants(usable: false)).ResolveAsync(_tenant, default));
    }

    // FN-048-02
    [Fact, UnitCase("FN-048-02", "UTCID06", "N", Pre = "WAITLISTED registration", Input = "cancel at T0", Return = "Status CANCELLED")]
    public void FN048_02_UTCID06_CancelWaitlisted()
    {
        var evt = Build.OpenEvent(capacity: 1);
        var reg = Register(evt, occupied: 1);
        EventRegistrationRules.Cancel(reg, evt, T0);
        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
    }

    [Fact, UnitCase("FN-048-02", "UTCID07", "N", Pre = "PENDING_PAYMENT registration", Input = "cancel at T0+5m", Return = "Status CANCELLED")]
    public void FN048_02_UTCID07_CancelPendingPayment()
    {
        var evt = Build.OpenEvent(paid: true);
        var reg = Register(evt);
        EventRegistrationRules.Cancel(reg, evt, T0.AddMinutes(5));
        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
    }

    [Fact, UnitCase("FN-048-02", "UTCID08", "A", Pre = "Free registration CONFIRMED", Input = "CancelFailedPayment", Return = "Stays CONFIRMED", Exception = "EventStateException")]
    public void FN048_02_UTCID08_FailedPaymentOnConfirmed()
    {
        var reg = Register(Build.OpenEvent());
        Assert.Throws<EventStateException>(() => EventRegistrationRules.CancelFailedPayment(reg, T0));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact, UnitCase("FN-048-02", "UTCID09", "B", Pre = "Registration already CANCELLED at T0", Input = "CancelFailedPayment at T0+1h", Return = "No change; CancelledAt stays T0")]
    public void FN048_02_UTCID09_FailedPaymentAfterCancel()
    {
        var evt = Build.OpenEvent(paid: true);
        var reg = Register(evt);
        EventRegistrationRules.Cancel(reg, evt, T0);
        EventRegistrationRules.CancelFailedPayment(reg, T0.AddHours(1));
        Assert.Equal(T0, reg.CancelledAt);
    }

    [Fact, UnitCase("FN-048-02", "UTCID10", "N", Pre = "Event CANCELLED; time already past startsAt", Input = "member cancels own registration", Return = "Status CANCELLED (cancelled events always allow it)")]
    public void FN048_02_UTCID10_CancelAfterEventCancelled()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        EventRules.Transition(evt, "cancel", T0);
        EventRegistrationRules.Cancel(reg, evt, evt.StartsAt.AddHours(1));
        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
    }

    // FN-048-03
    [Fact, UnitCase("FN-048-03", "UTCID05", "A", Pre = "Registration CONFIRMED", Input = "promote", Return = "Stays CONFIRMED", Exception = "EventStateException")]
    public void FN048_03_UTCID05_PromoteConfirmed()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<EventStateException>(() => EventRegistrationRules.Promote(Register(evt), evt, 0, T0));
    }

    [Fact, UnitCase("FN-048-03", "UTCID06", "A", Pre = "WAITLISTED registration; registration closed at T0+1h", Input = "promote at T0+1h", Return = "Stays WAITLISTED", Exception = "EventStateException")]
    public void FN048_03_UTCID06_PromoteAfterClose()
    {
        var evt = Build.OpenEvent(capacity: 1);
        var reg = Register(evt, occupied: 1);
        Assert.Throws<EventStateException>(() => EventRegistrationRules.Promote(reg, evt, 0, T0.AddHours(1)));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, reg.Status);
    }

    [Fact, UnitCase("FN-048-03", "UTCID07", "B", Pre = "Registration version 0", Input = "CheckVersion(0)", Return = "Rejected", Exception = "EventStateException: Stale registration version.")]
    public void FN048_03_UTCID07_VersionZero() => Assert.Equal("Stale registration version.", Assert.Throws<EventStateException>(() => EventRegistrationRules.CheckVersion(Register(Build.OpenEvent()), 0)).Message);
    [Fact, UnitCase("FN-048-03", "UTCID08", "N", Pre = "Custom staff with COMMUNITY_EVENT_MANAGE", Input = "Manage(T1) for write", Return = "Allowed (no exception)")]
    public void FN048_03_UTCID08_ManageStaff()
    {
        var actor = TestActor.Custom(_tenant, CommunityPermissions.EVENT_MANAGE);
        Assert.Null(Record.Exception(() => new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants()).Manage(_tenant)));
    }

    [Fact, UnitCase("FN-048-03", "UTCID09", "A", Pre = "Association admin of tenant T2", Input = "Manage(T1)", Return = "No access", Exception = "ForbiddenException")]
    public void FN048_03_UTCID09_OtherTenantAdmin()
    {
        var actor = TestActor.Admin(Guid.NewGuid());
        Assert.Throws<ForbiddenException>(() => new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants()).Manage(_tenant));
    }

    [Fact, UnitCase("FN-048-03", "UTCID10", "A", Pre = "Business owner of tenant T1", Input = "CanReadManagement(T1)", Return = "false (registrant list hidden)")]
    public void FN048_03_UTCID10_OwnerCannotReadList()
    {
        var actor = TestActor.Owner(_tenant);
        Assert.False(new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants()).CanReadManagement(_tenant));
    }

    // FN-049-02
    [Fact, UnitCase("FN-049-02", "UTCID08", "N", Pre = "Code issued at T0", Input = "verify at T0 (same window)", Return = "true")]
    public void FN049_02_UTCID08_SameWindow()
    {
        var evt = Guid.NewGuid();
        Assert.True(VenueCodes.Verify(Key, VenueCodes.Issue(Key, _tenant, evt, T0).Code, _tenant, evt, T0));
    }

    [Fact, UnitCase("FN-049-02", "UTCID09", "A", Pre = "Code issued for tenant T1", Input = "verify for tenant T2", Return = "false")]
    public void FN049_02_UTCID09_OtherTenant()
    {
        var evt = Guid.NewGuid();
        Assert.False(VenueCodes.Verify(Key, VenueCodes.Issue(Key, _tenant, evt, T0).Code, Guid.NewGuid(), evt, T0));
    }

    [Fact, UnitCase("FN-049-02", "UTCID10", "A", Pre = "Code issued at T0", Input = "last signature character altered", Return = "false (signature mismatch)")]
    public void FN049_02_UTCID10_TamperedSignature()
    {
        var evt = Guid.NewGuid();
        var code = VenueCodes.Issue(Key, _tenant, evt, T0).Code;
        var tampered = code[..^1] + (code[^1] == '0' ? '1' : '0');
        Assert.False(VenueCodes.Verify(Key, tampered, _tenant, evt, T0));
    }

    [Fact, UnitCase("FN-049-02", "UTCID11", "B", Pre = "CONFIRMED registration", Input = "QR check-in exactly at endsAt", Return = "Attendance created")]
    public void FN049_02_UTCID11_AtEnd()
    {
        var evt = Build.OpenEvent();
        Assert.Equal(evt.EndsAt, AttendanceRules.Create(evt, Register(evt), evt.EndsAt, AttendanceMethod.QR).CheckedInAt);
    }

    [Fact, UnitCase("FN-049-02", "UTCID12", "B", Pre = "CONFIRMED registration", Input = "QR check-in 1 second before startsAt", Return = "No attendance", Exception = "EventStateException: Check-in is unavailable.")]
    public void FN049_02_UTCID12_BeforeStart()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<EventStateException>(() => AttendanceRules.Create(evt, Register(evt), evt.StartsAt.AddSeconds(-1), AttendanceMethod.QR));
    }

    [Fact, UnitCase("FN-049-02", "UTCID13", "A", Pre = "Registration of another account", Input = "participant checks in with it", Return = "No check-in", Exception = "ForbiddenException")]
    public void FN049_02_UTCID13_NotOwnRegistration()
    {
        var actor = TestActor.Owner(_tenant);
        Assert.Throws<ForbiddenException>(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Own(Register(Build.OpenEvent())));
    }

    // FN-049-03
    [Fact, UnitCase("FN-049-03", "UTCID06", "A", Pre = "Registration CANCELLED", Input = "MANUAL check-in by staff", Return = "No row stored", Exception = "EventStateException")]
    public async Task FN049_03_UTCID06_CancelledRegistration()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        EventRegistrationRules.Cancel(reg, evt, T0);
        var store = new AttendanceStore();
        await Assert.ThrowsAsync<EventStateException>(() => new AttendanceRecorder(store).RecordAsync(evt, reg, AttendanceMethod.MANUAL, Guid.NewGuid(), evt.StartsAt, default));
        Assert.Empty(store.Rows);
    }

    [Fact, UnitCase("FN-049-03", "UTCID07", "N", Pre = "CONFIRMED registration", Input = "OFFLINE_SYNC check-in without staff", Return = "Attendance with method OFFLINE_SYNC")]
    public void FN049_03_UTCID07_OfflineSync()
    {
        var evt = Build.OpenEvent();
        Assert.Equal(AttendanceMethod.OFFLINE_SYNC, AttendanceRules.Create(evt, Register(evt), evt.StartsAt, AttendanceMethod.OFFLINE_SYNC).Method);
    }

    [Fact, UnitCase("FN-049-03", "UTCID08", "A", Pre = "CONFIRMED registration", Input = "MANUAL check-in with staff = Guid.Empty", Return = "No attendance", Exception = "ArgumentException: Invalid attendance method/actor")]
    public void FN049_03_UTCID08_EmptyStaff()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<ArgumentException>(() => AttendanceRules.Create(evt, Register(evt), evt.StartsAt, AttendanceMethod.MANUAL, Guid.Empty));
    }

    [Fact, UnitCase("FN-049-03", "UTCID09", "A", Pre = "Business owner of tenant T1", Input = "Staff(T1) for manual check-in", Return = "No access", Exception = "ForbiddenException")]
    public void FN049_03_UTCID09_OwnerNotStaff()
    {
        var actor = TestActor.Owner(_tenant);
        Assert.Throws<ForbiddenException>(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Staff(_tenant));
    }

    [Fact, UnitCase("FN-049-03", "UTCID10", "N", Pre = "Custom staff with COMMUNITY_EVENT_CHECKIN", Input = "Staff(T1) for manual check-in", Return = "Allowed (no exception)")]
    public void FN049_03_UTCID10_CheckInStaff()
    {
        var actor = TestActor.Custom(_tenant, CommunityPermissions.EVENT_CHECKIN);
        Assert.Null(Record.Exception(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Staff(_tenant)));
    }

    [Fact, UnitCase("FN-049-03", "UTCID11", "A", Pre = "Visitor not signed in", Input = "Participant(T1)", Return = "No access", Exception = "UnauthenticatedException")]
    public void FN049_03_UTCID11_Anonymous()
    {
        var actor = TestActor.Anonymous(_tenant);
        Assert.Throws<UnauthenticatedException>(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Participant(_tenant));
    }
}
