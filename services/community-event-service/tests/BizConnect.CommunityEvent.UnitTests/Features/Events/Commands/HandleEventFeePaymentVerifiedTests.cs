using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-01 View and register for events
public sealed class HandleEventFeePaymentVerifiedTests
{
    private readonly EventsWorld _w = new();

    private Task Apply(HandleEventFeePaymentVerifiedCommand request, CancellationToken ct = default) =>
        new HandleEventFeePaymentVerifiedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-048-01", "UTCID08", "N", Pre = "Registration PENDING_PAYMENT with invoice I", Input = "Payment-verified notice for I, delivered twice",
        Return = "Registration CONFIRMED once; replay changes nothing; one inbox row PROCESSED", Exception = "None")]
    public async Task FN048_01_UTCID08_AppliesAndDeduplicatesTrustedNotice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeePaymentVerifiedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);
        var version = r.Version;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Equal(version, r.Version);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }

    [Fact, UnitCase("FN-048-01", "UTCID18", "A", Pre = "Payment-verified notice N already processed", Input = "Same notice id with a different company",
        Return = "No second processing; one inbox row", Exception = "ConflictException")]
    public async Task FN048_01_UTCID18_RejectsReboundDelivery()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeePaymentVerifiedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(new(notice with { CompanyId = Guid.NewGuid() }), default));
        Assert.Single(_w.Store.Inbox);
    }

    [Fact, UnitCase("FN-048-01", "UTCID19", "A", Pre = "Registration PENDING_PAYMENT with invoice I", Input = "Payment-verified notice naming another account",
        Return = "Registration unchanged; nothing saved", Exception = "ConflictException")]
    public async Task FN048_01_UTCID19_RejectsWrongRegistrationOwner()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        r.BillingInvoiceId = invoice;
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);

        await Assert.ThrowsAsync<ConflictException>(() => Apply(new(notice with { AccountId = Guid.NewGuid() })));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(_w.Store.Inbox);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-01", "UTCID20", "A", Pre = "Registration already cancelled after a failed payment", Input = "Late payment-verified notice for its invoice",
        Return = "Registration stays CANCELLED; notice recorded as PROCESSED; no message queued", Exception = "None")]
    public async Task FN048_01_UTCID20_KeepsCancelledRegistrationAfterLatePayment()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var row = TestData.Registration(e);
        row.BillingInvoiceId = Guid.NewGuid();
        _w.Store.Registrations.Add(row);
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, TestData.Tenant, e.EventId, row.RegistrationId, row.AccountId, row.CompanyId, row.BillingInvoiceId, TestData.Now);
        EventRegistrationRules.CancelFailedPayment(row, TestData.Now);

        await Apply(new(notice));

        Assert.Equal(EventRegistrationStatus.CANCELLED, row.Status);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
        Assert.Empty(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-048-01", "UTCID21", "A", Pre = "Registration PENDING_PAYMENT with invoice I", Input = "Payment-verified notice for another invoice",
        Return = "Registration unchanged; nothing saved", Exception = "ConflictException")]
    public async Task FN048_01_UTCID21_RejectsPaymentForUnrelatedInvoice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var row = TestData.Registration(e);
        row.BillingInvoiceId = Guid.NewGuid();
        _w.Store.Registrations.Add(row);
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeePaymentVerified", 1, TestData.Tenant, e.EventId, row.RegistrationId, row.AccountId, row.CompanyId, row.BillingInvoiceId, TestData.Now);

        await Assert.ThrowsAsync<ConflictException>(() => Apply(new(notice with { BillingInvoiceId = Guid.NewGuid() })));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, row.Status);
        Assert.Empty(_w.Store.Inbox);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
