using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Invoices;
// Service-only immutable package-version price snapshot from Company.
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
    public string? PackageName { get; init; }
}

public sealed record InvoiceResultV1(Guid InvoiceId, string InvoiceNumber, Guid TenantId, InvoiceSourceType SourceType, Guid SourceId, PayerType PayerType, Guid PayerId, PayeeType PayeeType, Guid? PayeeId, decimal Subtotal, decimal TotalAmount, decimal PaidAmount, InvoiceStatus Status, DateTimeOffset? IssuedAt, DateTimeOffset? DueAt, long Version, decimal DiscountAmount = 0, string? DiscountDescription = null, DateTimeOffset? PaidAt = null, string Description = "", string PriceSourceType = "", Guid? PriceSourceId = null, BizConnect.BillingPayment.Application.Features.EventFeeRefunds.ExternalRefundView? ExternalRefund = null);
public sealed record MembershipFeeInvoiceOutcome(bool Created, InvoiceResultV1 Invoice);
// Immutable Platform price snapshot, accepted only from its independently authenticated service.
public sealed record PlatformSubscriptionInvoiceRequestV1(Guid SubscriptionId, Guid TenantId, Guid PlanVersionId, decimal Amount, string BillingPeriod, string Operation, DateTimeOffset DueAt, string? PlanName = null);
public sealed record InvoiceHistoryView(Guid InvoiceStatusHistoryId, InvoiceStatus? FromStatus, InvoiceStatus ToStatus, string? Reason, ActorType ChangedByType, Guid? ChangedById, DateTimeOffset ChangedAt);
public sealed record InvoiceDetail(InvoiceResultV1 Invoice, IReadOnlyList<InvoiceHistoryView> History);
public sealed record InvoiceQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public Guid? SourceId { get; init; }
    public PayerType? PayerType { get; init; }
    public Guid? PayerId { get; init; }
    public InvoiceStatus? Status { get; init; }
    public bool OverdueOnly { get; init; }
    /// <summary>Leaves out issued invoices past their due date, which can no longer be paid.</summary>
    public bool ExcludeOverdue { get; init; }
    public DateOnly? PaidFromDate { get; init; }
    public DateOnly? PaidToDate { get; init; }
    /// <summary>Part of the invoice number or, for an association, of the paying company's name.</summary>
    public string? Search { get; init; }
    /// <summary>Invoice creation period, as Vietnam calendar days; both ends or neither.</summary>
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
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
    /// <param name="searchPayers">Payers whose name matches the search text, already resolved.</param>
    Task<Page<Invoice>> ListAsync(InvoiceQuery query, Guid? authorizedTenant, IReadOnlyCollection<Guid> searchPayers, CancellationToken ct);
    Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct);
    void AddHistory(InvoiceStatusHistory history);
    void AddEvent(OutboxMessage message);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Company names live in Company-Membership; Billing only keeps payer ids.</summary>
public interface IFinanceCompanyLookup
{
    Task<IReadOnlyList<Guid>> SearchCompaniesAsync(string search, CancellationToken ct);
}

public interface IInvoiceSourceStore
{
    Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> operation, CancellationToken ct);
    Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct);
    void AddInvoice(Invoice invoice, InvoiceStatusHistory initial);
}
