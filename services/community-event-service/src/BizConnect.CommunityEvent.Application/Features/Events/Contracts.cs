using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Features.Events;

public static class EventCodes
{
    public const string RoleNotAllowed = "EVENT_ROLE_NOT_ALLOWED";
    public const string CompanyUnavailable = "EVENT_COMPANY_UNAVAILABLE";
    public const string MembersOnly = "EVENT_MEMBERS_ONLY";
    public const string RegistrationOwnerRequired = "EVENT_REGISTRATION_OWNER_REQUIRED";
    public const string InvalidVenueCode = "EVENT_INVALID_VENUE_CODE";
    public const string RevokeAdminOnly = "EVENT_REVOKE_ADMIN_ONLY";
}
public sealed record EventParticipantContext(Guid TenantId, Guid AccountId, Guid CompanyId, bool CompanyUsable, Guid? MembershipId, bool MembershipActive);
public interface IEventParticipantBoundary
{
    Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct);
}

public sealed class EventPaymentConflictException(string code) : Exception(code == "EVENT_PAYMENT_ALREADY_COLLECTED" ? "Sự kiện đã có khoản phí được thanh toán nên không thể hủy." : code)
{
    public string Code { get; } = code;
}

public interface IEventPaymentCancellation
{
    /// <summary>Voids the registrations' fee invoices; refused when any of them was already paid.</summary>
    Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct);

    /// <summary>
    /// The association cancels the whole event: unpaid fees are voided, collected ones stay with the
    /// association (BizConnect does not refund) instead of blocking the cancellation.
    /// </summary>
    Task CancelEventFeesAsync(Guid tenant, Guid eventId, IReadOnlyList<Guid> registrations, CancellationToken ct);
}

public sealed class UnavailableEventBoundary : IEventParticipantBoundary, IEventPaymentCancellation
{
    public Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task CancelEventFeesAsync(Guid tenant, Guid eventId, IReadOnlyList<Guid> registrations, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}

public sealed record EventInvoiceRef(Guid InvoiceId, string Status);

/// <summary>The association's statement that it paid the fee back outside BizConnect; no money is moved.</summary>
public sealed record EventFeeRefundInfo(Guid EventFeeRefundId, decimal Amount, DateOnly RefundedOn, string? Note, Guid ConfirmedBy, DateTimeOffset ConfirmedAt);
/// <summary>Billing state of a registration of a cancelled paid event: collected amount and external refund.</summary>
public sealed record EventFeePayment(Guid RegistrationId, Guid InvoiceId, string InvoiceNumber, string Status, decimal PaidAmount, EventFeeRefundInfo? Refund);
/// <summary>One refund statement of a registration: CONFIRMED, or REVOKED with who withdrew it, when and why.</summary>
public sealed record EventFeeRefundHistoryEntry(Guid EventFeeRefundId, decimal Amount, DateOnly RefundedOn, string? Note, string Status, Guid ConfirmedBy, DateTimeOffset ConfirmedAt, Guid? RevokedBy, DateTimeOffset? RevokedAt, string? RevokeReason);
public sealed record EventFeeRefundRequest(DateOnly RefundedOn, string? Note);
public sealed record EventFeeRefundRevokeRequest(Guid EventFeeRefundId, string Reason);

/// <summary>Billing's answer that rejects a refund statement (for example a fee that was never collected).</summary>
public sealed class EventFeeRefundException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>External refunds of event fees, kept by Billing next to the invoice.</summary>
public interface IEventFeeRefunds
{
    Task<IReadOnlyList<EventFeePayment>> PaymentsAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct);
    Task<EventFeePayment> RecordAsync(Guid tenant, Guid registration, Guid account, EventFeeRefundRequest request, CancellationToken ct);
    Task<EventFeePayment> RevokeAsync(Guid tenant, Guid registration, Guid account, Guid eventFeeRefundId, string reason, CancellationToken ct);
    /// <summary>Every statement of the registration's invoice, newest first.</summary>
    Task<IReadOnlyList<EventFeeRefundHistoryEntry>> HistoryAsync(Guid tenant, Guid registration, CancellationToken ct);
}
public interface IEventBillingClient : IEventPaymentCancellation
{
    bool Configured { get; }

    Task<EventInvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, string eventTitle, Guid registration, Guid company, DateTimeOffset due, decimal amount, CancellationToken ct);
    Task<EventInvoiceRef?> InvoiceAsync(Guid tenant, Guid registration, CancellationToken ct);
    /// <summary>Whether the association has an approved payout account in use, so event fees can be paid.</summary>
    Task<bool> CanReceiveAsync(Guid tenant, CancellationToken ct);
}

public interface IEventFeeOutcomeSender
{
    Task SendAsync(IRequest command, CancellationToken ct);
}

public sealed record EventUpdateRequest(long Version, EventConfiguration Configuration);
public sealed record EventVersionRequest(long Version);

/// <summary>Audit log actions that decide how a paid event that ended during a suspension finishes.</summary>
public static class EventOutcomes
{
    public const string Pending = "Event_OUTCOME_PENDING";
    public const string ConfirmedHeld = "Event_CONFIRMED_HELD";
}
/// <summary>Reason is required once the event has been published.</summary>
public sealed record EventCancelRequest(long Version, string? Reason = null);
public sealed record EventScheduleDto(Guid ScheduleItemId, string Title, string? Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int SortOrder);
/// <param name="ReadOnly">The association is suspended or closed: a member only looks at its own registration.</param>
public sealed record EventDto(Guid EventId, Guid TenantId, string Title, string? Description, ContentVisibility Visibility, EventStatus Status, string? VenueName, string? AddressText, string? OnlineUrl, int? Capacity, DateTimeOffset? RegistrationOpensAt, DateTimeOffset? RegistrationClosesAt, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PaymentRequired, Guid CreatedByAccountId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, IReadOnlyList<EventScheduleDto> Schedule, decimal? FeeAmount = null, int? RegisteredCount = null, int? PendingPaymentCount = null, int? WaitlistedCount = null, int? AttendedCount = null, string? CancellationReason = null, bool OnlineUrlHidden = false, EventFormat EventFormat = EventFormat.OFFLINE, bool AwaitingOutcome = false, bool ReadOnly = false)
{
    public static EventDto From(Event e, EventRegistrationCounts? counts = null, bool awaitingOutcome = false) => new(e.EventId, e.TenantId, e.Title, e.Description, e.Visibility, e.Status, e.VenueName, e.AddressText, e.OnlineUrl, e.Capacity, e.RegistrationOpensAt, e.RegistrationClosesAt, e.StartsAt, e.EndsAt, e.PaymentRequired, e.CreatedByAccountId, e.CreatedAt, e.UpdatedAt, e.Version, e.Schedule.OrderBy(i => i.SortOrder).ThenBy(i => i.StartsAt).ThenBy(i => i.ScheduleItemId).Select(i => new EventScheduleDto(i.ScheduleItemId, i.Title, i.Description, i.StartsAt, i.EndsAt, i.SortOrder)).ToArray(), e.FeeAmount, counts?.RegisteredCount, counts?.PendingPaymentCount, counts?.WaitlistedCount, counts?.AttendedCount, e.CancellationReason, EventFormat: e.EventFormat) { AwaitingOutcome = awaitingOutcome };
}

public sealed record EventRegistrationCounts(int RegisteredCount, int PendingPaymentCount, int WaitlistedCount, int AttendedCount = 0);

/// <param name="PendingPaymentCount">Seats held while a payment is pending: they count as taken.</param>
/// <param name="CheckedInAt">When the caller's registration was checked in (participant views only).</param>
public sealed record EventSummary(Guid EventId, string Title, ContentVisibility Visibility, EventStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PaymentRequired, string? VenueName = null, string? AddressText = null, EventRegistrationStatus? RegistrationStatus = null, int? Capacity = null, int RegisteredCount = 0, decimal? FeeAmount = null, int WaitlistedCount = 0, int PendingPaymentCount = 0, DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null, DateTimeOffset? CheckedInAt = null, EventFormat EventFormat = EventFormat.OFFLINE, bool AwaitingOutcome = false);
public sealed record EventRegistrationDto(Guid RegistrationId, Guid EventId, Guid AccountId, Guid CompanyId, Guid? MembershipId, EventRegistrationStatus Status, DateTimeOffset RegisteredAt, DateTimeOffset? CancelledAt, Guid? BillingInvoiceId, long Version, DateTimeOffset? HoldExpiresAt = null, string? CompanyName = null, string? AccountName = null, EventFeePayment? Payment = null)
{
    public static EventRegistrationDto From(EventRegistration r) => new(r.RegistrationId, r.EventId, r.AccountId, r.CompanyId, r.MembershipId, r.Status, r.RegisteredAt, r.CancelledAt, r.BillingInvoiceId, r.Version, r.HoldExpiresAt);
}

public interface IEventStore
{
    void Add(Event entity);
    void MarkEventChanged(Event entity);
    Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<EventRegistrationCounts> RegistrationCountsAsync(Guid tenant, Guid eventId, CancellationToken ct);
    /// <summary>The paid event ended without any check-in while the association was suspended: whether it took place is not known yet.</summary>
    Task<bool> AwaitingOutcomeAsync(Guid tenant, Guid eventId, CancellationToken ct);
    /// <summary>Adds one of <see cref="EventOutcomes"/> to the audit log, saved with the event.</summary>
    void RecordOutcome(Event entity, string outcome, Guid? account, DateTimeOffset now);
    Task<long> CountCreatedAsync(Guid tenant, DateTimeOffset from, DateTimeOffset until, CancellationToken ct);
    Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null);
}

public interface IEventMutationStore
{
    Task<T> InTenantLockAsync<T>(Guid tenant, Func<CancellationToken, Task<T>> work, CancellationToken ct);
    Task<T> InEventLockAsync<T>(Guid tenant, Guid id, Func<Event?, Task<T>> work, CancellationToken ct);
    IReadOnlyList<EventRegistration> ChangedRegistrations(Guid eventId);
    Task FlushAsync(CancellationToken ct);
}

public interface IEventRegistrationStore
{
    Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct);
    Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct);
    Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct);
    Task<IReadOnlyList<EventRegistration>> WaitingAsync(Guid eventId, int limit, CancellationToken ct);
    Task<long> OccupiedAsync(Guid eventId, CancellationToken ct);
    /// <summary>Whether anyone has checked in: the event has then taken place.</summary>
    Task<bool> AnyAttendanceAsync(Guid eventId, CancellationToken ct);
    void AddRegistration(EventRegistration registration);
    Task<EventRegistration?> CommittedAsync(Guid tenant, EventRegistrationDto registration, CancellationToken ct);
    Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct);
}

public interface IEventInboxStore
{
    Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct);
    void AddInbox(InboxMessage message);
}

public interface IEventQuotaPolicy
{
    Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct);
}

public sealed class EventQuotaExceededException : Exception;
public sealed record EventQuotaUsage(Guid TenantId, string Code, long UsageValue, decimal? LimitValue, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd);
/// <summary>Attempts the committed invoice request immediately; the durable worker remains the fallback.</summary>
public interface IEventFeeInvoiceProvisioner
{
    Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId, EventRegistrationDto registration, CancellationToken ct);
}
