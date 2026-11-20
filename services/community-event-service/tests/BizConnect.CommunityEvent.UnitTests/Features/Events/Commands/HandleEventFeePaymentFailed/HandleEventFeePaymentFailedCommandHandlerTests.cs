using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.HandleEventFeePaymentFailed;

public sealed class HandleEventFeePaymentFailedCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    [Fact]
    public async Task AppliesAndDeduplicatesTrustedNotice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentFailed", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeePaymentFailedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);
        var version = r.Version;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
        Assert.Equal(version, r.Version);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }

    [Fact]
    public async Task RejectsReboundDelivery()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentFailed", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeePaymentFailedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(new(notice with { CompanyId = Guid.NewGuid() }), default));
        Assert.Single(_w.Store.Inbox);
    }

    [Fact]
    public async Task RejectsWrongRegistrationOwner()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentFailed", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);

        await Assert.ThrowsAsync<ConflictException>(() => new HandleEventFeePaymentFailedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit).Handle(new(notice with { AccountId = Guid.NewGuid() }), default));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(_w.Store.Inbox);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
