using BizConnect.BillingPayment.Application.Features.PaymentAdministration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentAdministration.Queries.PaymentAdministrationTransactions;
public sealed class PaymentAdministrationTransactionsQueryHandler(IBillingActor actor, IPaymentAdministrationStore store, TimeProvider clock) : IRequestHandler<PaymentAdministrationTransactionsQuery, Page<TransactionLogRow>>
{
    public Task<Page<TransactionLogRow>> Handle(PaymentAdministrationTransactionsQuery command, CancellationToken ct)
    {
        var query = command.query;
        return store.TransactionsAsync(Filter(query), ct);
    }

    private PaymentReportFilter Filter(PaymentReportQuery query)
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        var sa = identity!.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN" && identity.ScopeType == "PLATFORM";
        BillingActor.Require(sa, 403, "PLATFORM_TRANSACTION_LOG_FORBIDDEN");
        var tenant = query.TenantId;
        var to = query.To?.ToUniversalTime() ?? clock.GetUtcNow();
        var from = query.From?.ToUniversalTime() ?? to.AddDays(-30);
        BillingActor.Require(tenant != Guid.Empty && query.Page >= 1 && query.PageSize is >= 1 and <= 100 && (long)(query.Page - 1) * query.PageSize <= int.MaxValue && from < to && to - from <= TimeSpan.FromDays(366) && (query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) && (query.Status is null || Enum.IsDefined(query.Status.Value)), 400, "INVALID_PAYMENT_REPORT_FILTER");
        return new(tenant, query.SourceType, query.Status, from, to, query.Page, query.PageSize);
    }
}
