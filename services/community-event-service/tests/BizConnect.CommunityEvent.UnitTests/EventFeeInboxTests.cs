using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceRejected;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EventFeeInboxTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectionAndVoidReleaseTheSeatOnceAndCannotRebindDelivery(bool voidInvoice)
    {
        var store = new Store();
        var invoice = voidInvoice ? Guid.NewGuid() : (Guid?)null;
        if (invoice is not null) store.Registration.RecordInvoice(invoice.Value);
        var kind = voidInvoice ? "EventFeePaymentFailed" : "EventFeeInvoiceRejected";
        var notice = new EventFeeNotice(Guid.NewGuid(), kind, 1, store.Event.TenantId, store.Event.EventId,
            store.Registration.RegistrationId, store.Registration.AccountId, store.Registration.CompanyId, invoice, store.Registration.RegisteredAt);
        var inbox = new EventFeeInboxProcessor(store, TimeProvider.System);
        Task Apply(EventFeeNotice n) => voidInvoice
            ? new HandleEventFeePaymentFailedCommandHandler(inbox, TimeProvider.System).Handle(new(n), default)
            : new HandleEventFeeInvoiceRejectedCommandHandler(inbox, TimeProvider.System).Handle(new(n), default);
        await Apply(notice);
        var cancelledAt = store.Registration.CancelledAt;
        await Apply(notice);
        Assert.Equal(EventRegistrationStatus.CANCELLED, store.Registration.Status);
        Assert.Equal(cancelledAt, store.Registration.CancelledAt);
        Assert.Equal(0, await store.OccupiedAsync(store.Event.EventId, default));
        Assert.Equal(1, store.InboxWrites);
        await Assert.ThrowsAsync<ConflictException>(() => Apply(notice with { OccurredAt = notice.OccurredAt.AddSeconds(1) }));
        Assert.Equal(1, store.InboxWrites);
    }
    [Fact]
    public async Task ForeignInvoiceCannotCancelTheRegistration()
    {
        var store = new Store(); store.Registration.RecordInvoice(Guid.NewGuid());
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentFailed", 1, store.Event.TenantId, store.Event.EventId,
            store.Registration.RegistrationId, store.Registration.AccountId, store.Registration.CompanyId, Guid.NewGuid(), store.Registration.RegisteredAt);
        await Assert.ThrowsAsync<ConflictException>(() => new HandleEventFeePaymentFailedCommandHandler(new(store, TimeProvider.System), TimeProvider.System).Handle(new(notice), default));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, store.Registration.Status);
        Assert.Equal(0, store.InboxWrites);
    }
    private sealed class Store : IEventRepository
    {
        public Event Event { get; }
        public EventRegistration Registration { get; }
        private InboxMessage? inbox;
        public int InboxWrites { get; private set; }
        public Store()
        {
            var now = DateTimeOffset.UtcNow;
            Event = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("Event", now.AddDays(1), now.AddDays(2), PaymentRequired: true, VenueName: "Test venue"), now);
            Event.Transition("publish", now); Event.Transition("open", now);
            Registration = EventRegistration.Create(Event, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, now);
        }
        public Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => action(Event);
        public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => Task.FromResult<EventRegistration?>(Registration);
        public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => Task.FromResult(inbox);
        public void AddInbox(InboxMessage message) { inbox = message; InboxWrites++; }
        public Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Registration.Status is EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.CONFIRMED ? 1L : 0L);
        public Task<Event> CreateDraftAsync(Guid tenant, Func<DateTimeOffset, Event> create, CancellationToken ct) => throw new NotImplementedException();
        public Task<EventQuotaUsage> QuotaUsageAsync(Guid tenant, CancellationToken ct) => throw new NotImplementedException();
        public void MarkEventChanged(Event e) => throw new NotImplementedException();
        public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null) => throw new NotImplementedException();
        public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => throw new NotImplementedException();
        public void AddRegistration(EventRegistration registration) => throw new NotImplementedException();
        public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct) => throw new NotImplementedException();
    }
}
