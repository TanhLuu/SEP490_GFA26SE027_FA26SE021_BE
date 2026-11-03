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

    [Fact, UnitCase("FN-048-04", "UTCID05", "N", Pre = "Valid stored state", Input = "HandleEventFeeInvoiceRejected: applies And Deduplicates Trusted Notice",
        Return = "Applies And Deduplicates Trusted Notice", Exception = "None")]
    public async Task FN048_04_UTCID05_AppliesAndDeduplicatesTrustedNotice()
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
}
