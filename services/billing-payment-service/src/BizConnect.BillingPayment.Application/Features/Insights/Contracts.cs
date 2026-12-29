using BizConnect.BillingPayment.Domain.Entities;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights;
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public sealed record EngagementPaymentFacts(Guid TenantId, Guid CompanyId, DateTimeOffset CapturedAt, int OverdueInvoices, DateTimeOffset? OldestDueAt);
public interface IEngagementPaymentStore
{
    Task<EngagementPaymentFacts> ReadAsync(Guid tenant, Guid company, CancellationToken ct);
}

public interface IInsightsStore
{
    Task<InvoiceStatusHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct);
    /// <summary>Submitted receiving accounts of the association after the cursor, by id; at most <paramref name="size"/> + 1.</summary>
    Task<PayoutAccount[]> PayoutReviewsAsync(Guid tenant, Guid? after, int size, CancellationToken ct);
}
