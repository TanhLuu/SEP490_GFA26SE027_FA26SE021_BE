using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Common;

/// <summary>Billing's external refund edge: records the calls and answers from what the test seeds.</summary>
internal sealed class FakeEventFeeRefunds : IEventFeeRefunds
{
    public Exception? Failure { get; set; }
    public List<EventFeePayment> Payments { get; } = [];
    public List<(Guid Tenant, Guid Registration, Guid Account, EventFeeRefundRequest Request)> Recorded { get; } = [];
    public List<(Guid Tenant, Guid Registration, Guid Account, Guid EventFeeRefundId, string Reason)> Revoked { get; } = [];
    public int Lookups { get; private set; }

    public static EventFeePayment Paid(Guid registration, EventFeeRefundInfo? refund = null) =>
        new(registration, Guid.NewGuid(), "INV-2026-0001", "PAID", 150000m, refund);

    public Task<IReadOnlyList<EventFeePayment>> PaymentsAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct)
    {
        Lookups++;
        if (Failure is not null) throw Failure;
        return Task.FromResult<IReadOnlyList<EventFeePayment>>(Payments.Where(p => registrations.Contains(p.RegistrationId)).ToList());
    }

    public Task<EventFeePayment> RecordAsync(Guid tenant, Guid registration, Guid account, EventFeeRefundRequest request, CancellationToken ct)
    {
        if (Failure is not null) throw Failure;
        Recorded.Add((tenant, registration, account, request));
        return Task.FromResult(Paid(registration, new(Guid.NewGuid(), 150000m, request.RefundedOn, request.Note, account, TestData.Now)));
    }

    public Task<EventFeePayment> RevokeAsync(Guid tenant, Guid registration, Guid account, Guid eventFeeRefundId, string reason, CancellationToken ct)
    {
        if (Failure is not null) throw Failure;
        Revoked.Add((tenant, registration, account, eventFeeRefundId, reason));
        return Task.FromResult(Paid(registration));
    }

    public List<(Guid Registration, EventFeeRefundHistoryEntry Entry)> History { get; } = [];

    public Task<IReadOnlyList<EventFeeRefundHistoryEntry>> HistoryAsync(Guid tenant, Guid registration, CancellationToken ct)
    {
        if (Failure is not null) throw Failure;
        return Task.FromResult<IReadOnlyList<EventFeeRefundHistoryEntry>>(History.Where(h => h.Registration == registration).Select(h => h.Entry).ToList());
    }
}
