using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights;
public sealed record InsightMetric(string Producer, string Code, Guid? TenantId, string DimensionType, Guid? DimensionId, string? DimensionLabel, decimal Value, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public sealed record EngagementPaymentFacts(Guid TenantId, Guid CompanyId, DateTimeOffset CapturedAt, int OverdueInvoices, DateTimeOffset? OldestDueAt);
public interface IEngagementPaymentStore
{
    Task<EngagementPaymentFacts> ReadAsync(Guid tenant, Guid company, CancellationToken ct);
}

public interface IInsightsStore
{
    Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, CancellationToken, Task<T>> work, CancellationToken ct);
    Task<int> StatusCountAsync(Guid tenant, InvoiceStatus status, CancellationToken ct);
    Task<decimal?> CollectedAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<InvoiceStatusHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct);
    /// <summary>Submitted receiving accounts of the association after the cursor, by id; at most <paramref name="size"/> + 1.</summary>
    Task<PayoutAccount[]> PayoutReviewsAsync(Guid tenant, Guid? after, int size, CancellationToken ct);
}
