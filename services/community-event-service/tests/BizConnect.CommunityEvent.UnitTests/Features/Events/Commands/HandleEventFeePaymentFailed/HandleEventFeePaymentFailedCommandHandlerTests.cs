using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.HandleEventFeePaymentFailed;

/// <summary>A failed payment affects only the matching registration and must be safe to replay.</summary>
[Trait("Scope", "Core")]
public sealed class HandleEventFeePaymentFailedCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private (Event, EventRegistration, EventFeeNotice, HandleEventFeePaymentFailedCommandHandler) PendingPayment()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentFailed", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeePaymentFailedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit);
        return (e, r, notice, h);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AppliesAndDeduplicatesTrustedNotice()
    {
        var (_, r, notice, h) = PendingPayment();

        await h.Handle(new(notice), default);
        var version = r.Version;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
        Assert.Equal(version, r.Version);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task LateFailureCannotUndoAConfirmedPayment()
    {
        var (_, r, notice, h) = PendingPayment();

        r.Status = EventRegistrationStatus.CONFIRMED;

        await Assert.ThrowsAsync<EventStateException>(() => h.Handle(new(notice), default));

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(_w.Store.Inbox);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task CancellingEventConsumesFailureWithoutCancellingRegistrationTwice()
    {
        var (e, r, notice, h) = PendingPayment();
        e.Status = EventStatus.CANCELLING;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }
}
