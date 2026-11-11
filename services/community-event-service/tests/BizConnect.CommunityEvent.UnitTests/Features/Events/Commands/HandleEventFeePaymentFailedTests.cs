using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-01 View and register for events
public sealed class HandleEventFeePaymentFailedTests
{
    private readonly EventsWorld _w = new();

    [Fact, UnitCase("FN-048-01", "UTCID07", "N", Pre = "Registration PENDING_PAYMENT with invoice I", Input = "Payment-failed notice for I, delivered twice",
        Return = "Registration CANCELLED once; replay changes nothing; one inbox row PROCESSED", Exception = "None")]
    public async Task FN048_01_UTCID07_AppliesAndDeduplicatesTrustedNotice()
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

    [Fact, UnitCase("FN-048-01", "UTCID16", "A", Pre = "Payment-failed notice N already processed", Input = "Same notice id with a different company",
        Return = "No second processing; one inbox row", Exception = "ConflictException")]
    public async Task FN048_01_UTCID16_RejectsReboundDelivery()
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

    [Fact, UnitCase("FN-048-01", "UTCID17", "A", Pre = "Registration PENDING_PAYMENT with invoice I", Input = "Payment-failed notice naming another account",
        Return = "Registration unchanged; nothing saved", Exception = "ConflictException")]
    public async Task FN048_01_UTCID17_RejectsWrongRegistrationOwner()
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
