using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Invoices;
// Service-only obligation contract: optional immutable package-version price snapshot from Company;
// without that version Billing resolves its owned charge rule. Never accepts end-user parties or credentials.
public sealed class MembershipFeeInvoiceRequestV1
{
    public Guid MembershipFeeObligationId { get; init; }
    public Guid TenantId { get; init; }
    public Guid CompanyId { get; init; }
    public Guid MembershipPackageId { get; init; }
    public DateTimeOffset DueAt { get; init; }
    public Guid? PackageVersionId { get; init; }
    public decimal? Amount { get; init; }
    public string? BillingCycle { get; init; }
    /// <summary>Package promotion applied at purchase: amount off Amount, its name snapshot and Company's promotion id.</summary>
    public decimal? DiscountAmount { get; init; }
    public string? DiscountDescription { get; init; }
    public Guid? PromotionId { get; init; }
}

public sealed record InvoiceResultV1(Guid InvoiceId, string InvoiceNumber, Guid TenantId, InvoiceSourceType SourceType, Guid SourceId, PayerType PayerType, Guid PayerId, PayeeType PayeeType, Guid? PayeeId, decimal Subtotal, decimal TotalAmount, decimal PaidAmount, InvoiceStatus Status, DateTimeOffset? IssuedAt, DateTimeOffset? DueAt, long Version, decimal DiscountAmount = 0, string? DiscountDescription = null, DateTimeOffset? PaidAt = null);
public sealed record MembershipFeeInvoiceOutcome(bool Created, InvoiceResultV1 Invoice);
// Immutable Platform price snapshot, accepted only from its independently authenticated service.
public sealed record PlatformSubscriptionInvoiceRequestV1(Guid SubscriptionId, Guid TenantId, Guid PlanVersionId, decimal Amount, string BillingPeriod, string Operation, DateTimeOffset DueAt);
public sealed record InvoiceLineView(Guid InvoiceLineId, string DescriptionSnapshot, decimal Quantity, decimal UnitPrice, decimal Amount, string SourceType, Guid? SourceId);
public sealed record InvoiceHistoryView(Guid InvoiceStatusHistoryId, InvoiceStatus? FromStatus, InvoiceStatus ToStatus, string? Reason, ActorType ChangedByType, Guid? ChangedById, DateTimeOffset ChangedAt);
public sealed record InvoiceDetail(InvoiceResultV1 Invoice, IReadOnlyList<InvoiceLineView> Lines, IReadOnlyList<InvoiceHistoryView> History);
public sealed class InvoiceQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public Guid? SourceId { get; init; }
    public PayerType? PayerType { get; init; }
    public Guid? PayerId { get; init; }
    public InvoiceStatus? Status { get; init; }
    public bool OverdueOnly { get; init; }
    public DateOnly? PaidFromDate { get; init; }
    public DateOnly? PaidToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class InvoiceAction
{
    public long? Version { get; init; }
}

public interface IInvoiceStore
{
    Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> operation, CancellationToken ct);
    Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct);
    Task<Page<Invoice>> ListAsync(InvoiceQuery query, Guid? authorizedTenant, CancellationToken ct);
    Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct);
    void AddHistory(InvoiceStatusHistory history);
    void AddEvent(OutboxMessage message);
    Task SaveAsync(CancellationToken ct);
}

public interface IInvoiceSourceStore
{
    Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> operation, CancellationToken ct);
    Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct);
    Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid eventId, DateTimeOffset now, CancellationToken ct);
    void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory initial);
}
