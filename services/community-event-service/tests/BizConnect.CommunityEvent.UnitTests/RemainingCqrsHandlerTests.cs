using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Application.Voting.Commands.OpenVotingSession;
using BizConnect.CommunityEvent.Application.Voting.Commands.CastVote;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.QrCheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.SyncOfflineCheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.CheckIn;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class RemainingCqrsHandlerTests
{
    [Fact]
    public async Task OpenVotingSnapshotsDistinctMembershipsAfterBoundaryBeforeOneCommit()
    {
        var f = new VotingStore();
        using var cancellation = new CancellationTokenSource();
        var handler = new OpenVotingSessionCommandHandler(f, f.Access("ASSOCIATION_ADMIN"), f, f);
        var result = await handler.Handle(new(f.Tenant, f.Session.VotingSessionId, new()), cancellation.Token);
        Assert.Equal("OPEN", result.Status);
        Assert.NotNull(result.EligibilitySnapshottedAt);
        Assert.Equal(f.Membership, Assert.Single(f.Snapshot).MembershipId);
        Assert.Equal(1, f.Commits);
        Assert.Equal(new[] { "gate", "find", "eligibility", "lock", "snapshot", "commit" }, f.Calls);
        Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new(Guid.NewGuid(), f.Session.VotingSessionId, new()), default));
        Assert.Equal(1, f.Commits);
    }

    [Fact]
    public async Task CastUsesResolvedMembershipAndSingleLockedRepositoryOperation()
    {
        var f = new VotingStore();
        f.Session.Open([f.Membership], f.GetUtcNow());
        var handler = new CastVoteCommandHandler(f, f.Access("BUSINESS_OWNER"), f);
        using var cancellation = new CancellationTokenSource();
        var command = new CastVoteCommand(f.Tenant, f.Session.VotingSessionId, new(f.Session.Options.First().VotingOptionId));
        Assert.True((await handler.Handle(command, cancellation.Token)).Accepted);
        Assert.Equal(new[] { "gate", "membership", "lock", "cast", "commit" }, f.Calls);
        Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Single(f.Ballots);
        Assert.DoesNotContain(typeof(Ballot).GetProperties(), p => p.Name is "MembershipId" or "AccountId" or "CompanyId");
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command, default));
        Assert.Single(f.Ballots);
        Assert.Equal(1, f.Commits);
    }

    [Fact]
    public async Task RegistrationKeepsFreePaidAndCapacitySemanticsInsideOneLock()
    {
        foreach (var paid in new[] { false, true })
        {
            var f = new EventStore(paid);
            f.Now = f.Now.AddMinutes(-5);
            var access = new EventAccess(f.Actor("BUSINESS_OWNER"), new CommunityAccessAuthorizer(f.Actor("BUSINESS_OWNER")), f);
            var handler = new RegisterForEventCommandHandler(f, access, f, f);
            using var cancellation = new CancellationTokenSource();
            var result = await handler.Handle(new(f.Tenant, f.Event.EventId), cancellation.Token);
            Assert.Equal(paid ? "PENDING_PAYMENT" : "CONFIRMED", result.Status);
            Assert.Equal(f.Account, result.AccountId);
            Assert.Equal(f.Company, result.CompanyId);
            Assert.Null(result.BillingInvoiceId);
            Assert.Equal(paid ? 1 : 0, f.Outbox.Count);
            Assert.Equal(1, f.Commits);
            Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
            // Another account encounters the first pending/confirmed reservation.
            f.Account = Guid.NewGuid();
            var secondActor = f.Actor("BUSINESS_OWNER");
            var second = new RegisterForEventCommandHandler(f,
                new EventAccess(secondActor, new CommunityAccessAuthorizer(secondActor), f), f, f);
            Assert.Equal("WAITLISTED", (await second.Handle(new(f.Tenant, f.Event.EventId), default)).Status);
            Assert.Equal(paid ? 1 : 0, f.Outbox.Count);
        }
    }

    [Fact]
    public async Task BillingKindCannotMasqueradeAsVerifiedAndInboxPreventsSecondEffect()
    {
        var f = new EventStore(true);
        var registration = f.SeedRegistration();
        var inbox = new EventFeeInboxProcessor(f, f);
        var created = new HandleEventFeeInvoiceCreatedCommandHandler(inbox);
        var verified = new HandleEventFeePaymentVerifiedCommandHandler(inbox, f);
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, f.Tenant, f.Event.EventId,
            registration.RegistrationId, f.Account, f.Company, Guid.NewGuid(), f.GetUtcNow());
        await Assert.ThrowsAsync<ArgumentException>(() => verified.Handle(new(notice), default));
        Assert.Empty(f.Inbox);
        using var cancellation = new CancellationTokenSource();
        await created.Handle(new(notice), cancellation.Token);
        Assert.Equal("PENDING_PAYMENT", registration.Status);
        Assert.Equal(notice.BillingInvoiceId, registration.BillingInvoiceId);
        var payment = notice with { IntegrationEventId = Guid.NewGuid(), Kind = "EventFeePaymentVerified" };
        await verified.Handle(new(payment), cancellation.Token);
        var occupiedCalls = f.OccupiedCalls;
        await verified.Handle(new(payment), cancellation.Token);
        Assert.Equal("CONFIRMED", registration.Status);
        Assert.Equal(2, f.Inbox.Count);
        Assert.Equal(occupiedCalls, f.OccupiedCalls);
        Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
        await Assert.ThrowsAsync<ConflictException>(() => verified.Handle(new(payment with { CompanyId = Guid.NewGuid() }), default));
    }

    [Fact]
    public async Task QrValidatesHashAndTokenBeforeRecordingAndPreservesDuplicateReceipt()
    {
        var f = new EventStore();
        var registration = f.SeedRegistration();
        var secret = CheckInSecrets.Generate();
        f.Token = CheckInToken.Issue(registration.RegistrationId, secret.Hash, f.GetUtcNow(), f.Event.EndsAt);
        var actor = f.Actor("BUSINESS_OWNER");
        var handler = new QrCheckInCommandHandler(f, f, new(actor, new CommunityAccessAuthorizer(actor)), f, new(f));
        using var cancellation = new CancellationTokenSource();
        var command = new QrCheckInCommand(f.Tenant, f.Event.EventId, new(secret.Token));
        var first = await handler.Handle(command, cancellation.Token);
        var retry = await handler.Handle(command, cancellation.Token);
        Assert.False(first.Duplicate);
        Assert.True(retry.Duplicate);
        Assert.Equal(first.CheckedInAt, retry.CheckedInAt);
        var attendance = Assert.Single(f.Attendances);
        Assert.Equal("QR", attendance.Method);
        Assert.Null(attendance.CheckedInByAccountId);
        Assert.Equal(secret.Hash, f.LastHash);
        Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
        f.Token.Revoke(f.GetUtcNow());
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(command, default));
        Assert.Single(f.Attendances);
    }

    [Fact]
    public async Task OfflineKeepsSamePayloadIdempotentConflictsAndRejectsNewLateSync()
    {
        var f = new EventStore();
        var registration = f.SeedRegistration();
        var actor = f.Actor("ASSOCIATION_ADMIN");
        var handler = new SyncOfflineCheckInCommandHandler(f, f, new(actor, new CommunityAccessAuthorizer(actor)), f, new(f));
        using var cancellation = new CancellationTokenSource();
        var request = new OfflineRequest(Guid.NewGuid(), registration.RegistrationId, "desk", f.GetUtcNow());
        var command = new SyncOfflineCheckInCommand(f.Tenant, f.Event.EventId, request);
        var first = await handler.Handle(command, cancellation.Token);
        Assert.Equal("ACCEPTED", first.Result);
        Assert.Equal(first, await handler.Handle(command, cancellation.Token));
        Assert.Single(f.Operations);
        Assert.Single(f.Attendances);
        Assert.All(f.Tokens, token => Assert.Equal(cancellation.Token, token));
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command with { Request = request with { DeviceId = "other" } }, default));
        f.Now = f.Event.EndsAt.AddSeconds(1);
        Assert.Equal(first, await handler.Handle(command, default));
        var late = await handler.Handle(command with { Request = request with { ClientOperationId = Guid.NewGuid() } }, default);
        Assert.Equal("REJECTED", late.Result);
        Assert.Equal(2, f.Operations.Count);
        Assert.Single(f.Attendances);
    }

    private static ICurrentActor Actor(Guid tenant, Guid account, Guid company, string role) =>
        new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(
            [new("sub", account.ToString()), new("tenant_id", tenant.ToString()), new("company_id", company.ToString()), new("role", role)], "test")));

    // These doubles assert orchestration/lock scope, not relational rollback or database concurrency.
    private sealed class VotingStore : TimeProvider, IVotingRepository, IVotingFeatureGate, IVotingMembershipResolver, IVotingEligibilityProvider
    {
        public Guid Tenant { get; } = Guid.NewGuid();
        private Guid Account { get; } = Guid.NewGuid();
        private Guid Company { get; } = Guid.NewGuid();
        public Guid Membership { get; } = Guid.NewGuid();
        public VotingSession Session { get; }
        public List<string> Calls { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public IReadOnlyList<VoteEligibility> Snapshot { get; private set; } = [];
        public List<Ballot> Ballots { get; } = [];
        private bool InLock { get; set; }
        public int Commits { get; private set; }
        public VotingStore() => Session = VotingSession.Create(Tenant, Account,
            new("Vote", null, GetUtcNow().AddHours(-1), GetUtcNow().AddHours(1), "INTERNAL_ONLY", "NONE", null, [new("A"), new("B")]), GetUtcNow());
        public VotingAccess Access(string role)
        {
            var actor = Actor(Tenant, Account, Company, role);
            return new(actor, new CommunityAccessAuthorizer(actor), this, this);
        }
        public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct)
        { Assert.False(InLock); Tokens.Add(ct); Calls.Add("gate"); return Task.FromResult(true); }
        public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
        { Assert.False(InLock); Tokens.Add(ct); Calls.Add("membership"); return Task.FromResult<VotingMembershipIdentity?>(new(tenantId, accountId, companyId, Membership)); }
        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
        { Assert.False(InLock); Tokens.Add(ct); Calls.Add("eligibility"); return Task.FromResult<IReadOnlyList<Guid>>([Membership, Membership]); }
        public Task<VotingSession?> FindAsync(Guid tenantId, Guid sessionId, CancellationToken ct)
        { Tokens.Add(ct); Calls.Add("find"); return Task.FromResult<VotingSession?>(Session); }
        public async Task<T> WithLockedAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> action, CancellationToken ct)
        {
            Tokens.Add(ct); Calls.Add("lock"); InLock = true;
            try { var result = await action(Session); Commits++; Calls.Add("commit"); return result; }
            finally { InLock = false; }
        }
        public void AddSnapshot(IReadOnlyList<VoteEligibility> snapshot) { Assert.True(InLock); Snapshot = snapshot; Calls.Add("snapshot"); }
        public Task CastAsync(VotingSession session, Guid membershipId, Guid optionId, DateTimeOffset now, CancellationToken ct)
        {
            Assert.True(InLock); Assert.Equal(Membership, membershipId); Tokens.Add(ct); Calls.Add("cast");
            if (Ballots.Count > 0) throw new ConflictException();
            Ballots.Add(Ballot.Create(session, optionId, now)); return Task.CompletedTask;
        }
        public Task CreateAsync(VotingSession session, CancellationToken ct) => throw new NotSupportedException();
        public Task<VoteParticipation?> ParticipationAsync(Guid sessionId, Guid membershipId, CancellationToken ct) => throw new NotSupportedException();
        public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> query, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<VotingSummary>> ListAsync(Guid tenantId, PageRequest page, Guid? membershipId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<VotingResults> ResultsAsync(VotingSession session, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class EventStore : TimeProvider, IEventRepository, ICheckInRepository, IOutboxRepository, IEventParticipantBoundary
    {
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Account { get; set; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public Event Event { get; }
        public List<EventRegistration> Registrations { get; } = [];
        public List<OutboxMessage> Outbox { get; } = [];
        public List<InboxMessage> Inbox { get; } = [];
        public List<Attendance> Attendances { get; } = [];
        public List<OfflineCheckInOperation> Operations { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public CheckInToken? Token { get; set; }
        public byte[]? LastHash { get; private set; }
        private bool InLock { get; set; }
        public int Commits { get; private set; }
        public int OccupiedCalls { get; private set; }
        public EventStore(bool paid = false)
        {
            Event = Event.Create(Tenant, Account, new("Event", Now, Now.AddHours(2), "PUBLIC", paid, 1), Now.AddHours(-1));
            Event.Transition("publish", Now.AddHours(-1)); Event.Transition("open", Now.AddHours(-1));
        }
        public ICurrentActor Actor(string role) => RemainingCqrsHandlerTests.Actor(Tenant, Account, Company, role);
        public EventRegistration SeedRegistration()
        { var r = EventRegistration.Create(Event, Account, Company, null, 0, Now.AddMinutes(-1)); Registrations.Add(r); return r; }
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
        { Assert.False(InLock); Tokens.Add(ct); return Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, true, null, false)); }
        private void Inside(CancellationToken ct) { Assert.True(InLock); Tokens.Add(ct); }
        public async Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct)
        {
            Tokens.Add(ct); Assert.Equal(Tenant, tenant); Assert.Equal(Event.EventId, id); InLock = true;
            try { var result = await action(Event); Commits++; return result; }
            finally { InLock = false; }
        }
        public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct)
        { Inside(ct); return Task.FromResult(Registrations.SingleOrDefault(r => r.EventId == eventId && r.AccountId == account)); }
        public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct)
        { Inside(ct); return Task.FromResult(Registrations.SingleOrDefault(r => r.EventId == eventId && r.RegistrationId == registration)); }
        public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct)
        { Inside(ct); OccupiedCalls++; return Task.FromResult(Registrations.LongCount(r => r.Status is "PENDING_PAYMENT" or "CONFIRMED")); }
        public void AddRegistration(EventRegistration registration) { Assert.True(InLock); Registrations.Add(registration); }
        public void Append(OutboxMessage message) { Assert.True(InLock); Outbox.Add(message); }
        public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct)
        { Inside(ct); return Task.FromResult(Inbox.SingleOrDefault(m => m.EventId == messageId)); }
        public void AddInbox(InboxMessage message) { Assert.True(InLock); Inbox.Add(message); }
        public Task<CheckInToken?> TokenAsync(byte[] hash, CancellationToken ct)
        { Inside(ct); LastHash = hash; return Task.FromResult(Token is not null && Token.TokenHash.SequenceEqual(hash) ? Token : null); }
        public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct)
        { Inside(ct); return Task.FromResult(Attendances.SingleOrDefault(a => a.EventId == eventId && a.RegistrationId == registration)); }
        public Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
        { Inside(ct); Attendances.Add(attendance); return Task.FromResult((attendance, false)); }
        public Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct)
        { Inside(ct); return Task.FromResult(Operations.SingleOrDefault(o => o.ClientOperationId == id)); }
        public void AddOperation(OfflineCheckInOperation operation) { Assert.True(InLock); Operations.Add(operation); }
        public Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct)
        { Inside(ct); return Task.FromResult(tenant == Tenant && Registrations.Any(r => r.RegistrationId == registration)); }
        public Task CreateAsync(Event e, CancellationToken ct) => throw new NotSupportedException();
        public void MarkEventChanged(Event e) => throw new NotSupportedException();
        public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<OutboxMessage>> GetUnpublishedAsync(int limit, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CheckInToken?> TokenByIdAsync(Guid registration, Guid tokenId, CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeAsync(Guid registration, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public void AddToken(CheckInToken token) => throw new NotSupportedException();
        public Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct) => throw new NotSupportedException();
    }
}
