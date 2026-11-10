using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class HandleEventFeePaymentFailedTests
{
    private readonly EventsWorld _w = new();

    [Fact, UnitCase("FN-048-04", "UTCID05", "N", Pre = "Valid stored state", Input = "HandleEventFeePaymentFailed: applies And Deduplicates Trusted Notice",
        Return = "Applies And Deduplicates Trusted Notice", Exception = "None")]
    public async Task FN048_04_UTCID05_AppliesAndDeduplicatesTrustedNotice()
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

    [Fact, UnitCase("FN-048-04", "UTCID06", "A", Pre = "Valid stored state", Input = "HandleEventFeePaymentFailed: rejects Rebound Delivery",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID06_RejectsReboundDelivery()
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

    [Fact, UnitCase("FN-048-04", "UTCID07", "A", Pre = "Valid stored state", Input = "HandleEventFeePaymentFailed: rejects Wrong Registration Owner",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID07_RejectsWrongRegistrationOwner()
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
