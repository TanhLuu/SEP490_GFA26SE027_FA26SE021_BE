using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.RecordEventFeeRefund;

public sealed class RecordEventFeeRefundCommandHandlerTests
{
    private readonly EventsWorld _w = new();
    private readonly FakeEventFeeRefunds _refunds = new();
    private readonly TestActor _actor = new();
    private readonly EventFeeRefundRequest _request = new(new DateOnly(2026, 11, 3), "VCB 123456");

    private Task<EventFeePayment> Record(Guid eventId, Guid registration) =>
        new RecordEventFeeRefundCommandHandler(_w.Store, _w.Store, _refunds, _w.Access, _actor, _w.Unit, _w.Unit, _w.Clock).Handle(new(TestData.Tenant, eventId, registration, _request), default);

    private CommunityLifecycleNotice Notice() => JsonSerializer.Deserialize<CommunityLifecycleNotice>(Assert.Single(_w.Unit.Messages).Payload)!;

    private (Event Event, EventRegistration Registration) CancelledPaidEvent()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        registration.BillingInvoiceId = Guid.NewGuid();
        _w.Store.Registrations.Add(registration);
        e.Status = EventStatus.CANCELLED;
        return (e, registration);
    }

    [Fact]
    public async Task AdminRecordsTheRefundOfACancelledPaidEvent()
    {
        var (e, registration) = CancelledPaidEvent();

        var payment = await Record(e.EventId, registration.RegistrationId);

        Assert.Equal((TestData.Tenant, registration.RegistrationId, TestData.Account, _request), Assert.Single(_refunds.Recorded));
        Assert.Equal(new DateOnly(2026, 11, 3), payment.Refund!.RefundedOn);
        Assert.Contains((TestData.Tenant, CommunityPermissions.EVENT_MANAGE), _w.Access.Calls);
        var notice = Notice();
        Assert.Equal(registration.AccountId, Assert.Single(notice.AccountIds));
        Assert.Equal("EVENT_REGISTRATION_UPDATED", notice.TopicCode);
        Assert.Contains("mã giao dịch VCB 123456", notice.Title);
        Assert.Contains("150.000 đ", notice.Title);
        Assert.Equal(1, _w.Unit.Saves);
    }

    [Fact]
    public async Task StaffCannotRecordARefund()
    {
        var (e, registration) = CancelledPaidEvent();
        _actor.Role = "CUSTOM";

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Record(e.EventId, registration.RegistrationId));

        Assert.Equal("EVENT_FEE_REFUND_ADMIN_ONLY", error.Code);
        Assert.Empty(_refunds.Recorded);
    }

    [Fact]
    public async Task EventThatIsNotCancelledIsRejected()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        registration.BillingInvoiceId = Guid.NewGuid();
        _w.Store.Registrations.Add(registration);

        var error = await Assert.ThrowsAsync<EventFeeRefundException>(() => Record(e.EventId, registration.RegistrationId));

        Assert.Equal((409, "EVENT_NOT_CANCELLED_PAID_EVENT"), (error.Status, error.Code));
    }

    [Fact]
    public async Task RegistrationWithoutInvoiceIsNotFound()
    {
        var (e, registration) = CancelledPaidEvent();
        registration.BillingInvoiceId = null;

        await Assert.ThrowsAsync<NotFoundException>(() => Record(e.EventId, registration.RegistrationId));
    }

    [Fact]
    public async Task BillingRejectionReachesTheCaller()
    {
        var (e, registration) = CancelledPaidEvent();
        _refunds.Failure = new EventFeeRefundException(409, "EVENT_FEE_REFUND_ALREADY_RECORDED");

        var error = await Assert.ThrowsAsync<EventFeeRefundException>(() => Record(e.EventId, registration.RegistrationId));

        Assert.Equal("EVENT_FEE_REFUND_ALREADY_RECORDED", error.Code);
        Assert.Empty(_w.Unit.Messages);
    }
}
