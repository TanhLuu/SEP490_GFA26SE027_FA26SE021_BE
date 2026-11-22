using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.HandleEventFeePaymentVerified;

public sealed class HandleEventFeePaymentVerifiedCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task Apply(HandleEventFeePaymentVerifiedCommand request, CancellationToken ct = default) =>
        new HandleEventFeePaymentVerifiedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact]
    public async Task AppliesAndDeduplicatesTrustedNotice()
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

    [Fact]
    public async Task RejectsReboundDelivery()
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

    [Fact]
    public async Task RejectsWrongRegistrationOwner()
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

    [Fact]
    public async Task KeepsCancelledRegistrationAfterLatePayment()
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

    [Fact]
    public async Task RejectsPaymentForUnrelatedInvoice()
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
