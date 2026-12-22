using BizConnect.CommunityEvent.Domain.Enums;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.IntegrationEvents;
public interface IOutboxStore
{
    // Tracks only; commit together with business changes through the shared unit of work.
    void Append(OutboxMessage message);
}

public interface ICommunityUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary><paramref name="Heading"/> replaces the topic's title; <paramref name="PendingOnly"/> limits a voting or survey notice to
/// companies that have not voted or answered yet.</summary>
/// <param name="After">Paging cursor: the last member (voting) or company (survey) already notified.</param>
public sealed record CommunityLifecycleNotice(Guid TenantId, Guid ObjectId, string ObjectType, string Title, string TopicCode, Guid[] AccountIds, int Page, Guid OriginalEventId, DateTimeOffset NotBefore, string? Heading = null, bool PendingOnly = false, Guid? After = null, EventNoticeCondition? Condition = null, bool Late = false);
/// <summary>Until when an event notice is worth sending, checked right before it leaves: a notice that asks for something, or
/// tells how things stand, must still be true. A notice without one records something that happened and is always sent.</summary>
/// <param name="StartsAt">The start time a reminder is about.</param>
/// <param name="RegistrationId">The registration, and the status it had, that the notice is about.</param>
public sealed record EventNoticeCondition(string Kind, DateTimeOffset? StartsAt = null, Guid? RegistrationId = null, string? RegistrationStatus = null)
{
    public const string Reminder = "REMINDER", ScheduleChange = "SCHEDULE_CHANGE", LinkChange = "LINK_CHANGE", Registration = "REGISTRATION", OutcomePending = "OUTCOME_PENDING";
}

// Service-owned v1 proposal for an authenticated Billing adapter; no public HTTP ingress.
public sealed record EventFeeNotice(Guid IntegrationEventId, string Kind, int PayloadVersion, Guid TenantId, Guid EventId, Guid RegistrationId, Guid AccountId, Guid CompanyId, Guid? BillingInvoiceId, DateTimeOffset OccurredAt);
