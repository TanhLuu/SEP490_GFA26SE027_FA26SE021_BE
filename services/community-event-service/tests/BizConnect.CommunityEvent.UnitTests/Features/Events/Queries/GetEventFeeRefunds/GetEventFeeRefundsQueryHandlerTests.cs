using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefunds;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEventFeeRefunds;

public sealed class GetEventFeeRefundsQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly TestAccess access = new();
    private readonly FakeEventFeeRefunds refunds = new();

    private Task<PageResult<EventRegistrationDto>> Read(Guid eventId, int page = 1, int pageSize = 20) =>
        new GetEventFeeRefundsQueryHandler(new ParticipantDirectory(), store, store, access, refunds).Handle(new(TestData.Tenant, eventId, new(page, pageSize)), default);

    private Guid Invoiced(Event e, int minutes = 0)
    {
        var registration = TestData.Registration(e);
        registration.BillingInvoiceId = Guid.NewGuid();
        registration.RegisteredAt = TestData.Now.AddMinutes(minutes);
        store.Registrations.Add(registration);
        return registration.RegistrationId;
    }

    private Event PaidEvent() => store.SeedEvent(EventStatus.OPEN, true);

    /// <summary>Registrations are taken while the event is open; it is cancelled afterwards.</summary>
    private static void Cancel(Event e) => e.Status = EventStatus.CANCELLED;

    [Fact]
    public async Task ListsOnlyCollectedFeesWithTheirRefund()
    {
        var e = PaidEvent();
        var refunded = Invoiced(e, 1);
        Invoiced(e, 2); // voided invoice: Billing does not return it
        Cancel(e);
        var refundId = Guid.NewGuid();
        refunds.Payments.Add(FakeEventFeeRefunds.Paid(refunded, new(refundId, 150000m, new DateOnly(2026, 11, 3), "VCB 123", TestData.Account, TestData.Now)));

        var page = await Read(e.EventId);

        var row = Assert.Single(page.Items);
        Assert.Equal((1L, refunded, "Business", "VCB 123"), (page.TotalCount, row.RegistrationId, row.CompanyName, row.Payment!.Refund!.Note));
        Assert.Equal(refundId, row.Payment!.Refund!.EventFeeRefundId);
    }

    [Fact]
    public async Task PagesTheCollectedFeesInRegistrationOrder()
    {
        var e = PaidEvent();
        var ids = Enumerable.Range(0, 3).Select(i => Invoiced(e, i)).ToArray();
        Cancel(e);
        refunds.Payments.AddRange(ids.Select(id => FakeEventFeeRefunds.Paid(id)));

        var page = await Read(e.EventId, page: 2, pageSize: 2);

        Assert.Equal((3L, ids[2]), (page.TotalCount, Assert.Single(page.Items).RegistrationId));
    }

    [Fact]
    public async Task OpenEventHasNothingToRefund()
    {
        var e = store.SeedEvent(EventStatus.OPEN, true);
        Invoiced(e);

        var page = await Read(e.EventId);

        Assert.Empty(page.Items);
        Assert.Equal(0, refunds.Lookups);
    }

    [Fact]
    public async Task BillingOutageIsReported()
    {
        var e = PaidEvent();
        Invoiced(e);
        Cancel(e);
        refunds.Failure = new ExternalDependencyUnavailableException();

        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Read(e.EventId));
    }
}
