using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations;
/// <summary>What Platform needs to know before it suspends or closes the association.</summary>
/// <param name="RunningEvents">Events taking place now.</param>
/// <param name="AwaitingOutcomeEvents">Paid events that ended during a suspension and are not confirmed yet.</param>
/// <param name="UnsettledPaidEvents">Other paid events with companies that paid and that have neither finished nor been cancelled.</param>
/// <param name="UnrecordedRefunds">Collected fees of cancelled events without a recorded external refund.</param>
public sealed record AssociationObligations(int OpenVotes, int UpcomingEvents, int RunningEvents, int AwaitingOutcomeEvents, int UnsettledPaidEvents, int UnrecordedRefunds);

/// <summary>A paid event that still owes something to the companies that paid.</summary>
/// <param name="AlreadyHeld">Someone checked in after it started, so it can no longer be cancelled.</param>
public sealed record EventObligation(Guid EventId, string Title, EventStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, long Version,
    bool AwaitingOutcome, bool AlreadyHeld, int PaidRegistrations, IReadOnlyList<RefundObligation> MissingRefunds);
public sealed record RefundObligation(Guid RegistrationId, Guid CompanyId, string? CompanyName, string InvoiceNumber, decimal PaidAmount);

public sealed record CancelEventForAssociationRequest(long Version, string? Reason);
/// <param name="Reference">Bank reference of the transfer made outside BizConnect.</param>
public sealed record RecordRefundForAssociationRequest(DateOnly RefundedOn, string? Reference, string? Reason);

public sealed record PaidEventRow(Guid EventId, string Title, EventStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, long Version,
    bool AwaitingOutcome, bool HasAttendance, int PaidRegistrations);
public sealed record CancelledFeeRow(Guid EventId, Guid RegistrationId, Guid CompanyId);

public interface IAssociationObligationStore
{
    Task<int> OpenVotesAsync(Guid tenant, DateTimeOffset now, CancellationToken ct);
    Task<(int Upcoming, int Running)> EventCountsAsync(Guid tenant, DateTimeOffset now, CancellationToken ct);
    /// <summary>Published paid events that have not finished and that at least one company paid for.</summary>
    Task<IReadOnlyList<PaidEventRow>> UnfinishedPaidEventsAsync(Guid tenant, CancellationToken ct);
    Task<IReadOnlyList<PaidEventRow>> CancelledPaidEventsAsync(Guid tenant, IReadOnlyList<Guid> events, CancellationToken ct);
    /// <summary>Invoiced registrations of cancelled paid events; Billing knows which were paid.</summary>
    Task<IReadOnlyList<CancelledFeeRow>> CancelledFeesAsync(Guid tenant, CancellationToken ct);
}
