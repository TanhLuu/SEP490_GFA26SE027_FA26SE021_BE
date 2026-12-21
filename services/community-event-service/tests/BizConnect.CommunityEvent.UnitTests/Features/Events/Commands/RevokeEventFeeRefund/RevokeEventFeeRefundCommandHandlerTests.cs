using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RevokeEventFeeRefund;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.RevokeEventFeeRefund;

/// <summary>Withdrawing a refund statement requires a valid identifier and a reason.</summary>
[Trait("Scope", "Core")]
public sealed class RevokeEventFeeRefundCommandHandlerTests
{
    private readonly EventsWorld _w = new();
    private readonly FakeEventFeeRefunds _refunds = new();
    private readonly Guid _refundId = Guid.NewGuid();

    private Task<EventFeePayment> Revoke(string reason, out Guid registrationId, Guid? refundId = null)
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        registration.BillingInvoiceId = Guid.NewGuid();
        _w.Store.Registrations.Add(registration);
        e.Status = EventStatus.CANCELLED;
        registrationId = registration.RegistrationId;
        return new RevokeEventFeeRefundCommandHandler(_w.Store, _w.Store, _refunds, _w.Access, new TestActor(), _w.Unit, _w.Unit, _w.Clock)
            .Handle(new(TestData.Tenant, e.EventId, registration.RegistrationId, new(refundId ?? _refundId, reason)), default);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AdminWithdrawsAStatementWithAReason()
    {
        var payment = await Revoke("  Bấm nhầm  ", out var registration);

        Assert.Equal((TestData.Tenant, registration, TestData.Account, _refundId, "Bấm nhầm"), Assert.Single(_refunds.Revoked));
        Assert.Null(payment.Refund);
        var notice = JsonSerializer.Deserialize<CommunityLifecycleNotice>(Assert.Single(_w.Unit.Messages).Payload)!;
        Assert.Contains("Lý do: Bấm nhầm", notice.Title);
        Assert.Equal(1, _w.Unit.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ReasonIsRequired()
    {
        var error = await Assert.ThrowsAsync<InputValidationException>(() => Revoke("   ", out _));

        Assert.Equal("EVENT_FEE_REFUND_REASON_REQUIRED", error.Code);
        Assert.Empty(_refunds.Revoked);
    }
}
