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
public sealed record CommunityLifecycleNotice(Guid TenantId, Guid ObjectId, string ObjectType, string Title, string TopicCode, Guid[] AccountIds, int Page, Guid OriginalEventId, DateTimeOffset NotBefore, string? Heading = null, bool PendingOnly = false, Guid? After = null);
// Service-owned v1 proposal for an authenticated Billing adapter; no public HTTP ingress.
public sealed record EventFeeNotice(Guid IntegrationEventId, string Kind, int PayloadVersion, Guid TenantId, Guid EventId, Guid RegistrationId, Guid AccountId, Guid CompanyId, Guid? BillingInvoiceId, DateTimeOffset OccurredAt);
