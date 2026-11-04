using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeeInvoiceCreated;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class HandleEventFeeInvoiceCreatedTests
{
    private readonly EventsWorld _w = new();

    [Fact, UnitCase("FN-048-04", "UTCID05", "N", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceCreated: applies And Deduplicates Trusted Notice",
        Return = "Applies And Deduplicates Trusted Notice", Exception = "None")]
    public async Task FN048_04_UTCID05_AppliesAndDeduplicatesTrustedNotice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeeInvoiceCreatedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);
        var version = r.Version;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Equal(version, r.Version);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }

    [Fact, UnitCase("FN-048-04", "UTCID06", "A", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceCreated: rejects Rebound Delivery",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID06_RejectsReboundDelivery()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);
        var h = new HandleEventFeeInvoiceCreatedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(new(notice with { CompanyId = Guid.NewGuid() }), default));
        Assert.Single(_w.Store.Inbox);
    }

    [Fact, UnitCase("FN-048-04", "UTCID07", "A", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceCreated: rejects Wrong Registration Owner",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID07_RejectsWrongRegistrationOwner()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, TestData.Now);

        await Assert.ThrowsAsync<ConflictException>(() => new HandleEventFeeInvoiceCreatedCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Store, _w.Requests, _w.Unit).Handle(new(notice with { AccountId = Guid.NewGuid() }), default));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(_w.Store.Inbox);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
