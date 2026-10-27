using BizConnect.CommunityEvent.Domain;
using System.Security.Claims;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class ImmediateEventFeeInvoiceTests
{
    [Fact]
    public async Task PaidRegistrationReturnsInvoiceImmediatelyAfterAdmissionCommits()
    {
        var store = new Store(true);
        var invoice = Guid.NewGuid();
        var provisioner = new Provisioner((tenant, request, dto) =>
        {
            Assert.True(store.Committed);
            Assert.Equal(store.Event.TenantId, tenant);
            Assert.Equal(Assert.Single(store.Messages).EventId, request);
            Assert.Null(dto.BillingInvoiceId);
            Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, dto.Status);
            return dto with { BillingInvoiceId = invoice };
        });
        var result = await Handler(store, provisioner).Handle(new(store.Event.TenantId, store.Event.EventId), default);
        Assert.Equal(invoice, result.BillingInvoiceId);
        Assert.Equal(1, provisioner.Calls);
        Assert.Equal(OutboxStatus.PENDING, Assert.Single(store.Messages).Status);
    }

    [Theory]
    [InlineData(false, 0, "CONFIRMED")]
    [InlineData(true, 1, "WAITLISTED")]
    public async Task FreeAndWaitlistedRegistrationsDoNotRequestAnInvoice(bool paid, long occupied, string expected)
    {
        var store = new Store(paid) { Occupied = occupied };
        var provisioner = new Provisioner((_, _, _) => throw new InvalidOperationException());
        var result = await Handler(store, provisioner).Handle(new(store.Event.TenantId, store.Event.EventId), default);
        Assert.Equal(expected, result.Status.ToString());
        Assert.Null(result.BillingInvoiceId);
        Assert.Empty(store.Messages);
        Assert.Equal(0, provisioner.Calls);
    }

    [Fact]
    public async Task FailedImmediateAttemptKeepsCommittedRegistrationAndDurableRequest()
    {
        var store = new Store(true);
        var provisioner = new ImmediateEventFeeInvoiceProvisioner(new UnavailableScopeFactory(),
            new ConfigurationBuilder().Build(), NullLogger<ImmediateEventFeeInvoiceProvisioner>.Instance);
        var result = await Handler(store, provisioner).Handle(new(store.Event.TenantId, store.Event.EventId), default);
        Assert.True(store.Committed);
        Assert.Equal(store.Registration!.RegistrationId, result.RegistrationId);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, result.Status);
        Assert.Null(result.BillingInvoiceId);
        Assert.Equal(OutboxStatus.PENDING, Assert.Single(store.Messages).Status);
    }

    [Fact]
    public async Task DuplicateAdmissionCannotStartAnotherInvoice()
    {
        var store = new Store(true);
        var provisioner = new Provisioner((_, _, dto) => dto);
        var handler = Handler(store, provisioner);
        await handler.Handle(new(store.Event.TenantId, store.Event.EventId), default);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new(store.Event.TenantId, store.Event.EventId), default));
        Assert.Single(store.Messages);
        Assert.Equal(1, provisioner.Calls);
    }

    private static RegisterForEventCommandHandler Handler(Store store, IEventFeeInvoiceProvisioner provisioner)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] {
            new Claim("sub", store.Account.ToString()), new Claim("tenant_id", store.Event.TenantId.ToString()),
            new Claim("company_id", store.Company.ToString()), new Claim("role", "BUSINESS_OWNER") }, "test"));
        var actor = new ClaimsCurrentActor(principal);
        return new(store, new EventAccess(actor, new CommunityAccessAuthorizer(actor), store), store, TimeProvider.System, provisioner);
    }

    private sealed class Provisioner(Func<Guid, Guid, EventRegistrationDto, EventRegistrationDto> run) : IEventFeeInvoiceProvisioner
    {
        public int Calls { get; private set; }
        public Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId, EventRegistrationDto registration, CancellationToken ct)
        { Calls++; return Task.FromResult(run(tenantId, requestId, registration)); }
    }
    private sealed class UnavailableScopeFactory : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException("Simulated service outage");
    }
    private sealed class Store : IEventRepository, IOutboxRepository, IEventParticipantBoundary
    {
        public Guid Account { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public Event Event { get; }
        public EventRegistration? Registration { get; private set; }
        public List<OutboxMessage> Messages { get; } = [];
        public bool Committed { get; private set; }
        public long Occupied { get; init; }
        public Store(bool paid)
        {
            var now = DateTimeOffset.UtcNow;
            Event = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("Event", now.AddDays(1), now.AddDays(2), PaymentRequired: paid, Capacity: 1, VenueName: "Test venue"), now);
            Event.Transition("publish", now); Event.Transition("open", now);
        }
        public async Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct)
        { var result = await action(Event); Committed = true; return result; }
        public Task<EventParticipantContext> ResolveAsync(Guid tenant, Guid account, Guid company, CancellationToken ct) =>
            Task.FromResult(new EventParticipantContext(tenant, account, company, true, Guid.NewGuid(), true));
        public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => Task.FromResult(Registration);
        public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Occupied);
        public void AddRegistration(EventRegistration registration) => Registration = registration;
        public void Append(OutboxMessage message) => Messages.Add(message);
        public Task<IReadOnlyList<OutboxMessage>> GetUnpublishedAsync(int limit, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OutboxMessage>>(Messages);
        public Task<Event> CreateDraftAsync(Guid tenant, Func<DateTimeOffset, Event> create, CancellationToken ct) => throw new NotSupportedException();
        public Task<EventQuotaUsage> QuotaUsageAsync(Guid tenant, CancellationToken ct) => throw new NotSupportedException();
        public void MarkEventChanged(Event e) => throw new NotSupportedException();
        public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null) => throw new NotSupportedException();
        public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct) => throw new NotSupportedException();
        public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => throw new NotSupportedException();
        public void AddInbox(InboxMessage message) => throw new NotSupportedException();
    }
}
