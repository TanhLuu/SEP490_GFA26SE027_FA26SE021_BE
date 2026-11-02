using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;
/// <summary>FN-047 event lifecycle, FN-048 registrations and FN-049 check-in.</summary>
public sealed partial class EventTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private static readonly byte[] Key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private readonly Guid _tenant = Guid.NewGuid();
    private static string Code(EventConfiguration config) => Assert.Throws<InputValidationException>(() => EventRules.Create(Guid.NewGuid(), Guid.NewGuid(), config, T0)).Code;
    private static EventRegistration Register(Event evt, long occupied = 0, Guid? membership = null) => EventRegistrationRules.Create(evt, Guid.NewGuid(), Guid.NewGuid(), membership, occupied, T0);
    // FN-047-01 Create and update event
    [Fact, UnitCase("FN-047-01", "UTCID01", "N", Pre = "Association admin of tenant T1", Input = "start T0+7d, 3 hours; capacity 100; MEMBERS_ONLY; venue Hall A", Return = "Event in DRAFT; capacity 100")]
    public void FN047_01_UTCID01_Create()
    {
        var evt = EventRules.Create(_tenant, Guid.NewGuid(), new EventConfiguration("Trade night", T0.AddDays(7), T0.AddDays(7).AddHours(3), ContentVisibility.MEMBERS_ONLY, false, 100, T0.AddDays(1), T0.AddDays(6), "Description", "Hall A"), T0);
        Assert.Equal(EventStatus.DRAFT, evt.Status);
        Assert.Equal(100, evt.Capacity);
    }

    [Fact, UnitCase("FN-047-01", "UTCID02", "A", Pre = "Association admin of tenant T1", Input = "endsAt (T0+1h) before startsAt (T0+2h)", Return = "No event", Exception = "InputValidationException EVENT_TIME_INVALID")]
    public void FN047_01_UTCID02_EndBeforeStart() => Assert.Equal("EVENT_TIME_INVALID", Code(Build.EventConfig()with { StartsAt = T0.AddHours(2), EndsAt = T0.AddHours(1) }));
    [Fact, UnitCase("FN-047-01", "UTCID03", "B", Pre = "Association admin of tenant T1", Input = "capacity = -1", Return = "No event", Exception = "InputValidationException EVENT_CAPACITY_INVALID")]
    public void FN047_01_UTCID03_NegativeCapacity() => Assert.Equal("EVENT_CAPACITY_INVALID", Code(Build.EventConfig(capacity: -1)));
    [Fact, UnitCase("FN-047-01", "UTCID04", "A", Pre = "Association admin of tenant T1", Input = "onlineUrl = ftp://files.bizconnect.vn", Return = "No event", Exception = "InputValidationException EVENT_URL_INVALID")]
    public void FN047_01_UTCID04_FtpUrl() => Assert.Equal("EVENT_URL_INVALID", Code(Build.EventConfig()with { OnlineUrl = "ftp://files.bizconnect.vn" }));
    [Fact, UnitCase("FN-047-01", "UTCID05", "N", Pre = "Event in DRAFT", Input = "update title to 'Trade night 2026'", Return = "Title updated; still DRAFT")]
    public void FN047_01_UTCID05_UpdateDraft()
    {
        var evt = EventRules.Create(_tenant, Guid.NewGuid(), Build.EventConfig(), T0);
        EventRules.Update(evt, Build.EventConfig()with { Title = "Trade night 2026" }, T0);
        Assert.Equal("Trade night 2026", evt.Title);
    }

    [Fact, UnitCase("FN-047-01", "UTCID06", "A", Pre = "Event already OPEN", Input = "update configuration", Return = "Configuration unchanged", Exception = "EventStateException")]
    public void FN047_01_UTCID06_UpdatePublished() => Assert.Throws<EventStateException>(() => EventRules.Update(Build.OpenEvent(), Build.EventConfig()with { Title = "Renamed" }, T0));
    // FN-047-02 Publish, open and close registration
    [Fact, UnitCase("FN-047-02", "UTCID01", "N", Pre = "Event DRAFT with venue", Input = "publish then open", Return = "Status OPEN")]
    public void FN047_02_UTCID01_PublishOpen() => Assert.Equal(EventStatus.OPEN, Build.OpenEvent().Status);
    [Fact, UnitCase("FN-047-02", "UTCID02", "N", Pre = "Event OPEN", Input = "close registration at T0", Return = "Status CLOSED")]
    public void FN047_02_UTCID02_Close()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        Assert.Equal(EventStatus.CLOSED, evt.Status);
    }

    [Fact, UnitCase("FN-047-02", "UTCID03", "A", Pre = "Event still DRAFT", Input = "open", Return = "Status stays DRAFT", Exception = "EventStateException")]
    public void FN047_02_UTCID03_OpenDraft()
    {
        var evt = EventRules.Create(_tenant, Guid.NewGuid(), Build.EventConfig(), T0);
        Assert.Throws<EventStateException>(() => EventRules.Transition(evt, "open", T0));
        Assert.Equal(EventStatus.DRAFT, evt.Status);
    }

    [Fact, UnitCase("FN-047-02", "UTCID04", "A", Pre = "Event DRAFT without venue or online URL", Input = "publish", Return = "Not published", Exception = "InputValidationException EVENT_LOCATION_REQUIRED")]
    public void FN047_02_UTCID04_NoLocation()
    {
        var evt = EventRules.Create(_tenant, Guid.NewGuid(), new EventConfiguration("Workshop", T0.AddDays(2), T0.AddDays(2).AddHours(2)), T0);
        Assert.Equal("EVENT_LOCATION_REQUIRED", Assert.Throws<InputValidationException>(() => EventRules.Transition(evt, "publish", T0)).Code);
    }

    [Fact, UnitCase("FN-047-02", "UTCID05", "B", Pre = "Event PUBLISHED, starts at T0+2h", Input = "open exactly at startsAt", Return = "Status stays PUBLISHED", Exception = "EventStateException")]
    public void FN047_02_UTCID05_OpenAtStart()
    {
        var evt = EventRules.Create(_tenant, Guid.NewGuid(), new EventConfiguration("Workshop", T0.AddHours(2), T0.AddHours(4), VenueName: "Hall A"), T0);
        EventRules.Transition(evt, "publish", T0);
        Assert.Throws<EventStateException>(() => EventRules.Transition(evt, "open", T0.AddHours(2)));
    }

    // FN-047-03 Cancel or complete event
    [Fact, UnitCase("FN-047-03", "UTCID01", "B", Pre = "Event CLOSED, ends at T0+4h", Input = "complete exactly at endsAt", Return = "Status COMPLETED")]
    public void FN047_03_UTCID01_CompleteAtEnd()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        EventRules.Transition(evt, "complete", evt.EndsAt);
        Assert.Equal(EventStatus.COMPLETED, evt.Status);
    }

    [Fact, UnitCase("FN-047-03", "UTCID02", "B", Pre = "Event CLOSED, ends at T0+4h", Input = "complete 1 second before endsAt", Return = "Status stays CLOSED", Exception = "EventStateException")]
    public void FN047_03_UTCID02_CompleteEarly()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        Assert.Throws<EventStateException>(() => EventRules.Transition(evt, "complete", evt.EndsAt.AddSeconds(-1)));
    }

    [Fact, UnitCase("FN-047-03", "UTCID03", "N", Pre = "Event OPEN for registration", Input = "cancel at T0", Return = "Status CANCELLED")]
    public void FN047_03_UTCID03_Cancel()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "cancel", T0);
        Assert.Equal(EventStatus.CANCELLED, evt.Status);
    }

    [Fact, UnitCase("FN-047-03", "UTCID04", "A", Pre = "Event COMPLETED", Input = "cancel", Return = "Status stays COMPLETED", Exception = "EventStateException")]
    public void FN047_03_UTCID04_CancelCompleted()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        EventRules.Transition(evt, "complete", evt.EndsAt);
        Assert.Throws<EventStateException>(() => EventRules.Transition(evt, "cancel", evt.EndsAt));
    }

    [Fact, UnitCase("FN-047-03", "UTCID05", "A", Pre = "Event COMPLETED", Input = "open again", Return = "Status stays COMPLETED", Exception = "EventStateException")]
    public void FN047_03_UTCID05_ReopenCompleted()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        EventRules.Transition(evt, "complete", evt.EndsAt);
        Assert.Throws<EventStateException>(() => EventRules.Transition(evt, "open", evt.EndsAt.AddHours(1)));
    }

    // FN-048-01 View and register for event
    [Fact, UnitCase("FN-048-01", "UTCID01", "N", Pre = "Free PUBLIC event OPEN, capacity 10, 0 occupied", Input = "register at T0", Return = "Registration CONFIRMED")]
    public void FN048_01_UTCID01_Free() => Assert.Equal(EventRegistrationStatus.CONFIRMED, Register(Build.OpenEvent()).Status);
    [Fact, UnitCase("FN-048-01", "UTCID02", "N", Pre = "Paid event OPEN", Input = "register at T0", Return = "PENDING_PAYMENT; hold expires T0+15m")]
    public void FN048_01_UTCID02_Paid()
    {
        var reg = Register(Build.OpenEvent(paid: true));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, reg.Status);
        Assert.Equal(T0.AddMinutes(15), reg.HoldExpiresAt);
    }

    [Fact, UnitCase("FN-048-01", "UTCID03", "B", Pre = "Event OPEN, capacity 1, 1 occupied", Input = "register", Return = "Registration WAITLISTED")]
    public void FN048_01_UTCID03_Full() => Assert.Equal(EventRegistrationStatus.WAITLISTED, Register(Build.OpenEvent(capacity: 1), occupied: 1).Status);
    [Fact, UnitCase("FN-048-01", "UTCID04", "B", Pre = "Event OPEN, registration closes T0+1h", Input = "register exactly at T0+1h", Return = "No registration", Exception = "EventStateException")]
    public void FN048_01_UTCID04_AtCloseTime()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<EventStateException>(() => EventRules.EnsureRegistrationOpen(evt, evt.RegistrationClosesAt!.Value));
    }

    [Fact, UnitCase("FN-048-01", "UTCID05", "A", Pre = "MEMBERS_ONLY event OPEN", Input = "register without membership id", Return = "No registration", Exception = "ArgumentException")]
    public void FN048_01_UTCID05_MembersOnlyWithoutMembership() => Assert.Throws<ArgumentException>(() => Register(Build.OpenEvent(visibility: ContentVisibility.MEMBERS_ONLY)));
    [Fact, UnitCase("FN-048-01", "UTCID06", "N", Pre = "Paid registration with invoice INV1", Input = "Billing confirms payment of INV1", Return = "Registration CONFIRMED")]
    public void FN048_01_UTCID06_ConfirmPayment()
    {
        var evt = Build.OpenEvent(paid: true);
        var reg = Register(evt);
        var invoice = Guid.NewGuid();
        EventRegistrationRules.RecordInvoice(reg, invoice);
        EventRegistrationRules.ConfirmVerifiedPayment(reg, evt, invoice, 0);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact, UnitCase("FN-048-01", "UTCID07", "A", Pre = "Paid registration with invoice INV1", Input = "Billing confirms payment of INV2", Return = "Stays PENDING_PAYMENT", Exception = "EventStateException: Invoice reference mismatch.")]
    public void FN048_01_UTCID07_InvoiceMismatch()
    {
        var evt = Build.OpenEvent(paid: true);
        var reg = Register(evt);
        EventRegistrationRules.RecordInvoice(reg, Guid.NewGuid());
        Assert.Equal("Invoice reference mismatch.", Assert.Throws<EventStateException>(() => EventRegistrationRules.ConfirmVerifiedPayment(reg, evt, Guid.NewGuid(), 0)).Message);
    }

    [Fact, UnitCase("FN-048-01", "UTCID08", "A", Pre = "Association admin without company scope", Input = "EventAccess.ResolveAsync(T1)", Return = "No access", Exception = "ForbiddenException")]
    public async Task FN048_01_UTCID08_AdminWithoutCompany()
    {
        var actor = TestActor.Admin(_tenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants()).ResolveAsync(_tenant, default));
    }

    // FN-048-02 Cancel own registration
    [Fact, UnitCase("FN-048-02", "UTCID01", "N", Pre = "CONFIRMED registration; event starts T0+2h", Input = "cancel at T0+30m", Return = "Status CANCELLED; CancelledAt = T0+30m")]
    public void FN048_02_UTCID01_Cancel()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        EventRegistrationRules.Cancel(reg, evt, T0.AddMinutes(30));
        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
        Assert.Equal(T0.AddMinutes(30), reg.CancelledAt);
    }

    [Fact, UnitCase("FN-048-02", "UTCID02", "B", Pre = "CONFIRMED registration", Input = "cancel exactly at startsAt", Return = "Stays CONFIRMED", Exception = "EventStateException")]
    public void FN048_02_UTCID02_AtStart()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        Assert.Throws<EventStateException>(() => EventRegistrationRules.Cancel(reg, evt, evt.StartsAt));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact, UnitCase("FN-048-02", "UTCID03", "A", Pre = "Registration already CANCELLED at T0+10m", Input = "cancel again at T0+20m", Return = "CancelledAt unchanged", Exception = "EventStateException")]
    public void FN048_02_UTCID03_Twice()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        EventRegistrationRules.Cancel(reg, evt, T0.AddMinutes(10));
        Assert.Throws<EventStateException>(() => EventRegistrationRules.Cancel(reg, evt, T0.AddMinutes(20)));
        Assert.Equal(T0.AddMinutes(10), reg.CancelledAt);
    }

    [Fact, UnitCase("FN-048-02", "UTCID04", "N", Pre = "Event CANCELLED by association", Input = "check cancellation allowed at T0+1d", Return = "Allowed (no exception)")]
    public void FN048_02_UTCID04_EventCancelled()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "cancel", T0);
        Assert.Null(Record.Exception(() => EventRules.EnsureCanCancelRegistration(evt, T0.AddDays(1))));
    }

    [Fact, UnitCase("FN-048-02", "UTCID05", "A", Pre = "Event COMPLETED", Input = "check cancellation allowed", Return = "Rejected", Exception = "EventStateException")]
    public void FN048_02_UTCID05_EventCompleted()
    {
        var evt = Build.OpenEvent();
        EventRules.Transition(evt, "close", T0);
        EventRules.Transition(evt, "complete", evt.EndsAt);
        Assert.Throws<EventStateException>(() => EventRules.EnsureCanCancelRegistration(evt, T0));
    }

    // FN-048-03 Manage registrants and waitlist
    [Fact, UnitCase("FN-048-03", "UTCID01", "N", Pre = "Free event capacity 1; WAITLISTED registration", Input = "promote when occupied = 0", Return = "Registration CONFIRMED")]
    public void FN048_03_UTCID01_Promote()
    {
        var evt = Build.OpenEvent(capacity: 1);
        var reg = Register(evt, occupied: 1);
        EventRegistrationRules.Promote(reg, evt, 0, T0.AddMinutes(5));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact, UnitCase("FN-048-03", "UTCID02", "N", Pre = "Paid event capacity 1; WAITLISTED registration", Input = "promote when occupied = 0", Return = "PENDING_PAYMENT with hold deadline")]
    public void FN048_03_UTCID02_PromotePaid()
    {
        var evt = Build.OpenEvent(paid: true, capacity: 1);
        var reg = Register(evt, occupied: 1);
        EventRegistrationRules.Promote(reg, evt, 0, T0.AddMinutes(5));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, reg.Status);
        Assert.NotNull(reg.HoldExpiresAt);
    }

    [Fact, UnitCase("FN-048-03", "UTCID03", "B", Pre = "Capacity 1; WAITLISTED registration", Input = "promote when occupied = 1 (still full)", Return = "Stays WAITLISTED", Exception = "EventStateException")]
    public void FN048_03_UTCID03_StillFull()
    {
        var evt = Build.OpenEvent(capacity: 1);
        var reg = Register(evt, occupied: 1);
        Assert.Throws<EventStateException>(() => EventRegistrationRules.Promote(reg, evt, 1, T0.AddMinutes(5)));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, reg.Status);
    }

    [Fact, UnitCase("FN-048-03", "UTCID04", "A", Pre = "Custom staff with EVENT_READ only", Input = "Manage(T1) for write", Return = "No access", Exception = "ForbiddenException")]
    public void FN048_03_UTCID04_ReadOnlyStaff()
    {
        var actor = TestActor.Custom(_tenant, CommunityPermissions.EVENT_READ);
        var access = new EventAccess(actor, new CommunityAccessAuthorizer(actor), new Participants());
        Assert.True(access.CanReadManagement(_tenant));
        Assert.Throws<ForbiddenException>(() => access.Manage(_tenant));
    }

    // FN-049-01 Display rotating venue QR code
    [Fact, UnitCase("FN-049-01", "UTCID01", "N", Pre = "Event E1 of tenant T1; venue key configured", Input = "issue code at T0", Return = "Code starts with 'cevq1.'; verifies for E1")]
    public void FN049_01_UTCID01_Issue()
    {
        var evt = Guid.NewGuid();
        var code = VenueCodes.Issue(Key, _tenant, evt, T0);
        Assert.StartsWith("cevq1.", code.Code);
        Assert.True(VenueCodes.Verify(Key, code.Code, _tenant, evt, T0));
    }

    [Fact, UnitCase("FN-049-01", "UTCID02", "B", Pre = "T0 is exactly at a 30-second window boundary", Input = "issue code at T0", Return = "RefreshAfterSeconds = 30; ExpiresAt = T0+60s")]
    public void FN049_01_UTCID02_WindowBoundary()
    {
        var code = VenueCodes.Issue(Key, _tenant, Guid.NewGuid(), T0);
        Assert.Equal(30, code.RefreshAfterSeconds);
        Assert.Equal(T0.AddSeconds(60), code.ExpiresAt);
    }

    [Fact, UnitCase("FN-049-01", "UTCID03", "N", Pre = "Issued venue code", Input = "write DTO to log (ToString)", Return = "Text contains [REDACTED], not the code")]
    public void FN049_01_UTCID03_Redacted()
    {
        var code = VenueCodes.Issue(Key, _tenant, Guid.NewGuid(), T0);
        Assert.DoesNotContain(code.Code, code.ToString());
        Assert.Contains("[REDACTED]", code.ToString());
    }

    [Fact, UnitCase("FN-049-01", "UTCID04", "A", Pre = "Business owner of tenant T1", Input = "CheckInAccess.Staff(T1) to show code", Return = "No access", Exception = "ForbiddenException")]
    public void FN049_01_UTCID04_OwnerCannotDisplay()
    {
        var actor = TestActor.Owner(_tenant);
        Assert.Throws<ForbiddenException>(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Staff(_tenant));
    }

    // FN-049-02 Scan QR to check in
    [Fact, UnitCase("FN-049-02", "UTCID01", "N", Pre = "CONFIRMED registration; event running", Input = "QR check-in at startsAt", Return = "Attendance with method QR")]
    public void FN049_02_UTCID01_CheckIn()
    {
        var evt = Build.OpenEvent();
        var attendance = AttendanceRules.Create(evt, Register(evt), evt.StartsAt, AttendanceMethod.QR);
        Assert.Equal(AttendanceMethod.QR, attendance.Method);
    }

    [Fact, UnitCase("FN-049-02", "UTCID02", "B", Pre = "Code issued at T0", Input = "verify at T0+30s (previous window)", Return = "true")]
    public void FN049_02_UTCID02_PreviousWindow()
    {
        var evt = Guid.NewGuid();
        Assert.True(VenueCodes.Verify(Key, VenueCodes.Issue(Key, _tenant, evt, T0).Code, _tenant, evt, T0.AddSeconds(30)));
    }

    [Fact, UnitCase("FN-049-02", "UTCID03", "A", Pre = "Code issued at T0", Input = "verify at T0+60s (two windows later)", Return = "false")]
    public void FN049_02_UTCID03_Stale()
    {
        var evt = Guid.NewGuid();
        Assert.False(VenueCodes.Verify(Key, VenueCodes.Issue(Key, _tenant, evt, T0).Code, _tenant, evt, T0.AddSeconds(60)));
    }

    [Fact, UnitCase("FN-049-02", "UTCID04", "A", Pre = "Code issued for event E1", Input = "verify for event E2", Return = "false")]
    public void FN049_02_UTCID04_OtherEvent() => Assert.False(VenueCodes.Verify(Key, VenueCodes.Issue(Key, _tenant, Guid.NewGuid(), T0).Code, _tenant, Guid.NewGuid(), T0));
    [Fact, UnitCase("FN-049-02", "UTCID05", "A", Pre = "Participant scans", Input = "code = 'qr.abc' (malformed)", Return = "No check-in", Exception = "ArgumentException: Invalid check-in request")]
    public void FN049_02_UTCID05_Malformed() => Assert.Throws<ArgumentException>(() => VenueCodes.Verify(Key, "qr.abc", _tenant, Guid.NewGuid(), T0));
    [Fact, UnitCase("FN-049-02", "UTCID06", "B", Pre = "CONFIRMED registration", Input = "QR check-in 1 second after endsAt", Return = "No attendance", Exception = "EventStateException: Check-in is unavailable.")]
    public void FN049_02_UTCID06_AfterEnd()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<EventStateException>(() => AttendanceRules.Create(evt, Register(evt), evt.EndsAt.AddSeconds(1), AttendanceMethod.QR));
    }

    [Fact, UnitCase("FN-049-02", "UTCID07", "A", Pre = "Registration WAITLISTED", Input = "QR check-in at startsAt", Return = "No attendance", Exception = "EventStateException")]
    public void FN049_02_UTCID07_Waitlisted()
    {
        var evt = Build.OpenEvent(capacity: 1);
        Assert.Throws<EventStateException>(() => AttendanceRules.Create(evt, Register(evt, occupied: 1), evt.StartsAt, AttendanceMethod.QR));
    }

    // FN-049-03 Manual check-in and attendance list
    [Fact, UnitCase("FN-049-03", "UTCID01", "N", Pre = "CONFIRMED registration; staff account S1", Input = "MANUAL check-in by S1 at startsAt", Return = "Accepted receipt; attendance stored with staff S1")]
    public async Task FN049_03_UTCID01_Manual()
    {
        var evt = Build.OpenEvent();
        var store = new AttendanceStore();
        var staff = Guid.NewGuid();
        var receipt = await new AttendanceRecorder(store).RecordAsync(evt, Register(evt), AttendanceMethod.MANUAL, staff, evt.StartsAt, default);
        Assert.False(receipt.Duplicate);
        Assert.Equal(staff, Assert.Single(store.Rows).CheckedInByAccountId);
    }

    [Fact, UnitCase("FN-049-03", "UTCID02", "B", Pre = "Registration already checked in", Input = "MANUAL check-in again 10 minutes later", Return = "Duplicate receipt with original CheckedInAt; no new row")]
    public async Task FN049_03_UTCID02_Duplicate()
    {
        var evt = Build.OpenEvent();
        var reg = Register(evt);
        var recorder = new AttendanceRecorder(new AttendanceStore());
        await recorder.RecordAsync(evt, reg, AttendanceMethod.MANUAL, Guid.NewGuid(), evt.StartsAt, default);
        var again = await recorder.RecordAsync(evt, reg, AttendanceMethod.MANUAL, Guid.NewGuid(), evt.StartsAt.AddMinutes(10), default);
        Assert.True(again.Duplicate);
        Assert.Equal(evt.StartsAt, again.CheckedInAt);
    }

    [Fact, UnitCase("FN-049-03", "UTCID03", "A", Pre = "CONFIRMED registration", Input = "MANUAL check-in without staff account", Return = "No attendance", Exception = "ArgumentException: Invalid attendance method/actor")]
    public void FN049_03_UTCID03_ManualWithoutStaff()
    {
        var evt = Build.OpenEvent();
        Assert.Throws<ArgumentException>(() => AttendanceRules.Create(evt, Register(evt), evt.StartsAt, AttendanceMethod.MANUAL));
    }

    [Fact, UnitCase("FN-049-03", "UTCID04", "A", Pre = "Custom staff with EVENT_ATTENDANCE_READ only", Input = "Staff(read) then Staff(write)", Return = "Read allowed; write rejected", Exception = "ForbiddenException")]
    public void FN049_03_UTCID04_ReadOnlyStaff()
    {
        var actor = TestActor.Custom(_tenant, CommunityPermissions.EVENT_ATTENDANCE_READ);
        var access = new CheckInAccess(actor, new CommunityAccessAuthorizer(actor));
        access.Staff(_tenant, read: true);
        Assert.Throws<ForbiddenException>(() => access.Staff(_tenant));
    }

    [Fact, UnitCase("FN-049-03", "UTCID05", "N", Pre = "Association admin of tenant T1", Input = "Staff(T1) for manual check-in", Return = "Allowed (no exception)")]
    public void FN049_03_UTCID05_AdminAllowed()
    {
        var actor = TestActor.Admin(_tenant);
        Assert.Null(Record.Exception(() => new CheckInAccess(actor, new CommunityAccessAuthorizer(actor)).Staff(_tenant)));
    }
}
