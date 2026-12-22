using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle.Queries.ListUnreconciledPayments;
/// <summary>What the Super Admin must settle before closing the association; only these payments of its invoices are shown.</summary>
public sealed record ListUnreconciledPaymentsQuery(Guid TenantId) : IQuery<IReadOnlyList<UnreconciledPayment>>;

public sealed class ListUnreconciledPaymentsQueryHandler(ITenantLifecycleStore store, IBillingActor actor) : IRequestHandler<ListUnreconciledPaymentsQuery, IReadOnlyList<UnreconciledPayment>>
{
    public Task<IReadOnlyList<UnreconciledPayment>> Handle(ListUnreconciledPaymentsQuery query, CancellationToken ct)
    {
        TenantLifecycleRules.RequirePlatform(actor, query.TenantId);
        return store.UnreconciledAsync(query.TenantId, ct);
    }
}
