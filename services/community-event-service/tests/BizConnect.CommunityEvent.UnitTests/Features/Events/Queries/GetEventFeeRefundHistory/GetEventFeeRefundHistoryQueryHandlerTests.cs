using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefundHistory;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEventFeeRefundHistory;

public sealed class GetEventFeeRefundHistoryQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly TestAccess access = new();
    private readonly FakeEventFeeRefunds refunds = new();

    private Task<IReadOnlyList<EventFeeRefundHistoryEntry>> Read(Event e, Guid registration) =>
        new GetEventFeeRefundHistoryQueryHandler(store, store, refunds, access).Handle(new(TestData.Tenant, e.EventId, registration), default);

    private (Event Event, Guid Registration) PaidRegistration(bool invoiced = true)
    {
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        registration.BillingInvoiceId = invoiced ? Guid.NewGuid() : null;
        store.Registrations.Add(registration);
        return (e, registration.RegistrationId);
    }

    private static EventFeeRefundHistoryEntry Withdrawn(string reason) =>
        new(Guid.NewGuid(), 150000m, new DateOnly(2026, 11, 3), "VCB 123", "REVOKED", TestData.Account, TestData.Now.AddHours(-1), TestData.Account, TestData.Now, reason);

    [Fact]
    public async Task ReturnsEveryStatementWithItsWithdrawalReason()
    {
        var (e, registration) = PaidRegistration();
        e.Status = EventStatus.CANCELLED;
        refunds.History.Add((registration, Withdrawn("Chưa chuyển khoản")));
        refunds.History.Add((registration, Withdrawn("Nhập sai ngày")));

        var history = await Read(e, registration);

        Assert.Equal(["Chưa chuyển khoản", "Nhập sai ngày"], history.Select(h => h.RevokeReason));
        Assert.Contains((TestData.Tenant, CommunityPermissions.EVENT_READ), access.Calls);
    }

    [Fact]
    public async Task OpenEventHasNoRefundHistory()
    {
        var (e, registration) = PaidRegistration();

        var error = await Assert.ThrowsAsync<EventFeeRefundException>(() => Read(e, registration));

        Assert.Equal((409, "EVENT_NOT_CANCELLED_PAID_EVENT"), (error.Status, error.Code));
    }

    [Fact]
    public async Task RegistrationWithoutInvoiceIsNotFound()
    {
        var (e, registration) = PaidRegistration(invoiced: false);
        e.Status = EventStatus.CANCELLED;

        await Assert.ThrowsAsync<NotFoundException>(() => Read(e, registration));
    }
}
