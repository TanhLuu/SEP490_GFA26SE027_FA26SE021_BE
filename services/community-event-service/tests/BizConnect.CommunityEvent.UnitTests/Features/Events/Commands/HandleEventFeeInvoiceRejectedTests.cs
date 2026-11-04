using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeeInvoiceRejected;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class HandleEventFeeInvoiceRejectedTests
{
    private readonly EventsWorld _w = new();

    [Fact, UnitCase("FN-048-04", "UTCID08", "N", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceRejected: applies And Deduplicates Trusted Notice",
        Return = "Applies And Deduplicates Trusted Notice", Exception = "None")]
    public async Task FN048_04_UTCID08_AppliesAndDeduplicatesTrustedNotice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceRejected", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, null, TestData.Now);
        var h = new HandleEventFeeInvoiceRejectedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);
        var version = r.Version;

        await h.Handle(new(notice), default);

        Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
        Assert.Equal(version, r.Version);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_w.Store.Inbox).Status);
    }

    [Fact, UnitCase("FN-048-04", "UTCID09", "A", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceRejected: rejects Rebound Delivery",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID09_RejectsReboundDelivery()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceRejected", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, null, TestData.Now);
        var h = new HandleEventFeeInvoiceRejectedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit);

        await h.Handle(new(notice), default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(new(notice with { CompanyId = Guid.NewGuid() }), default));
        Assert.Single(_w.Store.Inbox);
    }

    [Fact, UnitCase("FN-048-04", "UTCID10", "A", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceRejected: rejects Wrong Registration Owner",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN048_04_UTCID10_RejectsWrongRegistrationOwner()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceRejected", 1, TestData.Tenant, e.EventId, r.RegistrationId, r.AccountId, r.CompanyId, null, TestData.Now);

        await Assert.ThrowsAsync<ConflictException>(() => new HandleEventFeeInvoiceRejectedCommandHandler(_w.Clock, _w.Store, _w.Store, _w.Store, _w.Requests, _w.Unit).Handle(new(notice with { AccountId = Guid.NewGuid() }), default));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(_w.Store.Inbox);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
