using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.VenueCheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class VenueCheckInTests
{
    [Fact]
    public async Task ScanRecordsOnlyTheCallersRegistrationAndRepeatedScanIsIdempotent()
    {
        var s = new Scenario();
        var first = await s.Scan();
        var second = await s.Scan();
        Assert.True(first.Accepted);
        Assert.False(first.Duplicate);
        Assert.True(second.Duplicate);
        Assert.Equal(first.CheckedInAt, second.CheckedInAt);
        Assert.Equal(s.Registration.RegistrationId, s.Recorded!.RegistrationId);
        Assert.Equal("QR", s.Recorded.Method);
        Assert.Null(s.Recorded.CheckedInByAccountId);
        Assert.Equal(1, s.Inserts);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task SuspendedCompanyOrInactiveMemberCannotCheckIn(bool companyUsable, bool memberActive)
    {
        var s = new Scenario { CompanyUsable = companyUsable, MemberActive = memberActive };
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Scan());
        Assert.Equal(0, s.Inserts);
    }

    [Theory]
    [InlineData("PENDING_PAYMENT")]
    [InlineData("WAITLISTED")]
    [InlineData("CANCELLED")]
    public async Task OnlyConfirmedRegistrationsCanCheckIn(string status)
    {
        var s = new Scenario(status);
        await Assert.ThrowsAsync<EventStateException>(() => s.Scan());
        Assert.Equal(0, s.Inserts);
    }

    [Theory]
    [InlineData(-61)]
    [InlineData(61)]
    public async Task CurrentCodeDoesNotBypassTheEventTimeWindow(int minutes)
    {
        var s = new Scenario();
        s.Now = s.Now.AddMinutes(minutes);
        await Assert.ThrowsAsync<EventStateException>(() => s.Scan());
        Assert.Equal(0, s.Inserts);
    }

    [Fact]
    public async Task CancelledEventAndForeignRegistrationAreRejected()
    {
        var s = new Scenario();
        s.Event.Transition("cancel", s.Now);
        await Assert.ThrowsAsync<EventStateException>(() => s.Scan());
        s = new Scenario { ForeignRegistration = true };
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Scan());
        Assert.Equal(0, s.Inserts);
    }

    [Fact]
    public async Task ForeignEventCodeIsRejectedBeforeWriting()
    {
        var s = new Scenario();
        var code = VenueCodes.Issue(new byte[32], s.TenantId!.Value, Guid.NewGuid(), s.Now).Code;
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Scan(code));
        Assert.Equal(0, s.Inserts);
    }

    // Real access rules and recorder; only persistence and the remote company boundary are replaced.
    private sealed class Scenario : TimeProvider, ICurrentActor, IEventRepository, ICheckInRepository, IEventParticipantBoundary, IVenueCodeKey
    {
        public DateTimeOffset Now = new(2026, 10, 18, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public bool IsAuthenticated => true;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public string? Role => "BUSINESS_OWNER";
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
        public Guid? TenantId { get; } = Guid.NewGuid();
        public Guid? CompanyId { get; } = Guid.NewGuid();
        public string? Scope => "COMPANY";
        public byte[]? Key => new byte[32];
        public bool CompanyUsable = true, MemberActive = true, ForeignRegistration;
        public Event Event { get; }
        public EventRegistration Registration { get; }
        public Attendance? Recorded;
        public int Inserts;
        public Scenario(string status = "CONFIRMED")
        {
            var before = Now.AddHours(-2);
            Event = Event.Create(TenantId!.Value, Guid.NewGuid(), new("Event", Now.AddHours(-1), Now.AddHours(1),
                PaymentRequired: status == "PENDING_PAYMENT", Capacity: status == "WAITLISTED" ? 1 : null, VenueName: "Test venue"), before);
            Event.Transition("publish", before); Event.Transition("open", before);
            Registration = EventRegistration.Create(Event, AccountId!.Value, CompanyId!.Value, Guid.NewGuid(), status == "WAITLISTED" ? 1 : 0, before);
            if (status == "CANCELLED") Registration.Cancel(Event, before);
        }
        public Task<CheckInReceipt> Scan(string? code = null)
        {
            var authorizer = new CommunityAccessAuthorizer(this);
            var handler = new VenueCheckInCommandHandler(this, new(this, authorizer), new(this, authorizer, this), this, this, this, new(this));
            return handler.Handle(new(TenantId!.Value, Event.EventId, new(code ?? VenueCodes.Issue(Key!, TenantId.Value, Event.EventId, Now).Code)), default);
        }
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, CompanyUsable, Registration.MembershipId, MemberActive));
        public Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => action(Event);
        public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => Task.FromResult<EventRegistration?>(
            ForeignRegistration ? EventRegistration.Create(Event, Guid.NewGuid(), CompanyId!.Value, Registration.MembershipId, 0, Event.CreatedAt) : Registration);
        public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct) => Task.FromResult(Recorded);
        public Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
        { Recorded = attendance; Inserts++; return Task.FromResult((attendance, false)); }
        public Task<Event> CreateDraftAsync(Guid tenant, Func<DateTimeOffset, Event> create, CancellationToken ct) => throw new NotSupportedException();
        public Task<EventQuotaUsage> QuotaUsageAsync(Guid tenant, CancellationToken ct) => throw new NotSupportedException();
        public Task CreateAsync(Event e, CancellationToken ct) => throw new NotSupportedException();
        public void MarkEventChanged(Event e) => throw new NotSupportedException();
        public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null) => throw new NotSupportedException();
        public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public void AddRegistration(EventRegistration registration) => throw new NotSupportedException();
        public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct) => throw new NotSupportedException();
        public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => throw new NotSupportedException();
        public void AddInbox(InboxMessage message) => throw new NotSupportedException();
        public Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public void AddOperation(OfflineCheckInOperation operation) => throw new NotSupportedException();
        public Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct) => throw new NotSupportedException();
    }
}
