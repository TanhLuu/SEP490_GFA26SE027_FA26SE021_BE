using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Finance;

public sealed class PaymentReportQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public PaymentTransactionStatus? Status { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
public sealed record PaymentReportFilter(Guid? TenantId, InvoiceSourceType? SourceType,
    PaymentTransactionStatus? Status, DateTimeOffset From, DateTimeOffset To, int Page, int PageSize);
public sealed record TransactionLogRow(Guid PaymentTransactionId, Guid? InvoiceId, string? InvoiceNumber, Guid? TenantId,
    InvoiceSourceType? SourceType, TransactionType TransactionType, PaymentTransactionStatus Status,
    decimal Amount, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt);
public interface IPaymentAdministrationStore
{
    Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportFilter filter, CancellationToken ct);
}

public sealed class PaymentAdministrationService(IBillingActor actor, IPaymentAdministrationStore store,
    TimeProvider clock)
{
    private PaymentReportFilter Filter(PaymentReportQuery query)
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        var sa = identity!.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN" && identity.ScopeType == "PLATFORM";
        BillingActor.Require(sa, 403, "PLATFORM_TRANSACTION_LOG_FORBIDDEN");
        var tenant = query.TenantId;
        var to = query.To?.ToUniversalTime() ?? clock.GetUtcNow();
        var from = query.From?.ToUniversalTime() ?? to.AddDays(-30);
        BillingActor.Require(tenant != Guid.Empty && query.Page >= 1 && query.PageSize is >= 1 and <= 100 &&
            (long)(query.Page - 1) * query.PageSize <= int.MaxValue && from < to && to - from <= TimeSpan.FromDays(366) &&
            (query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) &&
            (query.Status is null || Enum.IsDefined(query.Status.Value)), 400, "INVALID_PAYMENT_REPORT_FILTER");
        return new(tenant, query.SourceType, query.Status, from, to, query.Page, query.PageSize);
    }
    public Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportQuery query, CancellationToken ct) =>
        store.TransactionsAsync(Filter(query), ct);
}
